namespace Bolt.Scene.Shadows;

/// <summary>What one light asks of the atlas: <see cref="TileCount"/> square tiles of <see cref="TileSize"/> pixels,
/// all or none.</summary>
/// <param name="TileCount">1 to <see cref="ShadowSet.MaxTilesPerLight"/>.</param>
/// <param name="TileSize">The side in pixels; <see cref="ShadowAtlas.Pack"/> rounds it with
/// <see cref="ShadowAtlas.TileSize"/>.</param>
public readonly record struct ShadowTileRequest(int TileCount, int TileSize);

/// <summary>
/// Places shadow maps in the one shadow atlas: square tiles whose sides are powers of two from
/// <see cref="MinTileSize"/> to <see cref="MaxTileSize"/>, in a square atlas of <see cref="LargeSize"/> pixels
/// (<see cref="SmallSize"/> where textures cannot be that large). Only the packing: no GPU.
/// </summary>
/// <remarks>
/// Tiles are placed by halving the atlas into quarters as needed (a quadtree), so a tile always sits at a multiple of
/// its own size and tiles never overlap. Requests are served in the order given, each in the first free place in
/// reading order of the quarters; a request whose tiles do not all fit gets none and leaves the atlas as it was. At the
/// largest tile size a 4096 atlas holds four tiles (a 2048 atlas one). Tiles have no guard border: the receiver clamps
/// its filter taps to the tile (<see cref="ShadowTile.UvBounds"/>).
/// </remarks>
public sealed class ShadowAtlas
{
    /// <summary>The atlas side where textures can be this large.</summary>
    public const int LargeSize = 4096;

    /// <summary>The atlas side where <see cref="Texture.MaxSize"/> is below <see cref="LargeSize"/> (every OpenGL ES
    /// 3.0 device can make 2048).</summary>
    public const int SmallSize = 2048;

    /// <summary>The smallest tile side.</summary>
    public const int MinTileSize = 64;

    /// <summary>The largest tile side.</summary>
    public const int MaxTileSize = 2048;

    const byte Free = 0, Split = 1, Used = 2;

    readonly int _levels;               // level 0 is the whole atlas, the last level MinTileSize tiles
    readonly int[] _levelStart;         // index of a level's first node in _state
    readonly byte[] _state;
    readonly int[] _taken = new int[ShadowSet.MaxTilesPerLight * 2];   // (level, node) of one request's tiles so far
    readonly List<Rect> _tiles = [];

    /// <summary>An empty atlas of <paramref name="size"/> pixels square.</summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="size"/> is neither <see cref="LargeSize"/> nor
    /// <see cref="SmallSize"/>.</exception>
    public ShadowAtlas(int size)
    {
        if (size is not (LargeSize or SmallSize))
            throw new ArgumentOutOfRangeException(nameof(size), size, $"A shadow atlas is {LargeSize} or {SmallSize} pixels square.");
        Size = size;
        _levels = Log2(size / MinTileSize) + 1;
        _levelStart = new int[_levels];
        var total = 0;
        for (var l = 0; l < _levels; l++)
        {
            _levelStart[l] = total;
            total += 1 << (2 * l);
        }
        _state = new byte[total];
    }

    /// <summary>The side of the atlas in pixels.</summary>
    public int Size { get; }

    /// <summary>The tiles placed since the last <see cref="Pack"/> or <see cref="Reset"/>, in atlas pixels with a
    /// top-left origin, in the order of the requests that got them.</summary>
    public IReadOnlyList<Rect> Tiles => _tiles;

    /// <summary>The atlas side for a device whose largest texture is <paramref name="maxTextureSize"/> (see
    /// <see cref="Texture.MaxSize"/>): <see cref="LargeSize"/> when it can be made, else <see cref="SmallSize"/>.</summary>
    public static int SizeFor(int maxTextureSize) => maxTextureSize >= LargeSize ? LargeSize : SmallSize;

    /// <summary>A light's shadow size made a tile side: the nearest power of two (halfway goes up), clamped to
    /// <see cref="MinTileSize"/>..<see cref="MaxTileSize"/>; so 0, 3 or a negative size give 64 and 100000 gives 2048.</summary>
    public static int TileSize(int requested)
    {
        if (requested <= MinTileSize) return MinTileSize;
        if (requested >= MaxTileSize) return MaxTileSize;
        var below = 1 << Log2(requested);
        return requested - below < below * 2 - requested ? below : below * 2;
    }

    /// <summary>
    /// What a light of <paramref name="kind"/> and shadow size <paramref name="shadowSize"/> asks for: a directional
    /// light three tiles (one per cascade) of <see cref="TileSize"/>, a spot light one, a point light six faces of half
    /// that side (at least <see cref="MinTileSize"/>), so a 1024 light's six faces take 512 pixels each, as much atlas as
    /// one and a half 1024 tiles.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="kind"/> is not a defined <see cref="LightKind"/>.</exception>
    public static ShadowTileRequest RequestFor(LightKind kind, int shadowSize)
    {
        var size = TileSize(shadowSize);
        return kind switch
        {
            LightKind.Directional => new ShadowTileRequest(ShadowMaths.CascadeCount, size),
            LightKind.Spot => new ShadowTileRequest(1, size),
            LightKind.Point => new ShadowTileRequest(6, Math.Max(MinTileSize, size / 2)),
            _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Not a kind of light."),
        };
    }

    /// <summary>
    /// Empties the atlas and places the <paramref name="requests"/> in order. <paramref name="firstTile"/>[i] becomes the
    /// index in <see cref="Tiles"/> of request i's first tile (its others follow it), or -1 when it did not fit. Each tile
    /// side is rounded with <see cref="TileSize"/>. Allocates nothing once <see cref="Tiles"/> has held as many tiles.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">A request's tile count is not 1 to
    /// <see cref="ShadowSet.MaxTilesPerLight"/>.</exception>
    /// <exception cref="ArgumentException"><paramref name="firstTile"/> is shorter than <paramref name="requests"/>.</exception>
    public void Pack(ReadOnlySpan<ShadowTileRequest> requests, Span<int> firstTile)
    {
        if (firstTile.Length < requests.Length)
            throw new ArgumentException("There must be a result for every request.", nameof(firstTile));
        foreach (var r in requests)
            if (r.TileCount is < 1 or > ShadowSet.MaxTilesPerLight)
                throw new ArgumentOutOfRangeException(nameof(requests), r.TileCount,
                    $"A light asks for 1 to {ShadowSet.MaxTilesPerLight} shadow tiles.");

        Reset();
        for (var i = 0; i < requests.Length; i++) firstTile[i] = PlaceChecked(requests[i]);
    }

    /// <summary>Empties the atlas: every place free, <see cref="Tiles"/> empty.</summary>
    public void Reset()
    {
        Array.Clear(_state);
        _tiles.Clear();
    }

    /// <summary>
    /// Places one more request in the room left, keeping every tile placed since the last <see cref="Reset"/> (or
    /// <see cref="Pack"/>) where it is: the index in <see cref="Tiles"/> of its first tile (its others follow it), or -1
    /// when its tiles do not all fit (the atlas is then as it was). Rounds as <see cref="Pack"/> does; allocates nothing
    /// once <see cref="Tiles"/> has held as many tiles.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The tile count is not 1 to <see cref="ShadowSet.MaxTilesPerLight"/>.</exception>
    public int Place(ShadowTileRequest request)
    {
        if (request.TileCount is < 1 or > ShadowSet.MaxTilesPerLight)
            throw new ArgumentOutOfRangeException(nameof(request), request.TileCount,
                $"A light asks for 1 to {ShadowSet.MaxTilesPerLight} shadow tiles.");
        return PlaceChecked(request);
    }

    int PlaceChecked(ShadowTileRequest request)
    {
        var size = Math.Min(TileSize(request.TileSize), Size);
        var level = Log2(Size / size);
        var count = request.TileCount;
        var placed = 0;
        while (placed < count)
        {
            var node = Take(0, 0, level);
            if (node < 0) break;
            _taken[2 * placed] = level;
            _taken[2 * placed + 1] = node;
            placed++;
        }
        if (placed < count)
        {
            for (var k = placed - 1; k >= 0; k--) Release(_taken[2 * k], _taken[2 * k + 1]);
            return -1;
        }
        var first = _tiles.Count;
        for (var k = 0; k < count; k++)
        {
            var (x, y) = Position(_taken[2 * k + 1]);
            _tiles.Add(new Rect(x * size, y * size, size, size));
        }
        return first;
    }

    /// <summary>Marks the first free node of <paramref name="target"/> level under node <paramref name="node"/> of
    /// <paramref name="level"/> used and returns its index within its level, or -1 when there is none.</summary>
    int Take(int level, int node, int target)
    {
        ref var state = ref _state[_levelStart[level] + node];
        if (state == Used) return -1;
        if (level == target)
        {
            if (state != Free) return -1;
            state = Used;
            return node;
        }
        state = Split;   // a free node's quarters are all free, so one of them is taken below
        for (var k = 0; k < 4; k++)
        {
            var found = Take(level + 1, node * 4 + k, target);
            if (found >= 0) return found;
        }
        if (AllQuartersFree(level, node)) state = Free;
        return -1;
    }

    /// <summary>Frees a node taken by <see cref="Take"/> and merges quarters that are all free again.</summary>
    void Release(int level, int node)
    {
        _state[_levelStart[level] + node] = Free;
        while (level > 0)
        {
            node /= 4;
            level--;
            if (!AllQuartersFree(level, node)) return;
            _state[_levelStart[level] + node] = Free;
        }
    }

    bool AllQuartersFree(int level, int node)
    {
        var first = _levelStart[level + 1] + node * 4;
        return _state[first] == Free && _state[first + 1] == Free && _state[first + 2] == Free && _state[first + 3] == Free;
    }

    /// <summary>The column and row of a node within its level: quarter k of a node is column bit (k &amp; 1) and row bit
    /// (k &gt;&gt; 1), so the index's even bits are the column and its odd bits the row.</summary>
    static (int X, int Y) Position(int node)
    {
        int x = 0, y = 0;
        for (var bit = 0; node != 0; bit++, node >>= 2)
        {
            x |= (node & 1) << bit;
            y |= ((node >> 1) & 1) << bit;
        }
        return (x, y);
    }

    static int Log2(int v) => 31 - int.LeadingZeroCount(v);
}

namespace Bolt.Scene;

/// <summary>
/// Loads textures from files the way Blitz3D's <c>LoadTexture</c>, <c>LoadAnimTexture</c> and <c>LoadBrush</c> do:
/// with its texture filters (texture.cpp <c>filterFile</c>; Blitz3D's <c>TextureFilter</c> and
/// <c>ClearTextureFilters</c>) and its texture cache (cachedtexture.cpp). Each <see cref="World"/> has one
/// (<see cref="World.Textures"/>), made with Blitz3D's default filter, as <c>Graphics3D</c> sets it up. It also makes
/// textures (<see cref="Create"/>, Blitz3D's <c>CreateTexture</c>) and counts the pixels of every texture it made or
/// loaded while they live (<see cref="ActiveCount"/>, Blitz3D's <c>ActiveTextures</c>).
/// </summary>
/// <remarks>
/// <para>Filters: a filter is a piece of text and flags; a file whose name, as the program wrote it, contains the
/// text (ignoring case) gets the flags added. The default filter "" (every file) adds <see cref="TextureFlags.Color"/>
/// and <see cref="TextureFlags.Mipmap"/>; <see cref="ClearFilters"/> removes it too.</para>
/// <para>Cache: loading a file again (same full path, ignoring case, same flags and frame layout) while textures
/// loaded from it live gives a new texture (its own handle and settings: blend, scale...) over the same frames, so
/// pixels written through one show in the other. When the last of them is gone the frames are freed and the next
/// load reads the file again.</para>
/// </remarks>
public sealed class TextureLoader
{
    readonly List<(string Text, TextureFlags Flags)> _filters = [];
    readonly Dictionary<Key, TextureFrames> _cache = [];

    readonly record struct Key(string File, TextureFlags Flags, int FrameWidth, int FrameHeight, int First, int Count, bool PowerOfTwo);

    /// <summary>A loader with Blitz3D's default filter ("" adds colour and mipmap).</summary>
    public TextureLoader() => AddFilter("", TextureFlags.Color | TextureFlags.Mipmap);

    /// <summary>Blitz3D's <c>TextureFilter</c>: files whose name contains <paramref name="text"/> (ignoring case) get
    /// <paramref name="flags"/> added.</summary>
    public void AddFilter(string text, TextureFlags flags)
    {
        ArgumentNullException.ThrowIfNull(text);
        _filters.Add((text.ToLowerInvariant(), flags));
    }

    /// <summary>Blitz3D's <c>ClearTextureFilters</c>: removes every filter, the default one too.</summary>
    public void ClearFilters() => _filters.Clear();

    /// <summary>The flags a file named <paramref name="file"/> (as the program wrote it) is loaded with when
    /// <paramref name="flags"/> are asked for: those plus the flags of every filter whose text it contains.</summary>
    public TextureFlags Filter(string file, TextureFlags flags)
    {
        ArgumentNullException.ThrowIfNull(file);
        var name = file.ToLowerInvariant();
        foreach (var (text, add) in _filters)
            if (name.Contains(text, StringComparison.Ordinal))
                flags |= add;
        return flags;
    }

    /// <summary>The number of frame sets loaded from files that are alive (for tests).</summary>
    internal int CachedCount => _cache.Count;

    /// <summary>The number of frame sets made or loaded through this loader that are alive (Blitz3D's
    /// <c>ActiveTextures</c>, cachedtexture.cpp <c>active_texs</c>): one per <see cref="Create"/> and per load that read
    /// the file (loads sharing frames count once); a set goes when the last texture using it, through a handle or a brush
    /// layer, is gone.</summary>
    public int ActiveCount { get; private set; }

    /// <summary><see cref="WorldTexture.Create"/>, counted in <see cref="ActiveCount"/> (Blitz3D's
    /// <c>CreateTexture</c>).</summary>
    /// <exception cref="ArgumentOutOfRangeException">As <see cref="WorldTexture.Create"/>.</exception>
    public WorldTexture Create(int width, int height, TextureFlags flags = 0, int frames = 1, bool powerOfTwo = false)
    {
        var texture = WorldTexture.Create(width, height, flags, frames, powerOfTwo);
        Count(texture.Data.Frames, onReleased: null);
        return texture;
    }

    /// <summary><see cref="WorldTexture.FromPixels"/> (a model's texture from pixels the model format decoded), counted
    /// in <see cref="ActiveCount"/>; not cached.</summary>
    internal WorldTexture FromPixels(Color[] pixels, int width, int height, TextureFlags flags, string name, bool powerOfTwo)
    {
        var texture = WorldTexture.FromPixels(pixels, width, height, flags, name, powerOfTwo);
        Count(texture.Data.Frames, onReleased: null);
        return texture;
    }

    void Count(TextureFrames frames, Action? onReleased)
    {
        ActiveCount++;
        frames.OnReleased = _ =>
        {
            ActiveCount--;
            onReleased?.Invoke();
        };
    }

    /// <summary>Loads <paramref name="path"/> as a one-frame texture with exactly <paramref name="flags"/> (run them
    /// through <see cref="Filter"/> first for Blitz3D's filters; <see cref="TextureFlags.Masked"/> adds colour and
    /// alpha), sharing the frames of a live texture loaded the same way. Pixels, sizes and
    /// <paramref name="powerOfTwo"/> as <see cref="WorldTexture.Load"/>, which by contrast adds
    /// <see cref="TextureFlags.Color"/> and <see cref="TextureFlags.Mipmap"/> itself (the default filter) and does not
    /// share frames.</summary>
    /// <exception cref="FileNotFoundException">The file does not exist.</exception>
    /// <exception cref="InvalidDataException">The file cannot be decoded.</exception>
    /// <exception cref="InvalidDataException">Also: with <see cref="TextureFlags.CubeMap"/>, the image is not six
    /// square faces side by side (<see cref="LoadAnimated"/> gives null, as Blitz3D's <c>LoadTexture</c> gives 0).</exception>
    public WorldTexture Load(string path, TextureFlags flags, bool powerOfTwo = false) =>
        LoadAnimated(path, flags, 0, 0, 0, 1, powerOfTwo)
        ?? throw new InvalidDataException($"'{path}' does not hold six square faces side by side, as a cube map needs.");

    /// <summary><see cref="WorldTexture.LoadAnimated"/> with exactly <paramref name="flags"/> (see
    /// <see cref="Load"/>), sharing frames as <see cref="Load"/> does; null when the frames do not fit.</summary>
    /// <exception cref="FileNotFoundException">The file does not exist.</exception>
    /// <exception cref="InvalidDataException">The file cannot be decoded.</exception>
    public WorldTexture? LoadAnimated(string path, TextureFlags flags, int frameWidth, int frameHeight, int first, int count,
        bool powerOfTwo = false)
    {
        ArgumentNullException.ThrowIfNull(path);
        flags = WorldTexture.CreatedFlags(flags);
        var full = Path.GetFullPath(path);
        var key = new Key(full.ToLowerInvariant(), flags, frameWidth, frameHeight, first, count, powerOfTwo);
        if (_cache.TryGetValue(key, out var frames))
        {
            frames.AddReference();
        }
        else
        {
            if (WorldTexture.LoadFrames(path, flags, frameWidth, frameHeight, first, count, powerOfTwo) is not { } loaded)
                return null;
            frames = loaded;
            // cachedtexture.cpp findRep also compares the frame count: a whole-file load (layout out of range) is shared
            // only by a load asking for one frame.
            var cached = frames.Count == count;
            if (cached)
                _cache.Add(key, frames);
            Count(frames, cached ? () => _cache.Remove(key) : null);
        }
        return new WorldTexture(new TextureData(frames.Width, frames.Height, flags, full, frames));
    }

    /// <summary>Blitz3D's <c>LoadBrush</c> (bbblitz3d.cpp <c>bbLoadBrush</c>): a white brush with <paramref name="path"/>
    /// loaded as <see cref="Load"/> does (exactly <paramref name="flags"/>, shared frames) in layer 0, the texture scaled by
    /// <paramref name="scale"/> when it is not (1, 1); null when the frames do not fit. The brush holds the only
    /// reference to the texture.</summary>
    /// <exception cref="FileNotFoundException">The file does not exist.</exception>
    /// <exception cref="InvalidDataException">The file cannot be decoded.</exception>
    public Brush? LoadBrush(string path, TextureFlags flags, System.Numerics.Vector2 scale, bool powerOfTwo = false)
    {
        if (LoadAnimated(path, flags, 0, 0, 0, 1, powerOfTwo) is not { } texture)
            return null;
        if (scale != System.Numerics.Vector2.One)
            texture.Scale = scale;
        var brush = new Brush();
        brush.SetTexture(texture);
        texture.Free();   // the brush holds it
        return brush;
    }
}

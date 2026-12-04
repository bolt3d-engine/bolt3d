using System.Buffers;
using System.Numerics;
using Bolt.Scene.Geom;

namespace Bolt.Scene;

/// <summary>
/// Drawing a terrain (terrainrep.cpp <c>render</c>, at full detail): the grid in chunks of up to 64x64 cells, one
/// engine mesh and one draw item each. A chunk's mesh is built the first time the chunk is in a camera's view and
/// rebuilt when a height it uses changes (its own grid points, or for normals their neighbours); chunks outside the
/// view are not drawn. Each vertex is a grid point (x, height, z) with both texture coordinate sets (x, size - z) and
/// the normal of terrainrep.cpp <c>getNormal</c> when <see cref="Shading"/> is on, straight up when off (so an
/// unshaded terrain is lit, all of it as flat ground). Each cell is the two triangles of the collision tree, in the
/// order the collisions test them, so picture and collisions agree. Points on a chunk's border are in both chunks,
/// with the same position and normal. The terrain draws with its entity brush (colour, alpha, shininess, blend,
/// effects, texture layers), as Blitz3D's terrain draws with its model's render brush.
/// </summary>
public sealed partial class Terrain
{
    /// <summary>The most cells along a side of a chunk.</summary>
    internal const int MaxChunkCells = 64;

    TerrainChunk[]? _chunks;   // made when first drawn

    /// <summary>The cells along a side of a chunk: 64, or the terrain's size when smaller.</summary>
    internal int ChunkCells => Math.Min(MaxChunkCells, Size);

    /// <summary>The chunks along a side of the terrain.</summary>
    internal int ChunksPerSide => Size / ChunkCells;

    /// <summary>The vertices of a chunk's mesh: (cells + 1) squared.</summary>
    internal int ChunkVertexCount => (ChunkCells + 1) * (ChunkCells + 1);

    /// <summary>The triangles of a chunk's mesh: two a cell.</summary>
    internal int ChunkTriangleCount => ChunkCells * ChunkCells * 2;

    /// <summary>How many times a chunk mesh was built (for tests).</summary>
    internal int ChunkBuilds { get; private set; }

    /// <summary>Whether chunk <paramref name="cx"/>, <paramref name="cz"/> has an up-to-date engine mesh (for
    /// tests).</summary>
    internal bool IsChunkBuilt(int cx, int cz) =>
        _chunks?[cz * ChunksPerSide + cx] is { } c && c.IsCurrent;

    /// <summary>terrainrep.cpp <c>getNormal(x, z)</c>: the normalized sum of the normals of the four triangles from
    /// the grid point to its neighbours (heights read through the wrapping indices).</summary>
    internal Vector3 GridNormal(int x, int z)
    {
        ThrowIfFreed();
        return GridNormalOf(x, z).ToNumerics();
    }

    BVector GridNormalOf(int x, int z)
    {
        BVector
            vt = new(x, CellHeight(x, z), z),
            v0 = new(x, CellHeight(x, z - 1), z - 1),
            v1 = new(x + 1, CellHeight(x + 1, z), z),
            v2 = new(x, CellHeight(x, z + 1), z + 1),
            v3 = new(x - 1, CellHeight(x - 1, z), z);
        return (
            new BPlane(vt, v1, v0).N +
            new BPlane(vt, v2, v1).N +
            new BPlane(vt, v3, v2).N +
            new BPlane(vt, v0, v3).N).Normalized();
    }

    /// <summary>
    /// The geometry of chunk <paramref name="cx"/>, <paramref name="cz"/> in terrain space: <see cref="ChunkVertexCount"/>
    /// vertices, row by row from the chunk's lowest z (vertex (lx, lz) at <c>lz * (cells + 1) + lx</c>), and
    /// <see cref="ChunkTriangleCount"/> triangles as indices, each as terrainrep.cpp's <c>setTriangle(v0, v2, v1)</c>
    /// (the order the collisions hand it to the triangle test, front face clockwise seen from above).
    /// </summary>
    internal void BuildChunk(int cx, int cz, Span<Vertex3D> vertices, Span<uint> indices)
    {
        ThrowIfFreed();
        int n = ChunkCells, x0 = cx * n, z0 = cz * n, size = _cellSize;
        var shading = Shading;
        var up = Vector3.UnitY;
        for (var lz = 0; lz <= n; lz++)
            for (var lx = 0; lx <= n; lx++)
            {
                int x = x0 + lx, z = z0 + lz;
                var coords = new Vector2(x, size - z);
                vertices[lz * (n + 1) + lx] = new Vertex3D
                {
                    Position = new Vector3(x, CellHeight(x, z), z),
                    Normal = shading ? GridNormalOf(x, z).ToNumerics() : up,
                    Color = Color.White,
                    TexCoord0 = coords,
                    TexCoord1 = coords,
                };
            }

        // the leaves of the triangle tree inside the chunk, as the collisions walk it (terrainrep.cpp collide)
        var walk = new LeafWalk(this, x0, z0, n, indices);
        walk.Visit(2, size, 0, size, size, 0, 0);
        walk.Visit(3, 0, size, 0, 0, size, size);
        if (walk.Count != indices.Length) throw new InvalidOperationException("A chunk did not get all its triangles.");
    }

    /// <summary>Walks the triangle tree (ids from 2 and 3, children id*2 and id*2+1, as calcErr and collide) down to
    /// the cell halves inside one chunk, writing each as local vertex indices.</summary>
    ref struct LeafWalk(Terrain t, int x0, int z0, int n, Span<uint> indices)
    {
        readonly Span<uint> _indices = indices;
        public int Count;

        /// <summary>The tree triangle <paramref name="id"/> with corners v0, v1, v2 (grid x, z).</summary>
        public void Visit(int id, int v0x, int v0z, int v1x, int v1z, int v2x, int v2z)
        {
            // skip triangles outside the chunk (cell halves are inside one chunk; larger ones may span several)
            int minX = Math.Min(v0x, Math.Min(v1x, v2x)), maxX = Math.Max(v0x, Math.Max(v1x, v2x));
            int minZ = Math.Min(v0z, Math.Min(v1z, v2z)), maxZ = Math.Max(v0z, Math.Max(v1z, v2z));
            if (minX >= x0 + n || maxX <= x0 || minZ >= z0 + n || maxZ <= z0) return;

            if (id >= t._endTriId)
            {
                // mesh->setTriangle( tc++,t->v0,t->v2,t->v1 )
                _indices[Count++] = Local(v0x, v0z);
                _indices[Count++] = Local(v2x, v2z);
                _indices[Count++] = Local(v1x, v1z);
                return;
            }
            // Vert tv( (v1.x+v2.x)/2,(v1.z+v2.z)/2 ); children (id*2: tv,v2,v0) and (id*2+1: tv,v0,v1)
            int tx = (v1x + v2x) / 2, tz = (v1z + v2z) / 2;
            Visit(id * 2, tx, tz, v2x, v2z, v0x, v0z);
            Visit(id * 2 + 1, tx, tz, v0x, v0z, v1x, v1z);
        }

        readonly uint Local(int x, int z) => (uint)((z - z0) * (n + 1) + (x - x0));
    }

    // ------------------------------------------------------------------ the render seam

    /// <summary>A plain surface brush (white, opaque, no textures): combined with the entity's brush it gives Blitz3D's
    /// render brush, the entity's brush with the alpha of this render (model.cpp <c>render_brush</c>).</summary>
    static readonly Brush PlainSurface = new();

    /// <summary>One draw item per chunk whose box (its cells, heights 0 to 1) is in the camera's view, unless the
    /// terrain fades out for this camera (<see cref="Model.AutoFade"/>).</summary>
    private protected override void CollectDrawItems(RenderCollector collector)
    {
        var tform = collector.RenderTform(this);
        if (!AutoFadeAlpha(collector.Eye, tform.V, out var alpha)) return;
        var chunks = _chunks ??= MakeChunks();
        // the camera's frustum moved into the terrain's space once for all chunks; casters go through InView
        var frustum = collector.CollectingCasters ? null : new BFrustum(collector.WorldFrustum, tform.Inverse());
        var combined = collector.Combined;
        PlainSurface.Combine(BrushState, alpha, combined, sways: false);
        var blend = combined.Blend;
        var matrix = tform.ToNumerics();
        var n = ChunkCells;
        foreach (var chunk in chunks)
        {
            var box = new BBox(new BVector(chunk.X * n, 0, chunk.Z * n), new BVector((chunk.X + 1) * n, 1, (chunk.Z + 1) * n));
            if (!(frustum?.Cull(box) ?? collector.InView(box, tform))) continue;
            collector.Add(chunk, chunk, blend, alpha, matrix);
        }
    }

    TerrainChunk[] MakeChunks()
    {
        var perSide = ChunksPerSide;
        var chunks = new TerrainChunk[perSide * perSide];
        for (var cz = 0; cz < perSide; cz++)
            for (var cx = 0; cx < perSide; cx++)
                chunks[cz * perSide + cx] = new TerrainChunk(this, cx, cz);
        return chunks;
    }

    /// <summary>Marks the chunks whose vertices use the height at stored grid point (<paramref name="sx"/>,
    /// <paramref name="sz"/>) as changed: the vertex there and its four neighbours (whose normals read it), at every
    /// place the point appears (a point at 0 is also the one at <see cref="Size"/>).</summary>
    void MarkChunksChanged(int sx, int sz)
    {
        if (_chunks is null) return;
        int size = _cellSize;
        ReadOnlySpan<(int, int)> around = [(0, 0), (1, 0), (-1, 0), (0, 1), (0, -1)];
        foreach (var (dx, dz) in around)
            for (var kx = -1; kx <= 1; kx++)
            {
                var x = sx + dx + kx * size;
                if (x < 0 || x > size) continue;
                for (var kz = -1; kz <= 1; kz++)
                {
                    var z = sz + dz + kz * size;
                    if (z < 0 || z > size) continue;
                    MarkVertexChanged(x, z);
                }
            }
    }

    /// <summary>Marks the chunks holding vertex (<paramref name="x"/>, <paramref name="z"/>), 0..Size: one, or two or
    /// four on chunk borders.</summary>
    void MarkVertexChanged(int x, int z)
    {
        int n = ChunkCells, perSide = ChunksPerSide;
        int cx = Math.Min(x / n, perSide - 1), cz = Math.Min(z / n, perSide - 1);
        bool left = x % n == 0 && x > 0 && x < _cellSize, below = z % n == 0 && z > 0 && z < _cellSize;
        _chunks![cz * perSide + cx].Changed = true;
        if (left) _chunks[cz * perSide + cx - 1].Changed = true;
        if (below) _chunks[(cz - 1) * perSide + cx].Changed = true;
        if (left && below) _chunks[(cz - 1) * perSide + cx - 1].Changed = true;
    }

    /// <summary>Frees every chunk's engine mesh (a graphics-mode change); they are built again when next drawn.</summary>
    private protected override void ReleaseGraphics()
    {
        base.ReleaseGraphics();
        if (_chunks is null) return;
        foreach (var c in _chunks) c.ReleaseMesh();
    }

    /// <summary>Frees the chunks for good (the terrain is freed).</summary>
    void FreeChunks()
    {
        var chunks = _chunks;
        _chunks = null;
        if (chunks is null) return;
        Cleanup.ForEach(chunks, c => c.ReleaseMesh());
    }

    /// <summary>One chunk of a terrain: its cells, its engine mesh, and whether its heights changed since the mesh
    /// was built. The draw source of its own items.</summary>
    sealed class TerrainChunk(Terrain terrain, int x, int z) : IDrawSource
    {
        Bolt.Mesh? _mesh;
        bool _builtShaded;

        public int X { get; } = x;
        public int Z { get; } = z;

        /// <summary>A height the chunk uses changed since its mesh was built.</summary>
        public bool Changed;

        public bool IsCurrent => _mesh is { IsDisposed: false } && !Changed && _builtShaded == terrain.Shading;

        public Bolt.Mesh GetMesh(in DrawItem item, out int triangles)
        {
            triangles = terrain.ChunkTriangleCount;
            if (IsCurrent) return _mesh!;

            var vertexCount = terrain.ChunkVertexCount;
            var vertices = ArrayPool<Vertex3D>.Shared.Rent(vertexCount);
            var indices = ArrayPool<uint>.Shared.Rent(triangles * 3);
            try
            {
                terrain.BuildChunk(X, Z, vertices.AsSpan(0, vertexCount), indices.AsSpan(0, triangles * 3));
                ReadOnlySpan<Vertex3D> vs = vertices.AsSpan(0, vertexCount);
                ReadOnlySpan<uint> ts = indices.AsSpan(0, triangles * 3);
                if (_mesh is { IsDisposed: false }) _mesh.Update(vs, ts);
                else _mesh = Bolt.Mesh.Create(vs, ts);
                Changed = false;
                _builtShaded = terrain.Shading;
                terrain.ChunkBuilds++;
                return _mesh;
            }
            finally
            {
                ArrayPool<Vertex3D>.Shared.Return(vertices);
                ArrayPool<uint>.Shared.Return(indices);
            }
        }

        public void Combine(in DrawItem item, CombinedBrush into) =>
            PlainSurface.Combine(terrain.BrushState, item.Alpha, into, sways: false);

        public void ReleaseMesh()
        {
            var mesh = _mesh;
            _mesh = null;
            mesh?.Dispose();
        }
    }
}

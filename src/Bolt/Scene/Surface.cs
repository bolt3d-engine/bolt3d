using System.Numerics;
using System.Runtime.InteropServices;
using Bolt.Scene.Geom;

namespace Bolt.Scene;

/// <summary>
/// Vertices, triangles and a brush: one part of a <see cref="Model"/>'s mesh, as Blitz3D's surface
/// (blitz3d/surface.cpp and the surface commands of bbblitz3d.cpp).
/// </summary>
/// <remarks>
/// <para>Indices are 0-based. A vertex has coordinates, a normal, a colour stored as Blitz3D stores it (8 bits per
/// channel, see <see cref="SetColor"/>) and two texture coordinate sets. Triangle corners are 32-bit vertex
/// indices (Blitz3D stores 16 bits; its <c>AddTriangle</c> command wraps them itself); a triangle whose corner names a
/// vertex that does not exist is kept but skipped by normals, intersection tests and drawing.</para>
/// <para><see cref="Version"/> changes on every edit, so a renderer can tell when to upload again. A surface whose
/// mesh is gone (every model sharing it freed) throws <see cref="ObjectDisposedException"/>.</para>
/// </remarks>
public sealed class Surface
{
    internal struct Vertex
    {
        public BVector Coords, Normal;
        public uint Argb;
        public float U0, V0, U1, V1;
    }

    internal readonly struct Triangle(int v0, int v1, int v2)
    {
        public readonly int V0 = v0, V1 = v1, V2 = v2;
    }

    readonly List<Vertex> _vertices = [];
    readonly List<Triangle> _triangles = [];
    Brush _brush;
    bool _freed;

    internal Surface(MeshData mesh, Brush? brush)
    {
        Mesh = mesh;
        _brush = brush?.Clone() ?? new Brush();
    }

    /// <summary>The mesh this surface belongs to (Blitz3D's surface monitor).</summary>
    internal MeshData Mesh { get; }

    /// <summary>Changes on every edit of this surface (vertices, triangles, brush).</summary>
    public int Version { get; private set; }

    /// <summary>Whether every model sharing this surface's mesh has been freed.</summary>
    public bool IsFreed => _freed;

    /// <summary>Blitz3D's <c>CountVertices</c>.</summary>
    public int VertexCount
    {
        get { ThrowIfFreed(); return _vertices.Count; }
    }

    /// <summary>Blitz3D's <c>CountTriangles</c>.</summary>
    public int TriangleCount
    {
        get { ThrowIfFreed(); return _triangles.Count; }
    }

    /// <summary>A new brush copying the surface's (Blitz3D's <c>GetSurfaceBrush</c>); it holds its own texture
    /// references, so free it when done.</summary>
    public Brush GetBrush()
    {
        ThrowIfFreed();
        return _brush.Clone();
    }

    /// <summary>Gives the surface a copy of <paramref name="brush"/> (Blitz3D's <c>PaintSurface</c>).</summary>
    public void Paint(Brush brush)
    {
        ThrowIfFreed();
        ArgumentNullException.ThrowIfNull(brush);
        var old = _brush;
        _brush = brush.Clone();
        Changed();
        old.Free();
    }

    /// <summary>The brush itself, not a copy, for drawing and comparisons.</summary>
    internal Brush BrushState
    {
        get { ThrowIfFreed(); return _brush; }
    }

    // ------------------------------------------------------------------ vertices

    /// <summary>Adds a vertex (Blitz3D's <c>AddVertex</c>): white, opaque, normal (0,0,0), texture coordinates
    /// (<paramref name="u"/>, <paramref name="v"/>) in both sets (<paramref name="w"/> is ignored, as in Blitz3D).
    /// Returns its index.</summary>
    public int AddVertex(float x, float y, float z, float u = 0, float v = 0, float w = 1)
    {
        ThrowIfFreed();
        _vertices.Add(new Vertex { Coords = new BVector(x, y, z), Argb = 0xffffffff, U0 = u, V0 = v, U1 = u, V1 = v });
        GeometryChanged();
        return _vertices.Count - 1;
    }

    /// <summary>Blitz3D's <c>VertexCoords</c>.</summary>
    public void SetCoords(int index, float x, float y, float z)
    {
        VertexAt(index).Coords = new BVector(x, y, z);
        GeometryChanged();
    }

    /// <summary>Blitz3D's <c>VertexX/Y/Z</c>.</summary>
    public Vector3 GetCoords(int index) => VertexAt(index).Coords.ToNumerics();

    /// <summary>Blitz3D's <c>VertexNormal</c> (stored as given, not normalized).</summary>
    public void SetNormal(int index, float x, float y, float z)
    {
        VertexAt(index).Normal = new BVector(x, y, z);
        Changed();
    }

    /// <summary>Blitz3D's <c>VertexNX/NY/NZ</c>.</summary>
    public Vector3 GetNormal(int index) => VertexAt(index).Normal.ToNumerics();

    /// <summary>Blitz3D's <c>VertexColor</c>: red, green and blue in 0..255 and alpha in 0..1, each clamped to its
    /// range and stored in 8 bits, rounded towards zero (alpha after multiplying by 255).</summary>
    public void SetColor(int index, float red, float green, float blue, float alpha = 1)
    {
        ref var v = ref VertexAt(index);
        red = Clamp255(red);
        green = Clamp255(green);
        blue = Clamp255(blue);
        alpha = Clamp255(alpha * 255);
        v.Argb = (uint)((int)alpha << 24 | (int)red << 16 | (int)green << 8 | (int)blue);
        Changed();
    }

    static float Clamp255(float c) => c < 0 ? 0 : c > 255 ? 255 : c;

    /// <summary>Blitz3D's <c>VertexRed</c>: 0..255.</summary>
    public float GetRed(int index) => (VertexAt(index).Argb >> 16) & 0xff;

    /// <summary>Blitz3D's <c>VertexGreen</c>: 0..255.</summary>
    public float GetGreen(int index) => (VertexAt(index).Argb >> 8) & 0xff;

    /// <summary>Blitz3D's <c>VertexBlue</c>: 0..255.</summary>
    public float GetBlue(int index) => VertexAt(index).Argb & 0xff;

    /// <summary>Blitz3D's <c>VertexAlpha</c>: the stored 8-bit alpha / 255.</summary>
    public float GetAlpha(int index) => (VertexAt(index).Argb >> 24) / 255.0f;

    /// <summary>The stored colour as 8-bit channels.</summary>
    public Color GetColor(int index)
    {
        var c = VertexAt(index).Argb;
        return new Color((byte)(c >> 16), (byte)(c >> 8), (byte)c, (byte)(c >> 24));
    }

    /// <summary>Blitz3D's <c>VertexTexCoords</c> for coordinate set <paramref name="set"/> (0 or 1);
    /// <paramref name="w"/> is ignored, as in Blitz3D.</summary>
    public void SetTexCoords(int index, float u, float v, float w = 1, int set = 0)
    {
        CheckSet(set);
        ref var vx = ref VertexAt(index);
        if (set == 0) { vx.U0 = u; vx.V0 = v; }
        else { vx.U1 = u; vx.V1 = v; }
        Changed();
    }

    /// <summary>Blitz3D's <c>VertexU/V</c> for coordinate set <paramref name="set"/> (0 or 1).</summary>
    public Vector2 GetTexCoords(int index, int set = 0)
    {
        CheckSet(set);
        ref var v = ref VertexAt(index);
        return set == 0 ? new Vector2(v.U0, v.V0) : new Vector2(v.U1, v.V1);
    }

    /// <summary>Blitz3D's <c>VertexW</c>: always 1.</summary>
    public float GetW(int index, int set = 0)
    {
        CheckSet(set);
        VertexAt(index);
        return 1;
    }

    static void CheckSet(int set)
    {
        if (set is not (0 or 1)) throw new ArgumentOutOfRangeException(nameof(set), set, "The texture coordinate set must be 0 or 1.");
    }

    // ------------------------------------------------------------------ triangles

    /// <summary>Adds a triangle (Blitz3D's <c>AddTriangle</c>); front faces are clockwise. The indices are kept as
    /// given and not checked: a triangle naming a vertex that does not exist (yet) is skipped until it does. Returns
    /// the triangle's index.</summary>
    public int AddTriangle(int v0, int v1, int v2)
    {
        ThrowIfFreed();
        _triangles.Add(new Triangle(v0, v1, v2));
        GeometryChanged();
        return _triangles.Count - 1;
    }

    /// <summary>Blitz3D's <c>TriangleVertex</c>: the vertex index at <paramref name="corner"/> (0..2).</summary>
    public int TriangleVertex(int triangle, int corner)
    {
        ThrowIfFreed();
        if ((uint)triangle >= (uint)_triangles.Count)
            throw new ArgumentOutOfRangeException(nameof(triangle), triangle, $"The surface has {_triangles.Count} triangles.");
        var t = _triangles[triangle];
        return corner switch
        {
            0 => t.V0,
            1 => t.V1,
            2 => t.V2,
            _ => throw new ArgumentOutOfRangeException(nameof(corner), corner, "A triangle corner is 0, 1 or 2."),
        };
    }

    /// <summary>Blitz3D's <c>ClearSurface</c>: removes all vertices and/or all triangles.</summary>
    public void Clear(bool vertices = true, bool triangles = true)
    {
        ThrowIfFreed();
        if (vertices)
        {
            _vertices.Clear();
            BonedVertices = 0;
        }
        if (triangles) _triangles.Clear();
        GeometryChanged();
    }

    // ------------------------------------------------------------------ internals for mesh operations and drawing

    internal Span<Vertex> Vertices => CollectionsMarshal.AsSpan(_vertices);

    internal Span<Triangle> Triangles => CollectionsMarshal.AsSpan(_triangles);

    internal void AddRaw(in Vertex v)
    {
        _vertices.Add(v);
        GeometryChanged();
    }

    internal void AddRaw(Triangle t)
    {
        _triangles.Add(t);
        GeometryChanged();
    }

    /// <summary>surface.cpp <c>setCoords</c> and <c>setNormal</c> together.</summary>
    internal void SetCoordsAndNormal(int index, BVector coords, BVector normal)
    {
        ref var v = ref Vertices[index];
        v.Coords = coords;
        v.Normal = normal;
        GeometryChanged();
    }

    internal void SetRawNormal(int index, BVector normal)
    {
        Vertices[index].Normal = normal;
        Changed();
    }

    internal void SetRawTriangle(int index, Triangle t)
    {
        Triangles[index] = t;
        GeometryChanged();
    }

    /// <summary>surface.cpp <c>getColor</c>: red, green, blue / 255.</summary>
    internal BVector GetColorVector(int index)
    {
        var c = Vertices[index].Argb;
        return new BVector(((c & 0x00ff0000) >> 16) / 255.0f, ((c & 0x0000ff00) >> 8) / 255.0f, (c & 0xff) / 255.0f);
    }

    /// <summary>surface.cpp <c>setColor(int, Vector)</c>: each channel <c>floor(c * 255)</c> clamped to 0..255,
    /// alpha set to opaque.</summary>
    internal void SetColorVector(int index, BVector c)
    {
        static uint Channel(float v)
        {
            var n = (int)MathF.Floor(v * 255);
            return (uint)(n < 0 ? 0 : n > 255 ? 255 : n);
        }
        Vertices[index].Argb = 0xff000000 | Channel(c.X) << 16 | Channel(c.Y) << 8 | Channel(c.Z);
        Changed();
    }

    internal bool IsValidTriangle(Triangle t) =>
        (uint)t.V0 < (uint)_vertices.Count && (uint)t.V1 < (uint)_vertices.Count && (uint)t.V2 < (uint)_vertices.Count;

    /// <summary>The engine mesh drawing this surface, made and kept current by <see cref="WorldRenderer"/>; null
    /// until the first render and after <see cref="ReleaseGpuMesh"/>. It belongs to the shared mesh data, so every
    /// copy of the model draws it.</summary>
    internal Mesh? GpuMesh;

    /// <summary>The <see cref="Version"/> <see cref="GpuMesh"/> was last built from.</summary>
    internal int GpuMeshVersion;

    /// <summary>The number of triangles in <see cref="GpuMesh"/>: those naming existing vertices.</summary>
    internal int GpuMeshTriangles;

    /// <summary>The skinned engine mesh drawing this surface of a model with bones
    /// (<see cref="Animation.Bones.GpuSkinOf"/>); null otherwise, until the first render and after
    /// <see cref="ReleaseGpuMesh"/>.</summary>
    internal Animation.SkinnedGpuMesh? GpuSkin;

    /// <summary>How many vertices, from the first, still have the bones a loader gave them (a skinned model's
    /// <see cref="Loading.LoadedSkin.Surfaces"/>): all until <see cref="Clear"/> removes the vertices, then none, so
    /// vertices added afterwards have no bones, as surface.cpp's new vertices.</summary>
    internal int BonedVertices = int.MaxValue;

    /// <summary>Disposes <see cref="GpuMesh"/> and <see cref="GpuSkin"/>, both even if one throws (on the graphics
    /// thread, or queued to it, as engine resources do).</summary>
    internal void ReleaseGpuMesh()
    {
        var mesh = GpuMesh;
        var skin = GpuSkin;
        GpuMesh = null;
        GpuSkin = null;
        Cleanup.All(() => mesh?.Dispose(), () => skin?.Dispose());
    }

    /// <summary>Called when the last model sharing the mesh is freed: frees the brush and the GPU copy, both even
    /// if one throws.</summary>
    internal void Release()
    {
        if (_freed) return;
        _freed = true;
        Cleanup.All(() => _brush.Free(), ReleaseGpuMesh);
    }

    /// <summary>surface.cpp <c>updateNormals</c>: each vertex gets the normalized sum of the unit normals of the
    /// triangles touching its position; positions within <see cref="BGeom.Epsilon"/> on every axis count as the
    /// same (a <c>map&lt;Vector,Vector&gt;</c> with Blitz3D's epsilon ordering), degenerate triangles are
    /// ignored, and a vertex no triangle touches gets NaN.</summary>
    internal void UpdateNormals()
    {
        var sums = new SortedDictionary<BVector, BVector[]>(EpsilonOrder.Instance);
        foreach (var t in Triangles)
        {
            if (!IsValidTriangle(t)) continue;
            var v0 = _vertices[t.V0].Coords;
            var v1 = _vertices[t.V1].Coords;
            var v2 = _vertices[t.V2].Coords;
            var n = (v1 - v0).Cross(v2 - v0);
            if (n.Length() <= BGeom.Epsilon) continue;
            n.Normalize();
            Accumulate(sums, v0, n);
            Accumulate(sums, v1, n);
            Accumulate(sums, v2, n);
        }
        var vertices = Vertices;
        for (var k = 0; k < vertices.Length; k++)
        {
            var sum = sums.TryGetValue(vertices[k].Coords, out var s) ? s[0] : default;
            vertices[k].Normal = sum.Normalized();
        }
        Changed();
    }

    static void Accumulate(SortedDictionary<BVector, BVector[]> sums, BVector key, BVector n)
    {
        if (sums.TryGetValue(key, out var s)) s[0] += n;
        else sums.Add(key, [n]);
    }

    sealed class EpsilonOrder : IComparer<BVector>
    {
        public static readonly EpsilonOrder Instance = new();

        public int Compare(BVector a, BVector b) => a.EpsilonLess(b) ? -1 : b.EpsilonLess(a) ? 1 : 0;
    }

    ref Vertex VertexAt(int index)
    {
        ThrowIfFreed();
        if ((uint)index >= (uint)_vertices.Count)
            throw new ArgumentOutOfRangeException(nameof(index), index, $"The surface has {_vertices.Count} vertices.");
        return ref CollectionsMarshal.AsSpan(_vertices)[index];
    }

    void Changed() => Version = unchecked(Version + 1);

    /// <summary>Every edit of a vertex position or a triangle passes through here: it bumps the mesh's
    /// <see cref="MeshData.GeometryChanges"/> and clears its <see cref="MeshData.MadeAsCube"/>.</summary>
    void GeometryChanged()
    {
        Changed();
        Mesh.GeometryChanges++;
        Mesh.MadeAsCube = false;
    }

    void ThrowIfFreed() => ObjectDisposedException.ThrowIf(_freed, this);
}

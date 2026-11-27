using System.Buffers.Binary;
using Bolt.Scene.Geom;

namespace Bolt.Scene.Loading;

/// <summary>
/// meshloader.cpp <c>MeshLoader</c>, which every Blitz3D loader builds its meshes with: vertices, then triangles each
/// with a brush, then <see cref="End"/> puts them into a model's surfaces, one per distinct brush.
/// </summary>
/// <remarks>
/// <para><see cref="End"/> as <c>endMesh</c>: the brushes in the order of their render states (below); for each, the
/// model's first surface that draws alike (<see cref="Model.FindSurface"/>), else a new one; into it only the vertices
/// its triangles use, in the order they first use them (a vertex used by two brushes is copied into both surfaces, a
/// vertex no triangle uses is dropped), then the triangles.</para>
/// <para>Order of the brushes: Blitz3D keeps them in a <c>std::map</c> ordered by <c>memcmp</c> of their render
/// states (brush.cpp <c>operator&lt;</c>): the bytes of red, green, blue, shininess and alpha (little-endian floats,
/// so the lowest mantissa byte first), then the blend and the effects (ints), then per texture layer the canvas
/// pointer, the texture's matrix pointer, its blend and its flags (<c>TextureCoords</c>). The bytes are compared here as
/// Blitz3D does, a layer without a picture as zeros, before any layer with one; a layer on the same canvas as the
/// other's with no matrix on either (or the same texture) goes on to blend, flags and the next layer. Where two
/// canvases or two matrices differ, Blitz3D compares heap addresses, which no file data gives: here the canvas (or the
/// matrix) the mesh's triangles use first, brush by brush and layer by layer, counts as the lower address, so the
/// comparison is one consistent order (brushes that differ only in their pictures stay in the order the triangles
/// first use them).</para>
/// <para>A triangle naming a vertex that does not exist fails the build (Blitz3D would read out of bounds).</para>
/// </remarks>
internal sealed class MeshBuilder
{
    readonly List<Surface.Vertex> _vertices = [];
    readonly List<(Brush Brush, List<int> Corners)> _groups = [];
    readonly Dictionary<Brush, int> _groupOf = new(DrawsAlike.Instance);

    public int VertexCount => _vertices.Count;

    /// <summary><c>addVertex</c>.</summary>
    public void AddVertex(in Surface.Vertex v) => _vertices.Add(v);

    /// <summary>Whether a vertex exists at <paramref name="index"/> (for <see cref="Vertex"/>).</summary>
    public bool HasVertex(int index) => (uint)index < (uint)_vertices.Count;

    /// <summary><c>refVertex</c>; the index must exist (<see cref="HasVertex"/>).</summary>
    public ref Surface.Vertex Vertex(int index) => ref System.Runtime.InteropServices.CollectionsMarshal.AsSpan(_vertices)[index];

    /// <summary><c>addTriangle</c>: false when a corner names no vertex. The brush is the caller's and must live
    /// until <see cref="End"/>.</summary>
    public bool AddTriangle(int v0, int v1, int v2, Brush brush)
    {
        if (!HasVertex(v0) || !HasVertex(v1) || !HasVertex(v2))
            return false;
        if (!_groupOf.TryGetValue(brush, out var group))
        {
            group = _groups.Count;
            _groups.Add((brush, []));
            _groupOf.Add(brush, group);
        }
        var corners = _groups[group].Corners;
        corners.Add(v0);
        corners.Add(v1);
        corners.Add(v2);
        return true;
    }

    /// <summary><c>endMesh</c> into <paramref name="model"/>'s mesh (see remarks). With <paramref name="placed"/>,
    /// every vertex copied into a surface is also listed there, in the order they are added: the surface and the
    /// builder's vertex index (so per-vertex data kept beside the builder can follow).</summary>
    public void End(Model model, List<(Surface Surface, int Source)>? placed = null)
    {
        var order = Enumerable.Range(0, _groups.Count).ToList();
        var firstUse = new FirstUse(_groups.Select(g => g.Brush));
        order.Sort((a, b) =>
        {
            var c = CompareRenderStates(_groups[a].Brush, _groups[b].Brush, firstUse);
            return c != 0 ? c : a.CompareTo(b);
        });
        var map = new Dictionary<int, int>();
        var fresh = model.Surfaces.Count == 0;   // then no group finds a surface: they all draw differently
        Span<int> ids = stackalloc int[3];
        foreach (var index in order)
        {
            var (brush, corners) = _groups[index];
            var surface = (fresh ? null : model.FindSurface(brush)) ?? model.CreateSurface(brush);
            map.Clear();
            for (var k = 0; k < corners.Count; k += 3)
            {
                for (var j = 0; j < 3; j++)
                {
                    var n = corners[k + j];
                    if (!map.TryGetValue(n, out var id))
                    {
                        id = surface.VertexCount;
                        surface.AddRaw(_vertices[n]);
                        map.Add(n, id);
                        placed?.Add((surface, n));
                    }
                    ids[j] = id;
                }
                surface.AddRaw(new Surface.Triangle(ids[0], ids[1], ids[2]));
            }
        }
        _vertices.Clear();
        _groups.Clear();
        _groupOf.Clear();
    }

    /// <summary>The stand-in for heap addresses (see remarks): each canvas (a texture's frames and the frame shown)
    /// and each texture with a matrix numbered in the order the brushes first use them, layer by layer.</summary>
    sealed class FirstUse
    {
        readonly Dictionary<(TextureFrames Frames, int Frame), int> _canvases = [];
        readonly Dictionary<TextureData, int> _matrices = new(ReferenceEqualityComparer.Instance);

        public FirstUse(IEnumerable<Brush> brushes)
        {
            foreach (var b in brushes)
            {
                for (var k = 0; k < Brush.MaxTextures; k++)
                {
                    if (!HasPicture(b, k)) continue;
                    var t = b.GetTexture(k)!;
                    _canvases.TryAdd((t.Data.Frames, b.GetTextureFrame(k)), _canvases.Count);
                    if (t.Data.MatrixUsed) _matrices.TryAdd(t.Data, _matrices.Count);
                }
            }
        }

        public int Canvas(Brush b, int layer) => _canvases[(b.GetTexture(layer)!.Data.Frames, b.GetTextureFrame(layer))];

        public int Matrix(Brush b, int layer) => _matrices[b.GetTexture(layer)!.Data];
    }

    /// <summary>brush.cpp <c>operator&lt;</c> (see remarks): negative when <paramref name="a"/> comes first, 0 when
    /// the render states are the same. <paramref name="firstUse"/> was made over both brushes.</summary>
    static int CompareRenderStates(Brush a, Brush b, FirstUse firstUse)
    {
        Span<byte> x = stackalloc byte[28], y = stackalloc byte[28];
        Bytes(a, x);
        Bytes(b, y);
        var c = x.SequenceCompareTo(y);
        if (c != 0)
            return c;
        Span<byte> u = stackalloc byte[8], w = stackalloc byte[8];
        for (var k = 0; k < Brush.MaxTextures; k++)
        {
            // TexState: canvas pointer, matrix pointer, blend, flags (a layer without a picture as zeros)
            bool pa = HasPicture(a, k), pb = HasPicture(b, k);
            if (pa != pb)
                return pa ? 1 : -1;   // a null canvas pointer is all zero bytes
            if (!pa)
                continue;
            WorldTexture ta = a.GetTexture(k)!, tb = b.GetTexture(k)!;
            c = firstUse.Canvas(a, k).CompareTo(firstUse.Canvas(b, k));
            if (c != 0)
                return c;             // different canvases: their addresses decide (first use here)
            // texture.cpp getMatrix: null unless the texture is scaled, moved or rotated; else the texture's own
            // (texture.cpp mat_used: once ever scaled, moved or rotated, even back to the plain values)
            bool ma = ta.Data.MatrixUsed, mb = tb.Data.MatrixUsed;
            if (ma != mb)
                return ma ? 1 : -1;
            if (ma && (c = firstUse.Matrix(a, k).CompareTo(firstUse.Matrix(b, k))) != 0)
                return c;             // two matrices: their addresses decide (first use here)
            BinaryPrimitives.WriteInt32LittleEndian(u, (int)ta.Blend);
            BinaryPrimitives.WriteInt32LittleEndian(u[4..], ta.CoordSet);
            BinaryPrimitives.WriteInt32LittleEndian(w, (int)tb.Blend);
            BinaryPrimitives.WriteInt32LittleEndian(w[4..], tb.CoordSet);
            c = u.SequenceCompareTo(w);
            if (c != 0)
                return c;
        }
        return 0;
    }

    static bool HasPicture(Brush b, int k) =>
        b.GetTexture(k) is { } t && b.GetTextureFrame(k) >= 0 && b.GetTextureFrame(k) < t.FrameCount;

    static void Bytes(Brush b, Span<byte> into)
    {
        BinaryPrimitives.WriteSingleLittleEndian(into[0..], b.Rgb.X);
        BinaryPrimitives.WriteSingleLittleEndian(into[4..], b.Rgb.Y);
        BinaryPrimitives.WriteSingleLittleEndian(into[8..], b.Rgb.Z);
        BinaryPrimitives.WriteSingleLittleEndian(into[12..], b.Shininess);
        BinaryPrimitives.WriteSingleLittleEndian(into[16..], b.Alpha);
        BinaryPrimitives.WriteInt32LittleEndian(into[20..], (int)b.EffectiveBlend);
        BinaryPrimitives.WriteInt32LittleEndian(into[24..], (int)b.EffectiveEffects);
    }

    /// <summary>Brushes that draw alike (<see cref="Brush.DrawsLike"/>) are equal; the hash takes the colour bits,
    /// which drawing alike requires to be the same.</summary>
    sealed class DrawsAlike : IEqualityComparer<Brush>
    {
        public static readonly DrawsAlike Instance = new();

        public bool Equals(Brush? a, Brush? b) => ReferenceEquals(a, b) || (a is not null && b is not null && a.DrawsLike(b));

        public int GetHashCode(Brush b) =>
            HashCode.Combine(BitConverter.SingleToInt32Bits(b.Rgb.X), BitConverter.SingleToInt32Bits(b.Rgb.Y),
                BitConverter.SingleToInt32Bits(b.Rgb.Z), BitConverter.SingleToInt32Bits(b.Alpha));
    }

    /// <summary>A vertex as the loaders start one (surface.h <c>Vertex()</c> with loader_x.cpp's white colour):
    /// coordinates, everything else zero.</summary>
    public static Surface.Vertex NewVertex(BVector coords) => new() { Coords = coords, Argb = 0xffffffff };
}

using System.Buffers;
using System.Numerics;
using System.Runtime.InteropServices;

namespace Bolt;

/// <summary>
/// Triangles on the GPU: vertices and 32-bit indices, three indices per triangle. Keeps no copy in main memory; the
/// caller owns the data and passes all of it again to <see cref="Update"/>. Dispose it when done.
/// A mesh may be animated in the shader: a skinned mesh (<see cref="CreateSkinned"/>) has bone weights per vertex and
/// is drawn with one matrix per bone; a morphed mesh (<see cref="CreateMorphed"/>) has a second frame per vertex and is
/// drawn with a blend factor between the two. Either keeps that data in a second vertex stream of its own, so an
/// ordinary mesh has exactly the buffers and the shader it had before.
/// </summary>
/// <remarks>
/// The GPU index buffer holds the triangles twice: as given, then each rotated by one place (a, b, c becomes b, c, a,
/// which keeps the winding). Flat shading draws the second copy: Direct3D, and so Blitz3D, colours a flat triangle with
/// its first vertex, while OpenGL ES takes the last.
/// A mesh drawn in wireframe also gets a wireframe copy on the GPU: every triangle with vertices of its own (rotated the
/// same way) and barycentric coordinates, and the second stream expanded the same way. It is made from the GPU data the
/// first time it is needed, and from then on kept current: an ordinary mesh's by <see cref="Update"/> from the data
/// given; a skinned or morphed mesh's is made again from the GPU data the next time it is drawn after a change.
/// </remarks>
public sealed class Mesh : IDisposable
{
    /// <summary>The most bones a skinned mesh can use: bone indices are less than this, and a draw passes at most this many matrices.</summary>
    public const int MaxBones = 128;

    /// <summary>
    /// The most bone matrices a draw can pass on this GPU: <see cref="MaxBones"/>, or fewer where its vertex shaders have
    /// fewer uniform slots (<see cref="Shader.MaxVertexUniformVectors"/>; each bone takes three, and the rest of the
    /// mesh layer's shader keeps 160): <c>min(128, (vectors - 160) / 3)</c>, 32 at the 256 OpenGL guarantees. A draw with
    /// more bones throws <see cref="ArgumentException"/>. 0 once the skinned shader has failed to compile or link on
    /// this GPU (found out at the first skinned draw): skinned meshes are drawn unskinned there, as they were made,
    /// whatever bones a draw passes. Needs a graphics device and the graphics thread, as <see cref="Shader.MaxVertexUniformVectors"/> does.
    /// </summary>
    public static int MaxBonesOnThisDevice
    {
        get
        {
            int capacity = ClassicShader.BoneCapacity(Shader.MaxVertexUniformVectors);
            return ClassicShader.SkinningFailed ? 0 : capacity;
        }
    }

    private readonly Geometry _geometry;
    private readonly MeshAnimation _animation;
    private Geometry? _wireframe;
    private bool _wireframeStale;   // a skinned or morphed mesh changed since its wireframe copy was made

    private Mesh(Geometry geometry, int triangleCount, MeshAnimation animation = MeshAnimation.None, int boneCount = 0)
    {
        _geometry = geometry;
        TriangleCount = triangleCount;
        _animation = animation;
        BoneCount = boneCount;
    }

    /// <summary>True once <see cref="Dispose"/> was called.</summary>
    public bool IsDisposed => _geometry.IsDisposed;

    /// <summary>Number of vertices.</summary>
    public int VertexCount => _geometry.VertexCount;

    /// <summary>Number of triangles.</summary>
    public int TriangleCount { get; private set; }

    /// <summary>True for a mesh made by <see cref="CreateSkinned"/>.</summary>
    public bool IsSkinned => _animation == MeshAnimation.Skinned;

    /// <summary>True for a mesh made by <see cref="CreateMorphed"/>.</summary>
    public bool IsMorphed => _animation == MeshAnimation.Morphed;

    /// <summary>
    /// For a skinned mesh, the bone matrices a draw must pass at least: the highest bone index with a weight other than
    /// 0, plus 1 (0 when no vertex has a weight). 0 for other meshes.
    /// </summary>
    public int BoneCount { get; }

    internal MeshAnimation Animation => _animation;

    /// <summary>
    /// The layout of the world matrices <see cref="Frame.DrawMeshInstanced"/> takes: one <see cref="System.Numerics.Matrix4x4"/>
    /// for each copy (64 bytes, row vectors as everywhere: a vertex is <c>p * world</c>), as four
    /// <see cref="VertexFormat.Float4"/> elements at attribute locations 8 to 11, after the mesh's own. Make the buffer
    /// with <c>InstanceBuffer.Create(Mesh.InstanceLayout)</c> and fill it with <c>Update&lt;Matrix4x4&gt;</c>.
    /// </summary>
    public static VertexLayout InstanceLayout { get; } = new(
        new VertexElement("aInstanceWorld", VertexFormat.Float4), new VertexElement("aInstanceWorld1", VertexFormat.Float4),
        new VertexElement("aInstanceWorld2", VertexFormat.Float4), new VertexElement("aInstanceWorld3", VertexFormat.Float4))
        { FirstLocation = InstanceLocation };

    /// <summary>The first attribute location of <see cref="InstanceLayout"/>: after the mesh's vertex (0 to 5) and its
    /// second stream (6 and 7).</summary>
    internal const int InstanceLocation = 8;

    /// <summary>The GPU data: indices 0 .. 3*TriangleCount-1 are the triangles as given, the rest the rotated copy.</summary>
    internal Geometry Geometry => _geometry;

    /// <summary>Where the rotated copy of the triangles starts in <see cref="Geometry"/>'s indices.</summary>
    internal int FlatIndexStart => TriangleCount * 3;

    /// <summary>
    /// The wireframe copy: 3*TriangleCount vertices of <see cref="WireframeVertex"/> (and of the mesh's second stream,
    /// if any), drawn in order, each triangle rotated so its first vertex comes last. Made on first use from the GPU data
    /// (read back once), and again after a skinned or morphed mesh changed.
    /// </summary>
    internal Geometry WireframeGeometry
    {
        get
        {
            if (_wireframe != null && !_wireframeStale) return _wireframe;
            int vertexCount = VertexCount, indexCount = TriangleCount * 3;
            var vertices = ArrayPool<Vertex3D>.Shared.Rent(Math.Max(1, vertexCount));
            // The GPU holds the triangles twice (see the remarks); only the first copy is wanted.
            var indices = ArrayPool<uint>.Shared.Rent(Math.Max(1, _geometry.IndexCount));
            try
            {
                _geometry.ReadVertices(vertices.AsSpan(0, vertexCount));
                _geometry.ReadIndices(indices.AsSpan(0, _geometry.IndexCount));
                var v = vertices.AsSpan(0, vertexCount);
                var t = indices.AsSpan(0, indexCount);
                _wireframe = _animation switch
                {
                    MeshAnimation.Skinned => BuildWireframe(v, ReadExtra<BoneWeights>(), t, BoneWeights.Layout, _wireframe),
                    MeshAnimation.Morphed => BuildWireframe(v, ReadExtra<MorphTarget>(), t, MorphTarget.Layout, _wireframe),
                    _ => BuildWireframe(v, t, _wireframe),
                };
                _wireframeStale = false;
            }
            finally
            {
                ArrayPool<Vertex3D>.Shared.Return(vertices);
                ArrayPool<uint>.Shared.Return(indices);
            }
            return _wireframe;
        }
    }

    /// <summary>
    /// Creates a mesh. <paramref name="triangleIndices"/> holds three indices per triangle, each less than the number of
    /// vertices. Pass <paramref name="dynamic"/> when the mesh will be updated often.
    /// </summary>
    /// <exception cref="ArgumentException">The index count is not a multiple of 3, or an index is out of range.</exception>
    public static Mesh Create(ReadOnlySpan<Vertex3D> vertices, ReadOnlySpan<uint> triangleIndices, bool dynamic = false)
    {
        CheckTriangles(triangleIndices);
        var both = WithRotatedCopy(triangleIndices);
        try
        {
            return new Mesh(Geometry.Create(Vertex3D.Layout, vertices, both.AsSpan(0, triangleIndices.Length * 2), dynamic),
                triangleIndices.Length / 3);
        }
        finally
        {
            ArrayPool<uint>.Shared.Return(both);
        }
    }

    /// <summary>
    /// Creates a skinned mesh: <paramref name="vertices"/> in the bind pose and one <see cref="BoneWeights"/> per vertex.
    /// A draw passes one matrix per bone (see <see cref="Frame.DrawMesh"/>): each vertex becomes the weighted sum of
    /// itself moved by its bones' matrices, before the world matrix and the lighting. Otherwise as <see cref="Create"/>.
    /// </summary>
    /// <exception cref="ArgumentException">
    /// The weights are not one per vertex, a bone index is <see cref="MaxBones"/> or more, or as for <see cref="Create"/>.
    /// </exception>
    public static Mesh CreateSkinned(ReadOnlySpan<Vertex3D> vertices, ReadOnlySpan<BoneWeights> weights,
        ReadOnlySpan<uint> triangleIndices, bool dynamic = false)
    {
        CheckTriangles(triangleIndices);
        CheckExtraCount(weights.Length, vertices.Length, "weights", "bone weights");
        int boneCount = 0;
        for (int i = 0; i < weights.Length; i++)
        {
            var w = weights[i];
            int highest = Math.Max(Math.Max(w.B0, w.B1), Math.Max(w.B2, w.B3));
            if (highest >= MaxBones)
                throw new ArgumentException(
                    $"Vertex {i} names bone {highest}, but a mesh can have at most {MaxBones} bones (indices 0..{MaxBones - 1}).",
                    nameof(weights));
            if (w.W0 != 0) boneCount = Math.Max(boneCount, w.B0 + 1);
            if (w.W1 != 0) boneCount = Math.Max(boneCount, w.B1 + 1);
            if (w.W2 != 0) boneCount = Math.Max(boneCount, w.B2 + 1);
            if (w.W3 != 0) boneCount = Math.Max(boneCount, w.B3 + 1);
        }
        var both = WithRotatedCopy(triangleIndices);
        try
        {
            return new Mesh(Geometry.Create(Vertex3D.Layout, vertices, BoneWeights.Layout, weights,
                both.AsSpan(0, triangleIndices.Length * 2), dynamic), triangleIndices.Length / 3, MeshAnimation.Skinned, boneCount);
        }
        finally
        {
            ArrayPool<uint>.Shared.Return(both);
        }
    }

    /// <summary>
    /// Creates a morphed mesh: <paramref name="vertices"/> is the first frame and <paramref name="second"/> the second
    /// frame's position and normal for each vertex. A draw blends between them by its morph factor (see
    /// <see cref="Frame.DrawMesh"/>). Change the pair with <see cref="Update"/> (first frame) and <see cref="UpdateMorph"/>
    /// (second). Otherwise as <see cref="Create"/>.
    /// </summary>
    /// <exception cref="ArgumentException">The second frame is not one per vertex, or as for <see cref="Create"/>.</exception>
    public static Mesh CreateMorphed(ReadOnlySpan<Vertex3D> vertices, ReadOnlySpan<MorphTarget> second,
        ReadOnlySpan<uint> triangleIndices, bool dynamic = false)
    {
        CheckTriangles(triangleIndices);
        CheckExtraCount(second.Length, vertices.Length, nameof(second), "second-frame vertices");
        var both = WithRotatedCopy(triangleIndices);
        try
        {
            return new Mesh(Geometry.Create(Vertex3D.Layout, vertices, MorphTarget.Layout, second,
                both.AsSpan(0, triangleIndices.Length * 2), dynamic), triangleIndices.Length / 3, MeshAnimation.Morphed);
        }
        finally
        {
            ArrayPool<uint>.Shared.Return(both);
        }
    }

    /// <summary>
    /// Replaces all vertices and triangles; the GPU buffers grow when needed. Same rules as <see cref="Create"/>. A skinned
    /// mesh keeps its weights and a morphed mesh its second frame, so for them the vertex count must stay the same.
    /// </summary>
    /// <exception cref="ArgumentException">As for <see cref="Create"/>, or a skinned or morphed mesh given another vertex count.</exception>
    public void Update(ReadOnlySpan<Vertex3D> vertices, ReadOnlySpan<uint> triangleIndices)
    {
        CheckTriangles(triangleIndices);
        var both = WithRotatedCopy(triangleIndices);
        try
        {
            _geometry.Update(vertices, both.AsSpan(0, triangleIndices.Length * 2));
            TriangleCount = triangleIndices.Length / 3;
        }
        finally
        {
            ArrayPool<uint>.Shared.Return(both);
        }
        if (_wireframe == null) return;
        if (_animation == MeshAnimation.None) BuildWireframe(vertices, triangleIndices, _wireframe);
        else _wireframeStale = true;
    }

    /// <summary>
    /// Replaces the second frame of a morphed mesh, one <see cref="MorphTarget"/> per vertex; only that is uploaded. With
    /// <see cref="Update"/> for the first frame, this moves the mesh to another pair of frames.
    /// </summary>
    /// <exception cref="InvalidOperationException">The mesh is not morphed.</exception>
    /// <exception cref="ArgumentException">The count differs from <see cref="VertexCount"/>.</exception>
    public void UpdateMorph(ReadOnlySpan<MorphTarget> second)
    {
        if (_animation != MeshAnimation.Morphed)
            throw new InvalidOperationException("UpdateMorph needs a morphed mesh. Create it with Mesh.CreateMorphed.");
        CheckExtraCount(second.Length, VertexCount, nameof(second), "second-frame vertices");
        _geometry.UpdateExtraVertices(second);
        if (_wireframe != null) _wireframeStale = true;
    }

    public void Dispose()
    {
        _geometry.Dispose();
        _wireframe?.Dispose();
    }

    private static void CheckTriangles(ReadOnlySpan<uint> indices)
    {
        if (indices.Length % 3 != 0)
            throw new ArgumentException(
                $"The index count must be a multiple of 3 (three indices per triangle) but is {indices.Length}.",
                "triangleIndices");
    }

    private static void CheckExtraCount(int count, int vertexCount, string parameter, string what)
    {
        if (count != vertexCount)
            throw new ArgumentException($"The mesh needs one of its {what} per vertex: {vertexCount} vertices but {count} were given.", parameter);
    }

    /// <summary>A pooled array holding the indices, then each triangle rotated so its first vertex comes last.</summary>
    private static uint[] WithRotatedCopy(ReadOnlySpan<uint> indices)
    {
        int n = indices.Length;
        var both = ArrayPool<uint>.Shared.Rent(Math.Max(1, n * 2));
        indices.CopyTo(both);
        for (int i = 0; i < n; i += 3)
        {
            both[n + i] = indices[i + 1];
            both[n + i + 1] = indices[i + 2];
            both[n + i + 2] = indices[i];
        }
        return both;
    }

    /// <summary>The second stream read back from the GPU (for the wireframe copy only, which is rarely made).</summary>
    private T[] ReadExtra<T>() where T : unmanaged
    {
        var extra = new T[VertexCount];
        _geometry.ReadExtraVertices<T>(extra);
        return extra;
    }

    /// <summary>
    /// Fills <paramref name="into"/> (or a new geometry) with the wireframe copy: triangle (a, b, c) becomes vertices
    /// b, c, a with barycentric coordinates (1,0,0), (0,1,0), (0,0,1), drawn with indices 0, 1, 2, ...
    /// The indices were checked against the vertices already.
    /// </summary>
    private static Geometry BuildWireframe(ReadOnlySpan<Vertex3D> vertices, ReadOnlySpan<uint> indices, Geometry? into)
    {
        int n = indices.Length;
        var expanded = ArrayPool<WireframeVertex>.Shared.Rent(Math.Max(1, n));
        var order = ArrayPool<uint>.Shared.Rent(Math.Max(1, n));
        try
        {
            Expand(vertices, indices, expanded, order);
            if (into == null)
                return Geometry.Create(WireframeVertex.Layout, expanded.AsSpan(0, n), (ReadOnlySpan<uint>)order.AsSpan(0, n), dynamic: true);
            into.Update(expanded.AsSpan(0, n), (ReadOnlySpan<uint>)order.AsSpan(0, n));
            return into;
        }
        finally
        {
            ArrayPool<WireframeVertex>.Shared.Return(expanded);
            ArrayPool<uint>.Shared.Return(order);
        }
    }

    /// <summary>The wireframe copy of a mesh with a second stream: that stream expanded and rotated as the vertices are.</summary>
    private static Geometry BuildWireframe<TExtra>(ReadOnlySpan<Vertex3D> vertices, ReadOnlySpan<TExtra> extra,
        ReadOnlySpan<uint> indices, VertexLayout extraLayout, Geometry? into) where TExtra : unmanaged
    {
        int n = indices.Length;
        var expanded = ArrayPool<WireframeVertex>.Shared.Rent(Math.Max(1, n));
        var expandedExtra = ArrayPool<TExtra>.Shared.Rent(Math.Max(1, n));
        var order = ArrayPool<uint>.Shared.Rent(Math.Max(1, n));
        try
        {
            Expand(vertices, indices, expanded, order);
            for (int i = 0; i < n; i += 3)
            {
                expandedExtra[i] = extra[(int)indices[i + 1]];
                expandedExtra[i + 1] = extra[(int)indices[i + 2]];
                expandedExtra[i + 2] = extra[(int)indices[i]];
            }
            var v = expanded.AsSpan(0, n);
            var x = expandedExtra.AsSpan(0, n);
            var o = (ReadOnlySpan<uint>)order.AsSpan(0, n);
            if (into == null) return Geometry.Create<WireframeVertex, TExtra>(WireframeVertex.Layout, v, extraLayout, x, o, dynamic: true);
            into.Update<WireframeVertex, TExtra>(v, x, o);
            return into;
        }
        finally
        {
            ArrayPool<WireframeVertex>.Shared.Return(expanded);
            ArrayPool<TExtra>.Shared.Return(expandedExtra);
            ArrayPool<uint>.Shared.Return(order);
        }
    }

    private static void Expand(ReadOnlySpan<Vertex3D> vertices, ReadOnlySpan<uint> indices, WireframeVertex[] expanded, uint[] order)
    {
        int n = indices.Length;
        for (int i = 0; i < n; i += 3)
        {
            expanded[i] = new WireframeVertex { Vertex = vertices[(int)indices[i + 1]], Barycentric = Vector3.UnitX };
            expanded[i + 1] = new WireframeVertex { Vertex = vertices[(int)indices[i + 2]], Barycentric = Vector3.UnitY };
            expanded[i + 2] = new WireframeVertex { Vertex = vertices[(int)indices[i]], Barycentric = Vector3.UnitZ };
        }
        for (int i = 0; i < n; i++) order[i] = (uint)i;
    }
}

/// <summary>How a mesh is animated in the shader; picks the classic shader's program.</summary>
internal enum MeshAnimation { None, Skinned, Morphed }

/// <summary>A vertex of a mesh's wireframe copy: the vertex and its barycentric coordinate in its triangle. 56 bytes.</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct WireframeVertex
{
    public Vertex3D Vertex;
    public Vector3 Barycentric;

    internal static readonly VertexLayout Layout = new(
        new VertexElement("aPosition", VertexFormat.Float3),
        new VertexElement("aNormal", VertexFormat.Float3),
        new VertexElement("aColor", VertexFormat.Byte4Normalized),
        new VertexElement("aTexCoord0", VertexFormat.Float2),
        new VertexElement("aTexCoord1", VertexFormat.Float2),
        new VertexElement("aBarycentric", VertexFormat.Float3));
}

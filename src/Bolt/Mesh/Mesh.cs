using System.Buffers;
using System.Numerics;
using System.Runtime.InteropServices;

namespace Bolt;

/// <summary>
/// Triangles on the GPU: vertices and 32-bit indices, three indices per triangle. Keeps no copy in main memory; the
/// caller owns the data and passes all of it again to <see cref="Update"/>. Dispose it when done.
/// </summary>
/// <remarks>
/// The GPU index buffer holds the triangles twice: as given, then each rotated by one place (a, b, c becomes b, c, a,
/// which keeps the winding). Flat shading draws the second copy: Direct3D, and so Blitz3D, colours a flat triangle with
/// its first vertex, while OpenGL ES takes the last.
/// A mesh drawn in wireframe also gets a wireframe copy on the GPU: every triangle with vertices of its own (rotated the
/// same way) and barycentric coordinates. It is made from the GPU data the first time it is needed, and from then on
/// rebuilt by <see cref="Update"/>.
/// </remarks>
public sealed class Mesh : IDisposable
{
    private readonly Geometry _geometry;
    private Geometry? _wireframe;

    private Mesh(Geometry geometry, int triangleCount)
    {
        _geometry = geometry;
        TriangleCount = triangleCount;
    }

    /// <summary>True once <see cref="Dispose"/> was called.</summary>
    public bool IsDisposed => _geometry.IsDisposed;

    /// <summary>Number of vertices.</summary>
    public int VertexCount => _geometry.VertexCount;

    /// <summary>Number of triangles.</summary>
    public int TriangleCount { get; private set; }

    /// <summary>The GPU data: indices 0 .. 3*TriangleCount-1 are the triangles as given, the rest the rotated copy.</summary>
    internal Geometry Geometry => _geometry;

    /// <summary>Where the rotated copy of the triangles starts in <see cref="Geometry"/>'s indices.</summary>
    internal int FlatIndexStart => TriangleCount * 3;

    /// <summary>
    /// The wireframe copy: 3*TriangleCount vertices of <see cref="WireframeVertex"/>, drawn in order, each triangle
    /// rotated so its first vertex comes last. Made on first use from the GPU data (read back once).
    /// </summary>
    internal Geometry WireframeGeometry
    {
        get
        {
            if (_wireframe != null) return _wireframe;
            var device = GraphicsDevice.Require();
            int vertexCount = VertexCount, indexCount = TriangleCount * 3;
            var vertices = ArrayPool<Vertex3D>.Shared.Rent(Math.Max(1, vertexCount));
            var indices = ArrayPool<uint>.Shared.Rent(Math.Max(1, indexCount));
            try
            {
                device.ReadBuffer(_geometry.VertexBuffer, MemoryMarshal.AsBytes(vertices.AsSpan(0, vertexCount)));
                device.ReadBuffer(_geometry.IndexBuffer, MemoryMarshal.AsBytes(indices.AsSpan(0, indexCount)));
                _wireframe = BuildWireframe(vertices.AsSpan(0, vertexCount), indices.AsSpan(0, indexCount), null);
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

    /// <summary>Replaces all vertices and triangles; the GPU buffers grow when needed. Same rules as <see cref="Create"/>.</summary>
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
        if (_wireframe != null) BuildWireframe(vertices, triangleIndices, _wireframe);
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
            for (int i = 0; i < n; i += 3)
            {
                expanded[i] = new WireframeVertex { Vertex = vertices[(int)indices[i + 1]], Barycentric = Vector3.UnitX };
                expanded[i + 1] = new WireframeVertex { Vertex = vertices[(int)indices[i + 2]], Barycentric = Vector3.UnitY };
                expanded[i + 2] = new WireframeVertex { Vertex = vertices[(int)indices[i]], Barycentric = Vector3.UnitZ };
            }
            for (int i = 0; i < n; i++) order[i] = (uint)i;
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
}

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

namespace Bolt;

/// <summary>
/// Triangles on the GPU: vertices and 32-bit indices, three indices per triangle. Keeps no copy in main memory; the
/// caller owns the data and passes all of it again to <see cref="Update"/>. Dispose it when done.
/// </summary>
public sealed class Mesh : IDisposable
{
    private readonly Geometry _geometry;

    private Mesh(Geometry geometry) => _geometry = geometry;

    /// <summary>Number of vertices.</summary>
    public int VertexCount => _geometry.VertexCount;

    /// <summary>Number of triangles.</summary>
    public int TriangleCount => _geometry.IndexCount / 3;

    internal Geometry Geometry => _geometry;

    /// <summary>
    /// Creates a mesh. <paramref name="triangleIndices"/> holds three indices per triangle, each less than the number of
    /// vertices. Pass <paramref name="dynamic"/> when the mesh will be updated often.
    /// </summary>
    /// <exception cref="ArgumentException">The index count is not a multiple of 3, or an index is out of range.</exception>
    public static Mesh Create(ReadOnlySpan<Vertex3D> vertices, ReadOnlySpan<uint> triangleIndices, bool dynamic = false)
    {
        CheckTriangles(triangleIndices);
        return new Mesh(Geometry.Create(Vertex3D.Layout, vertices, triangleIndices, dynamic));
    }

    /// <summary>Replaces all vertices and triangles; the GPU buffers grow when needed. Same rules as <see cref="Create"/>.</summary>
    public void Update(ReadOnlySpan<Vertex3D> vertices, ReadOnlySpan<uint> triangleIndices)
    {
        CheckTriangles(triangleIndices);
        _geometry.Update(vertices, triangleIndices);
    }

    public void Dispose() => _geometry.Dispose();

    private static void CheckTriangles(ReadOnlySpan<uint> indices)
    {
        if (indices.Length % 3 != 0)
            throw new ArgumentException(
                $"The index count must be a multiple of 3 (three indices per triangle) but is {indices.Length}.",
                "triangleIndices");
    }
}

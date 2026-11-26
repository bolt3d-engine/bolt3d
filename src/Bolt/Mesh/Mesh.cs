using System.Buffers;

namespace Bolt;

/// <summary>
/// Triangles on the GPU: vertices and 32-bit indices, three indices per triangle. Keeps no copy in main memory; the
/// caller owns the data and passes all of it again to <see cref="Update"/>. Dispose it when done.
/// </summary>
/// <remarks>
/// The GPU index buffer holds the triangles twice: as given, then each rotated by one place (a, b, c becomes b, c, a,
/// which keeps the winding). Flat shading draws the second copy: Direct3D, and so Blitz3D, colours a flat triangle with
/// its first vertex, while OpenGL ES takes the last.
/// </remarks>
public sealed class Mesh : IDisposable
{
    private readonly Geometry _geometry;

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
    }

    public void Dispose() => _geometry.Dispose();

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
}

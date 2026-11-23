using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Bolt.Graphics.Gpu;

namespace Bolt;

/// <summary>A mesh: a vertex buffer, a 32-bit index buffer and the layout that describes the vertices.</summary>
public sealed class Geometry : GraphicsResource
{
    private readonly GpuHandle _vertexBuffer;
    private readonly GpuHandle _indexBuffer;

    private Geometry(VertexLayout layout, GpuHandle vertexBuffer, GpuHandle indexBuffer, int vertexCount, int indexCount)
    {
        Layout = layout;
        _vertexBuffer = vertexBuffer;
        _indexBuffer = indexBuffer;
        VertexCount = vertexCount;
        IndexCount = indexCount;
    }

    public VertexLayout Layout { get; }

    public int IndexCount { get; private set; }

    /// <summary>Number of vertices; every index is less than this.</summary>
    public int VertexCount { get; private set; }

    internal GpuHandle VertexBuffer
    {
        get { ThrowIfDisposed(); return _vertexBuffer; }
    }

    internal GpuHandle IndexBuffer
    {
        get { ThrowIfDisposed(); return _indexBuffer; }
    }

    /// <summary>Creates a mesh. <typeparamref name="T"/> must be exactly as large as <c>layout.Stride</c>.</summary>
    public static Geometry Create<T>(VertexLayout layout, ReadOnlySpan<T> vertices, ReadOnlySpan<uint> indices, bool dynamic = false)
        where T : unmanaged
    {
        ArgumentNullException.ThrowIfNull(layout);
        CheckStride<T>(layout);
        CheckIndices(indices, vertices.Length);
        GraphicsDevice.CheckThread();
        var device = GraphicsDevice.Require();
        var vb = device.CreateBuffer(BufferKind.Vertex, Math.Max(1, vertices.Length * layout.Stride), dynamic);
        GpuHandle ib = default;
        try
        {
            ib = device.CreateBuffer(BufferKind.Index, Math.Max(4, indices.Length * sizeof(uint)), dynamic);
            device.UpdateBuffer(vb, MemoryMarshal.AsBytes(vertices));
            device.UpdateBuffer(ib, MemoryMarshal.AsBytes(indices));
        }
        catch
        {
            device.DestroyBuffer(vb);
            if (ib.IsValid) device.DestroyBuffer(ib);
            throw;
        }
        return new Geometry(layout, vb, ib, vertices.Length, indices.Length);
    }

    /// <summary>Replaces all vertices and indices; the buffers grow when needed.</summary>
    public void Update<T>(ReadOnlySpan<T> vertices, ReadOnlySpan<uint> indices) where T : unmanaged
    {
        ThrowIfDisposed();
        GraphicsDevice.CheckThread();
        CheckStride<T>(Layout);
        CheckIndices(indices, vertices.Length);
        var device = GraphicsDevice.Require();
        device.UpdateBuffer(_vertexBuffer, MemoryMarshal.AsBytes(vertices));
        device.UpdateBuffer(_indexBuffer, MemoryMarshal.AsBytes(indices));
        VertexCount = vertices.Length;
        IndexCount = indices.Length;
    }

    /// <summary>Checked once here, so drawing never reads past the vertex buffer.</summary>
    private static void CheckIndices(ReadOnlySpan<uint> indices, int vertexCount)
    {
        for (int i = 0; i < indices.Length; i++)
        {
            if (indices[i] >= (uint)vertexCount)
                throw new ArgumentException(
                    $"Index {indices[i]} (at position {i}) is out of range: the geometry has {vertexCount} vertices, so indices must be less than {vertexCount}.",
                    nameof(indices));
        }
    }

    private static void CheckStride<T>(VertexLayout layout) where T : unmanaged
    {
        int size = Unsafe.SizeOf<T>();
        if (size != layout.Stride)
            throw new ArgumentException(
                $"The vertex type {typeof(T).Name} is {size} bytes but the layout's stride is {layout.Stride} bytes. Make the layout match the struct.");
    }

    private protected override void Free(IGpuDevice device)
    {
        device.DestroyBuffer(_vertexBuffer);
        device.DestroyBuffer(_indexBuffer);
    }

    private protected override string Describe() => $"Geometry ({IndexCount} indices)";
}

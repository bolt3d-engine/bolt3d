using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Bolt.Graphics.Gpu;

namespace Bolt;

/// <summary>
/// A mesh: a vertex buffer, a 32-bit index buffer and the layout that describes the vertices. It may have a second
/// vertex stream (<see cref="ExtraLayout"/>): more attributes per vertex in a buffer of their own, one element per
/// vertex, which can be replaced without the first (see <see cref="UpdateExtraVertices"/>). Both are drawn together.
/// </summary>
public sealed class Geometry : GraphicsResource
{
    private readonly GpuHandle _vertexBuffer;
    private readonly GpuHandle _indexBuffer;
    private readonly GpuHandle _extraBuffer;   // default without a second stream

    private Geometry(VertexLayout layout, GpuHandle vertexBuffer, GpuHandle indexBuffer, int vertexCount, int indexCount,
        VertexLayout? extraLayout = null, GpuHandle extraBuffer = default)
    {
        Layout = layout;
        _vertexBuffer = vertexBuffer;
        _indexBuffer = indexBuffer;
        VertexCount = vertexCount;
        IndexCount = indexCount;
        ExtraLayout = extraLayout;
        _extraBuffer = extraBuffer;
    }

    public VertexLayout Layout { get; }

    /// <summary>The layout of the second vertex stream, or null when there is none.</summary>
    public VertexLayout? ExtraLayout { get; }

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

    /// <summary>The second stream's buffer; default when there is none.</summary>
    internal GpuHandle ExtraVertexBuffer
    {
        get { ThrowIfDisposed(); return _extraBuffer; }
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

    /// <summary>
    /// Creates a mesh with a second vertex stream: <paramref name="extraVertices"/> holds one element per vertex, laid
    /// out as <paramref name="extraLayout"/>, whose attribute locations must not overlap <paramref name="layout"/>'s (give
    /// it a <see cref="VertexLayout.FirstLocation"/> past them). Each type must be exactly as large as its layout's stride.
    /// </summary>
    /// <exception cref="ArgumentException">A stride does not match, the counts differ, the locations overlap or go beyond the
    /// device's vertex attributes (16 at least, OpenGL's guaranteed minimum), or an index is out of range.</exception>
    public static Geometry Create<T, TExtra>(VertexLayout layout, ReadOnlySpan<T> vertices, VertexLayout extraLayout,
        ReadOnlySpan<TExtra> extraVertices, ReadOnlySpan<uint> indices, bool dynamic = false)
        where T : unmanaged where TExtra : unmanaged
    {
        ArgumentNullException.ThrowIfNull(layout);
        ArgumentNullException.ThrowIfNull(extraLayout);
        CheckStride<T>(layout);
        CheckStride<TExtra>(extraLayout);
        CheckExtraCount(extraVertices.Length, vertices.Length);
        int firstEnd = layout.FirstLocation + layout.Elements.Count, extraEnd = extraLayout.FirstLocation + extraLayout.Elements.Count;
        if (extraLayout.FirstLocation < firstEnd && layout.FirstLocation < extraEnd)
            throw new ArgumentException(
                $"The extra layout feeds attribute locations {extraLayout.FirstLocation}..{extraEnd - 1}, which overlap the first layout's " +
                $"{layout.FirstLocation}..{firstEnd - 1}. Give the extra layout a first location of {firstEnd} or more.", nameof(extraLayout));
        CheckIndices(indices, vertices.Length);
        GraphicsDevice.CheckThread();
        var device = GraphicsDevice.Require();
        int attributes = device.MaxVertexAttributes;
        CheckAttributeRoom(layout, firstEnd, attributes, "first", nameof(layout));
        CheckAttributeRoom(extraLayout, extraEnd, attributes, "extra", nameof(extraLayout));
        var vb = device.CreateBuffer(BufferKind.Vertex, Math.Max(1, vertices.Length * layout.Stride), dynamic);
        GpuHandle ib = default, xb = default;
        try
        {
            ib = device.CreateBuffer(BufferKind.Index, Math.Max(4, indices.Length * sizeof(uint)), dynamic);
            xb = device.CreateBuffer(BufferKind.Vertex, Math.Max(1, extraVertices.Length * extraLayout.Stride), dynamic);
            device.UpdateBuffer(vb, MemoryMarshal.AsBytes(vertices));
            device.UpdateBuffer(ib, MemoryMarshal.AsBytes(indices));
            device.UpdateBuffer(xb, MemoryMarshal.AsBytes(extraVertices));
        }
        catch
        {
            device.DestroyBuffer(vb);
            if (ib.IsValid) device.DestroyBuffer(ib);
            if (xb.IsValid) device.DestroyBuffer(xb);
            throw;
        }
        return new Geometry(layout, vb, ib, vertices.Length, indices.Length, extraLayout, xb);
    }

    /// <summary>
    /// Replaces all vertices and indices; the buffers grow when needed. With a second stream the vertex count must stay
    /// the same (the stream keeps one element per vertex); <see cref="Update{T, TExtra}"/> replaces both and may change it.
    /// </summary>
    public void Update<T>(ReadOnlySpan<T> vertices, ReadOnlySpan<uint> indices) where T : unmanaged
    {
        ThrowIfDisposed();
        GraphicsDevice.CheckThread();
        CheckStride<T>(Layout);
        if (ExtraLayout != null && vertices.Length != VertexCount)
            throw new ArgumentException(
                $"The geometry has an extra vertex stream of {VertexCount} elements, so an update of the vertices alone must keep " +
                $"{VertexCount} vertices but {vertices.Length} were given. Update both streams together to change the count.", nameof(vertices));
        CheckIndices(indices, vertices.Length);
        var device = GraphicsDevice.Require();
        device.UpdateBuffer(_vertexBuffer, MemoryMarshal.AsBytes(vertices));
        device.UpdateBuffer(_indexBuffer, MemoryMarshal.AsBytes(indices));
        VertexCount = vertices.Length;
        IndexCount = indices.Length;
    }

    /// <summary>Replaces both vertex streams and the indices; the vertex count may change. Needs a second stream.</summary>
    /// <exception cref="InvalidOperationException">The geometry has no second stream.</exception>
    public void Update<T, TExtra>(ReadOnlySpan<T> vertices, ReadOnlySpan<TExtra> extraVertices, ReadOnlySpan<uint> indices)
        where T : unmanaged where TExtra : unmanaged
    {
        ThrowIfDisposed();
        GraphicsDevice.CheckThread();
        var extraLayout = RequireExtra();
        CheckStride<T>(Layout);
        CheckStride<TExtra>(extraLayout);
        CheckExtraCount(extraVertices.Length, vertices.Length);
        CheckIndices(indices, vertices.Length);
        var device = GraphicsDevice.Require();
        device.UpdateBuffer(_vertexBuffer, MemoryMarshal.AsBytes(vertices));
        device.UpdateBuffer(_extraBuffer, MemoryMarshal.AsBytes(extraVertices));
        device.UpdateBuffer(_indexBuffer, MemoryMarshal.AsBytes(indices));
        VertexCount = vertices.Length;
        IndexCount = indices.Length;
    }

    /// <summary>Replaces the second stream alone, one element per vertex (<see cref="VertexCount"/> of them).</summary>
    /// <exception cref="InvalidOperationException">The geometry has no second stream.</exception>
    public void UpdateExtraVertices<TExtra>(ReadOnlySpan<TExtra> extraVertices) where TExtra : unmanaged
    {
        ThrowIfDisposed();
        GraphicsDevice.CheckThread();
        CheckStride<TExtra>(RequireExtra());
        CheckExtraCount(extraVertices.Length, VertexCount);
        GraphicsDevice.Require().UpdateBuffer(_extraBuffer, MemoryMarshal.AsBytes(extraVertices));
    }

    /// <summary>
    /// Reads the second stream back from the GPU into the first <see cref="VertexCount"/> elements of
    /// <paramref name="destination"/>, as <see cref="ReadVertices"/> does for the first. This waits for the GPU.
    /// </summary>
    /// <exception cref="InvalidOperationException">The geometry has no second stream.</exception>
    public void ReadExtraVertices<TExtra>(Span<TExtra> destination) where TExtra : unmanaged
    {
        ThrowIfDisposed();
        GraphicsDevice.CheckThread();
        CheckStride<TExtra>(RequireExtra());
        if (destination.Length < VertexCount)
            throw new ArgumentException(
                $"The geometry has {VertexCount} vertices but the destination holds only {destination.Length}.", nameof(destination));
        if (VertexCount == 0) return;
        GraphicsDevice.Require().ReadBuffer(_extraBuffer, MemoryMarshal.AsBytes(destination[..VertexCount]));
    }

    private VertexLayout RequireExtra() => ExtraLayout ?? throw new InvalidOperationException(
        "The geometry has no extra vertex stream. Create it with one (Geometry.Create with an extra layout) to update or read one.");

    private static void CheckExtraCount(int extraCount, int vertexCount)
    {
        if (extraCount != vertexCount)
            throw new ArgumentException(
                $"The extra vertex stream needs one element per vertex: {vertexCount} vertices but {extraCount} extra elements were given.",
                "extraVertices");
    }

    /// <summary>
    /// Reads the vertices back from the GPU into the first <see cref="VertexCount"/> elements of
    /// <paramref name="destination"/>; the rest is left alone. <typeparamref name="T"/> must be exactly as large as
    /// <c>Layout.Stride</c> and the destination at least <see cref="VertexCount"/> long (<see cref="ArgumentException"/>
    /// otherwise). Works inside or outside a frame, on the graphics thread. This waits for the GPU, so avoid calling it
    /// every frame.
    /// </summary>
    /// <exception cref="ObjectDisposedException">The geometry was disposed.</exception>
    public void ReadVertices<T>(Span<T> destination) where T : unmanaged
    {
        ThrowIfDisposed();
        GraphicsDevice.CheckThread();
        CheckStride<T>(Layout);
        if (destination.Length < VertexCount)
            throw new ArgumentException(
                $"The geometry has {VertexCount} vertices but the destination holds only {destination.Length}.", nameof(destination));
        if (VertexCount == 0) return;
        GraphicsDevice.Require().ReadBuffer(_vertexBuffer, MemoryMarshal.AsBytes(destination[..VertexCount]));
    }

    /// <summary>
    /// Reads the indices back from the GPU into the first <see cref="IndexCount"/> elements of
    /// <paramref name="destination"/>; the rest is left alone. The destination must be at least <see cref="IndexCount"/>
    /// long (<see cref="ArgumentException"/> otherwise). Works inside or outside a frame, on the graphics thread. This
    /// waits for the GPU, so avoid calling it every frame.
    /// </summary>
    /// <exception cref="ObjectDisposedException">The geometry was disposed.</exception>
    public void ReadIndices(Span<uint> destination)
    {
        ThrowIfDisposed();
        GraphicsDevice.CheckThread();
        if (destination.Length < IndexCount)
            throw new ArgumentException(
                $"The geometry has {IndexCount} indices but the destination holds only {destination.Length}.", nameof(destination));
        if (IndexCount == 0) return;
        GraphicsDevice.Require().ReadBuffer(_indexBuffer, MemoryMarshal.AsBytes(destination[..IndexCount]));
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

    private static void CheckAttributeRoom(VertexLayout layout, int end, int attributes, string which, string parameter)
    {
        if (end > attributes)
            throw new ArgumentException(
                $"The {which} layout feeds attribute locations {layout.FirstLocation}..{end - 1}, " +
                $"but this graphics device has {attributes} vertex attributes (locations 0..{attributes - 1}). Use fewer elements " +
                "or a lower first location.", parameter);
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
        if (_extraBuffer.IsValid) device.DestroyBuffer(_extraBuffer);
    }

    private protected override string Describe() => $"Geometry ({IndexCount} indices)";
}

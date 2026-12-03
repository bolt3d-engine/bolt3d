using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Bolt.Graphics.Gpu;

namespace Bolt;

/// <summary>
/// Per-instance vertex attributes for drawing many copies of a <see cref="Geometry"/> in one draw call
/// (<see cref="Frame.Draw(Geometry, Shader, in RenderState, InstanceBuffer, ReadOnlySpan{Texture}, int, int, ReadOnlySpan{CubeTexture})"/>).
/// Holds <see cref="Count"/> elements laid out as <see cref="Layout"/>; copy i of the geometry reads element i, the same
/// for all its vertices. The layout's attribute locations must not overlap the geometry's (give it a
/// <see cref="VertexLayout.FirstLocation"/> past them); that is checked when drawing, since the buffer does not know the
/// geometry before. A matrix takes four <see cref="VertexFormat.Float4"/> elements, one location each.
/// </summary>
public sealed class InstanceBuffer : GraphicsResource
{
    private readonly GpuHandle _buffer;

    private InstanceBuffer(VertexLayout layout, GpuHandle buffer)
    {
        Layout = layout;
        _buffer = buffer;
    }

    /// <summary>How each instance's attributes are laid out, and which locations they feed.</summary>
    public VertexLayout Layout { get; }

    /// <summary>Number of instances given by the last <see cref="Update{T}"/>; a draw makes this many copies. 0 at first.</summary>
    public int Count { get; private set; }

    internal GpuHandle Buffer
    {
        get { ThrowIfDisposed(); return _buffer; }
    }

    /// <summary>
    /// Creates an empty instance buffer with room for <paramref name="capacity"/> instances; <see cref="Update{T}"/> grows
    /// it when given more.
    /// </summary>
    /// <exception cref="ArgumentException">The layout has no elements.</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="capacity"/> is below 1, or so large that the buffer
    /// would not fit in 2 GB.</exception>
    public static InstanceBuffer Create(VertexLayout layout, int capacity = 64)
    {
        ArgumentNullException.ThrowIfNull(layout);
        if (layout.Elements.Count == 0)
            throw new ArgumentException("An instance layout needs at least one element.", nameof(layout));
        ArgumentOutOfRangeException.ThrowIfLessThan(capacity, 1);
        if (capacity > int.MaxValue / layout.Stride)
            throw new ArgumentOutOfRangeException(nameof(capacity), capacity,
                $"{capacity} instances of {layout.Stride} bytes do not fit in one buffer.");
        GraphicsDevice.CheckThread();
        var buffer = GraphicsDevice.Require().CreateBuffer(BufferKind.Vertex, capacity * layout.Stride, dynamic: true);
        return new InstanceBuffer(layout, buffer);
    }

    /// <summary>
    /// Replaces all instances; <see cref="Count"/> becomes <c>instances.Length</c> and the buffer grows when needed.
    /// <typeparamref name="T"/> must be exactly as large as <c>Layout.Stride</c>.
    /// </summary>
    /// <exception cref="ArgumentException">The size of <typeparamref name="T"/> is not the layout's stride.</exception>
    /// <exception cref="ObjectDisposedException">The buffer was disposed.</exception>
    public void Update<T>(ReadOnlySpan<T> instances) where T : unmanaged
    {
        ThrowIfDisposed();
        GraphicsDevice.CheckThread();
        int size = Unsafe.SizeOf<T>();
        if (size != Layout.Stride)
            throw new ArgumentException(
                $"The instance type {typeof(T).Name} is {size} bytes but the layout's stride is {Layout.Stride} bytes. Make the layout match the struct.",
                nameof(instances));
        GraphicsDevice.Require().UpdateBuffer(_buffer, MemoryMarshal.AsBytes(instances));
        Count = instances.Length;
    }

    private protected override void Free(IGpuDevice device) => device.DestroyBuffer(_buffer);

    private protected override string Describe() => $"InstanceBuffer ({Count} instances)";
}

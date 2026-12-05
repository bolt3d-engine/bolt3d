using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Bolt.Graphics.Gpu;

namespace Bolt;

/// <summary>
/// Collects triangles into one vertex/index stream and draws them with as few calls as possible. Consecutive
/// triangles with the same texture, blend mode and scissor share one draw. Storage is unmanaged and fixed-size.
/// </summary>
internal sealed unsafe class Batcher : IDisposable
{
    private struct Command
    {
        public GpuHandle Texture;
        public BlendMode Blend;
        public Rect? Scissor;
        public int IndexStart, IndexCount;
    }

    private readonly IGpuDevice _device;
    private readonly int _maxVertices, _maxIndices;
    private readonly Vertex2D* _vertices;
    private readonly uint* _indices;
    private readonly Command[] _commands;       // one command needs at least one triangle, so this cannot overflow
    private readonly GpuHandle _shader, _vertexBuffer, _indexBuffer;
    private int _vertexCount, _indexCount, _commandCount;
    private bool _disposed;

    public Batcher(IGpuDevice device, int maxVertices = 16384, int maxIndices = 24576)
    {
        ArgumentNullException.ThrowIfNull(device);
        ArgumentOutOfRangeException.ThrowIfLessThan(maxVertices, 4);
        ArgumentOutOfRangeException.ThrowIfLessThan(maxIndices, 6);
        _device = device;
        _maxVertices = maxVertices;
        _maxIndices = maxIndices;
        _commands = new Command[maxIndices / 3];
        _vertices = (Vertex2D*)NativeMemory.Alloc((nuint)maxVertices, (nuint)sizeof(Vertex2D));
        _indices = (uint*)NativeMemory.Alloc((nuint)maxIndices, sizeof(uint));
        try
        {
            _shader = device.CreateShader(BuiltInShaders.Sprite2DVertex, BuiltInShaders.Sprite2DFragment);
            ReadOnlySpan<byte> white = [255, 255, 255, 255];
            WhiteTexture = device.CreateTexture(new TextureDesc(1, 1, TextureFilter.Nearest, TextureWrap.Clamp), white);
            _vertexBuffer = device.CreateBuffer(BufferKind.Vertex, maxVertices * sizeof(Vertex2D), true);
            _indexBuffer = device.CreateBuffer(BufferKind.Index, maxIndices * sizeof(uint), true);
        }
        catch
        {
            DestroyAll();
            throw;
        }
    }

    /// <summary>A 1x1 opaque white texture for untextured shapes.</summary>
    public GpuHandle WhiteTexture { get; }

    /// <summary>The layout of <see cref="FullScreenTriangle"/>: one vec2 position at location 0, in clip space.</summary>
    public static readonly VertexLayout FullScreenLayout = new(new VertexElement("aPosition", VertexFormat.Float2));

    private GpuHandle _fullScreenVertices, _fullScreenIndices;

    /// <summary>
    /// One triangle whose clip-space corners (-1,-1), (3,-1), (-1,3) cover the whole viewport, for full-screen passes:
    /// made on first use and freed with the batcher, which lives as long as the device (so no per-pass allocation and no
    /// <see cref="GraphicsResource"/> to count).
    /// </summary>
    public (GpuHandle Vertices, GpuHandle Indices) FullScreenTriangle()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_fullScreenIndices.IsValid) return (_fullScreenVertices, _fullScreenIndices);
        ReadOnlySpan<float> corners = [-1, -1, 3, -1, -1, 3];
        ReadOnlySpan<uint> indices = [0, 1, 2];
        var vertices = _device.CreateBuffer(BufferKind.Vertex, corners.Length * sizeof(float), false);
        try
        {
            _device.UpdateBuffer(vertices, MemoryMarshal.AsBytes(corners));
            var ib = _device.CreateBuffer(BufferKind.Index, indices.Length * sizeof(uint), false);
            try
            {
                _device.UpdateBuffer(ib, MemoryMarshal.AsBytes(indices));
            }
            catch
            {
                _device.DestroyBuffer(ib);
                throw;
            }
            _fullScreenIndices = ib;
        }
        catch
        {
            _device.DestroyBuffer(vertices);
            throw;
        }
        _fullScreenVertices = vertices;
        return (_fullScreenVertices, _fullScreenIndices);
    }

    public int PendingCommands => _commandCount;

    /// <summary>Draw calls sent by <see cref="Flush"/> since the batcher was made (one per command).</summary>
    public long DrawCallsSent { get; private set; }

    /// <summary>Quads added since the batcher was made.</summary>
    public long QuadsAdded { get; private set; }

    /// <summary>Sets uProjection so (0,0) is the top-left pixel and (width,height) the bottom-right.</summary>
    /// <remarks>
    /// The matrix uses System.Numerics row-vector convention and is sent as 16 floats in field order M11..M44.
    /// OpenGL must upload those floats with transpose = false: GLSL then reads the transposed matrix, which is
    /// exactly what <c>uProjection * vec4(position, 1)</c> needs.
    /// </remarks>
    public void SetProjection(int width, int height)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        var m = new Matrix4x4(
            2f / width, 0, 0, 0,
            0, -2f / height, 0, 0,
            0, 0, 1, 0,
            -1, 1, 0, 1);
        _device.SetUniform(_shader, "uProjection", UniformKind.Matrix4,
            MemoryMarshal.Cast<Matrix4x4, float>(new ReadOnlySpan<Matrix4x4>(in m)));
    }

    public void AddTriangle(in Vertex2D a, in Vertex2D b, in Vertex2D c, GpuHandle texture, BlendMode blend, Rect? scissor)
    {
        Reserve(3, 3, texture, blend, scissor);
        uint v = (uint)_vertexCount;
        _vertices[_vertexCount++] = a;
        _vertices[_vertexCount++] = b;
        _vertices[_vertexCount++] = c;
        _indices[_indexCount++] = v;
        _indices[_indexCount++] = v + 1;
        _indices[_indexCount++] = v + 2;
        _commands[_commandCount - 1].IndexCount += 3;
    }

    public void AddQuad(in Vertex2D topLeft, in Vertex2D topRight, in Vertex2D bottomRight, in Vertex2D bottomLeft,
        GpuHandle texture, BlendMode blend, Rect? scissor)
    {
        Reserve(4, 6, texture, blend, scissor);
        uint v = (uint)_vertexCount;
        _vertices[_vertexCount++] = topLeft;
        _vertices[_vertexCount++] = topRight;
        _vertices[_vertexCount++] = bottomRight;
        _vertices[_vertexCount++] = bottomLeft;
        _indices[_indexCount++] = v;
        _indices[_indexCount++] = v + 1;
        _indices[_indexCount++] = v + 2;
        _indices[_indexCount++] = v;
        _indices[_indexCount++] = v + 2;
        _indices[_indexCount++] = v + 3;
        _commands[_commandCount - 1].IndexCount += 6;
        QuadsAdded++;
    }

    /// <summary>Flushes if the new geometry would not fit, then makes sure the last command matches the given state.</summary>
    private void Reserve(int vertices, int indices, GpuHandle texture, BlendMode blend, Rect? scissor)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_vertexCount + vertices > _maxVertices || _indexCount + indices > _maxIndices) Flush();
        if (_commandCount > 0)
        {
            ref readonly var last = ref _commands[_commandCount - 1];
            if (last.Texture == texture && last.Blend == blend && last.Scissor == scissor) return;
        }
        _commands[_commandCount++] = new Command
        {
            Texture = texture, Blend = blend, Scissor = scissor, IndexStart = _indexCount,
        };
    }

    public void Flush()
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_commandCount == 0) return;

        _device.UpdateBuffer(_vertexBuffer, new ReadOnlySpan<byte>(_vertices, _vertexCount * sizeof(Vertex2D)));
        _device.UpdateBuffer(_indexBuffer, new ReadOnlySpan<byte>(_indices, _indexCount * sizeof(uint)));

        var call = new DrawCall
        {
            VertexBuffer = _vertexBuffer, IndexBuffer = _indexBuffer, Shader = _shader,
            Layout = Vertex2D.Layout, TextureCount = 1,
        };
        for (int i = 0; i < _commandCount; i++)
        {
            ref readonly var c = ref _commands[i];
            call.Textures[0] = c.Texture;
            call.State = new RenderState(c.Blend, DepthMode.None, CullMode.None, c.Scissor);
            call.IndexStart = c.IndexStart;
            call.IndexCount = c.IndexCount;
            _device.Draw(call);
            DrawCallsSent++;
        }

        _vertexCount = 0;
        _indexCount = 0;
        _commandCount = 0;
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        DestroyAll();
    }

    private void DestroyAll()
    {
        NativeMemory.Free(_vertices);
        NativeMemory.Free(_indices);
        if (_vertexBuffer.IsValid) _device.DestroyBuffer(_vertexBuffer);
        if (_indexBuffer.IsValid) _device.DestroyBuffer(_indexBuffer);
        if (_fullScreenVertices.IsValid) _device.DestroyBuffer(_fullScreenVertices);
        if (_fullScreenIndices.IsValid) _device.DestroyBuffer(_fullScreenIndices);
        if (WhiteTexture.IsValid) _device.DestroyTexture(WhiteTexture);
        if (_shader.IsValid) _device.DestroyShader(_shader);
    }
}

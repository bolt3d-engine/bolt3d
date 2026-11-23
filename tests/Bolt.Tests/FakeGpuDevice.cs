using System.Globalization;
using System.Numerics;
using Bolt;
using Bolt.Graphics.Gpu;

namespace Bolt.Tests;

/// <summary>Recording stand-in for the GPU. Every interface call appends one line to <see cref="Calls"/>.</summary>
internal sealed class FakeGpuDevice : IGpuDevice
{
    private int _nextId = 1;

    public List<string> Calls { get; } = new();
    public Dictionary<int, byte[]> BufferData { get; } = new();
    public byte[] LastTexturePixels { get; private set; } = Array.Empty<byte>();
    public Dictionary<(int shader, string name), float[]> Uniforms { get; } = new();

    private readonly Dictionary<int, BufferKind> _bufferKinds = new();
    private readonly List<byte[]> _vertexUploads = new();
    private readonly List<byte[]> _indexUploads = new();

    /// <summary>Indices of the most recent upload to an index buffer.</summary>
    public uint[] LastIndexData() =>
        System.Runtime.InteropServices.MemoryMarshal.Cast<byte, uint>(_indexUploads[^1]).ToArray();

    /// <summary>For each upload to a vertex buffer, the first float of its first vertex (X of the position).</summary>
    public float[] FirstVertexXOfEachVertexUpload() =>
        _vertexUploads.Select(u => BitConverter.ToSingle(u, 0)).ToArray();

    /// <summary>The most recently set Matrix4 uniform with this name, read back as a matrix.</summary>
    public Matrix4x4 LastMatrix(string name)
    {
        var f = Uniforms.Last(kv => kv.Key.name == name).Value;
        return new Matrix4x4(f[0], f[1], f[2], f[3], f[4], f[5], f[6], f[7], f[8], f[9], f[10], f[11], f[12], f[13], f[14], f[15]);
    }

    private GpuHandle Next() => new(_nextId++);

    private static string F(float v) => v.ToString(CultureInfo.InvariantCulture);

    public GpuHandle CreateTexture(in TextureDesc desc, ReadOnlySpan<byte> rgba)
    {
        Calls.Add($"CreateTexture {desc.Width}x{desc.Height} {desc.Filter} {desc.Wrap}");
        LastTexturePixels = rgba.ToArray();
        return Next();
    }

    public void UpdateTexture(GpuHandle texture, int x, int y, int width, int height, ReadOnlySpan<byte> rgba)
    {
        Calls.Add($"UpdateTexture {texture.Id} {x},{y} {width}x{height}");
        LastTexturePixels = rgba.ToArray();
    }

    public void SetTextureSampling(GpuHandle texture, TextureFilter filter, TextureWrap wrap) =>
        Calls.Add($"SetTextureSampling {texture.Id} {filter} {wrap}");

    public void GenerateMipmaps(GpuHandle texture) => Calls.Add($"GenerateMipmaps {texture.Id}");

    public void DestroyTexture(GpuHandle texture) => Calls.Add($"DestroyTexture {texture.Id}");

    public GpuHandle CreateShader(string vertexSource, string fragmentSource)
    {
        Calls.Add("CreateShader");
        return Next();
    }

    public void SetUniform(GpuHandle shader, string name, UniformKind kind, ReadOnlySpan<float> values)
    {
        Calls.Add($"SetUniform {shader.Id} {name} {kind} [{string.Join(",", values.ToArray().Select(F))}]");
        Uniforms[(shader.Id, name)] = values.ToArray();
    }

    public void DestroyShader(GpuHandle shader) => Calls.Add($"DestroyShader {shader.Id}");

    public GpuHandle CreateBuffer(BufferKind kind, int sizeInBytes, bool dynamic)
    {
        Calls.Add($"CreateBuffer {kind} {sizeInBytes} dynamic={dynamic}");
        var handle = Next();
        _bufferKinds[handle.Id] = kind;
        return handle;
    }

    public void UpdateBuffer(GpuHandle buffer, ReadOnlySpan<byte> data)
    {
        Calls.Add($"UpdateBuffer {buffer.Id} {data.Length}");
        BufferData[buffer.Id] = data.ToArray();
        (_bufferKinds.GetValueOrDefault(buffer.Id) == BufferKind.Vertex ? _vertexUploads : _indexUploads).Add(data.ToArray());
    }

    public void DestroyBuffer(GpuHandle buffer) => Calls.Add($"DestroyBuffer {buffer.Id}");

    public GpuHandle CreateRenderTarget(GpuHandle colorTexture, bool withDepth)
    {
        Calls.Add($"CreateRenderTarget color={colorTexture.Id} depth={withDepth}");
        return Next();
    }

    public void DestroyRenderTarget(GpuHandle target) => Calls.Add($"DestroyRenderTarget {target.Id}");

    public void SetTarget(GpuHandle target, int width, int height) =>
        Calls.Add($"SetTarget {target.Id} {width}x{height}");

    public void Clear(Color color, bool clearDepth) =>
        Calls.Add($"Clear {color.R},{color.G},{color.B},{color.A} depth={clearDepth}");

    public void Draw(in DrawCall call)
    {
        var tex = new List<int>();
        for (int i = 0; i < call.TextureCount; i++) tex.Add(call.Textures[i].Id);
        Calls.Add($"Draw vb={call.VertexBuffer.Id} ib={call.IndexBuffer.Id} shader={call.Shader.Id} " +
                  $"tex=[{string.Join(",", tex)}] blend={call.State.Blend} indices={call.IndexStart}+{call.IndexCount}");
    }

    public void ReadPixels(int x, int y, int width, int height, Span<byte> rgba) =>
        Calls.Add($"ReadPixels {x},{y} {width}x{height}");

    public void Dispose() => Calls.Add("Dispose");
}

/// <summary>Installs a fake device as the current one; restores the global state on dispose.</summary>
internal sealed class DeviceScope : IDisposable
{
    public DeviceScope(out FakeGpuDevice fake)
    {
        fake = new FakeGpuDevice();
        GraphicsDevice.Set(fake);
    }

    public void Dispose()
    {
        GraphicsDevice.Set(null);
        Diagnostics.Log = Diagnostics.DefaultLog;
        Diagnostics.Enabled = System.Diagnostics.Debugger.IsAttached;
    }
}

/// <summary>Test resource counting how often it is freed.</summary>
internal sealed class TestResource : GraphicsResource
{
    public int FreeCount { get; private set; }

    public void Touch() => ThrowIfDisposed();

    private protected override void Free(IGpuDevice device) => FreeCount++;

    private protected override string Describe() => "TestResource";
}

[CollectionDefinition("GraphicsDevice", DisableParallelization = true)]
public sealed class GraphicsDeviceCollection;

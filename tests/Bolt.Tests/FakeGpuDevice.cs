using System.Globalization;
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
        return Next();
    }

    public void UpdateBuffer(GpuHandle buffer, ReadOnlySpan<byte> data)
    {
        Calls.Add($"UpdateBuffer {buffer.Id} {data.Length}");
        BufferData[buffer.Id] = data.ToArray();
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

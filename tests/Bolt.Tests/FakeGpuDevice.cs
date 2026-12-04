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

    /// <summary>What the device reports as its largest texture side; settable for tests.</summary>
    public int MaxTextureSize { get; set; } = 16384;
    public Dictionary<int, byte[]> BufferData { get; } = new();
    public byte[] LastTexturePixels { get; private set; } = Array.Empty<byte>();
    public Dictionary<(int shader, string name), float[]> Uniforms { get; } = new();

    /// <summary>Element counts the device reports per uniform name (any shader); a name not listed is a uniform the shader lacks.</summary>
    public Dictionary<string, int> UniformArrayLengths { get; } = new();

    /// <summary>What the device reports as its vertex uniform vectors (vec4 slots); settable for tests.</summary>
    public int MaxVertexUniformVectors { get; set; } = 1024;

    /// <summary>What the device reports as its vertex attribute locations; settable for tests.</summary>
    public int MaxVertexAttributes { get; set; } = 16;

    /// <summary>The vertex source of every shader created, in order.</summary>
    public List<string> VertexSources { get; } = new();

    /// <summary>The fragment source of every shader created, in order.</summary>
    public List<string> FragmentSources { get; } = new();

    /// <summary>What the device reports as its largest anisotropy (1 = none); settable for tests.</summary>
    public float MaxAnisotropy { get; set; } = 1;

    private readonly Dictionary<int, BufferKind> _bufferKinds = new();
    private readonly Dictionary<int, (int Width, int Height, byte[] Rgba)> _texels = new();   // in GPU row order
    private readonly HashSet<int> _renderTargetTextures = new();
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

    /// <summary>Every draw call issued, in order.</summary>
    public List<DrawCall> DrawCalls { get; } = new();

    /// <summary>The four vertices (TL, TR, BR, BL as emitted) of every quad uploaded so far, across flushes, in draw order.</summary>
    public List<Vertex2D[]> QuadVertices()
    {
        var result = new List<Vertex2D[]>();
        for (int u = 0; u < Math.Min(_vertexUploads.Count, _indexUploads.Count); u++)
        {
            var v = System.Runtime.InteropServices.MemoryMarshal.Cast<byte, Vertex2D>(_vertexUploads[u]).ToArray();
            var idx = System.Runtime.InteropServices.MemoryMarshal.Cast<byte, uint>(_indexUploads[u]).ToArray();
            for (int i = 0; i + 2 < idx.Length;)
            {
                bool quad = i + 5 < idx.Length
                    && idx[i + 1] == idx[i] + 1 && idx[i + 2] == idx[i] + 2
                    && idx[i + 3] == idx[i] && idx[i + 4] == idx[i] + 2 && idx[i + 5] == idx[i] + 3;
                if (quad)
                {
                    int b = (int)idx[i];
                    result.Add([v[b], v[b + 1], v[b + 2], v[b + 3]]);
                    i += 6;
                }
                else i += 3;   // a plain triangle
            }
        }
        return result;
    }

    /// <summary>Axis-aligned bounds and colour of each quad.</summary>
    public List<(Vector2 min, Vector2 max, Color color)> Quads() =>
        QuadVertices().Select(q => (
            new Vector2(q.Min(p => p.Position.X), q.Min(p => p.Position.Y)),
            new Vector2(q.Max(p => p.Position.X), q.Max(p => p.Position.Y)),
            q[0].Color)).ToList();

    /// <summary>Min and max texture coordinate of each quad.</summary>
    public List<(Vector2 min, Vector2 max)> QuadUvs() =>
        QuadVertices().Select(q => (
            new Vector2(q.Min(p => p.TexCoord.X), q.Min(p => p.TexCoord.Y)),
            new Vector2(q.Max(p => p.TexCoord.X), q.Max(p => p.TexCoord.Y)))).ToList();

    /// <summary>The four corner positions of each quad in emitted order: TL, TR, BR, BL.</summary>
    public List<Vector2[]> QuadCorners() =>
        QuadVertices().Select(q => q.Select(p => new Vector2(p.Position.X, p.Position.Y)).ToArray()).ToList();

    /// <summary>
    /// When set, every texture reports this for <see cref="IsTextureBottomUp"/> instead of "is a render-target texture",
    /// and a texture created while it is set keeps its rows in that GPU order. Lets a test read back under either order.
    /// </summary>
    public bool? ForceBottomUp { get; set; }

    private GpuHandle Next() => new(_nextId++);

    private static string F(float v) => v.ToString(CultureInfo.InvariantCulture);

    public GpuHandle CreateTexture(in TextureDesc desc, ReadOnlySpan<byte> rgba)
    {
        Calls.Add($"CreateTexture {desc.Width}x{desc.Height} {desc.Filter} {desc.Wrap}" +
                  (desc.Format == TextureFormat.Rgba8 ? "" : $" {desc.Format}"));
        LastTexturePixels = rgba.ToArray();
        var handle = Next();
        var stored = new byte[desc.Width * desc.Height * 4];
        if (rgba.Length != 0) rgba.CopyTo(stored);
        if (ForceBottomUp == true) FlipRows(stored, desc.Width * 4);
        _texels[handle.Id] = (desc.Width, desc.Height, stored);
        return handle;
    }

    private static void FlipRows(byte[] data, int rowBytes)
    {
        var tmp = new byte[rowBytes];
        for (int top = 0, bottom = data.Length / rowBytes - 1; top < bottom; top++, bottom--)
        {
            Array.Copy(data, top * rowBytes, tmp, 0, rowBytes);
            Array.Copy(data, bottom * rowBytes, data, top * rowBytes, rowBytes);
            Array.Copy(tmp, 0, data, bottom * rowBytes, rowBytes);
        }
    }

    public void UpdateTexture(GpuHandle texture, int x, int y, int width, int height, ReadOnlySpan<byte> rgba)
    {
        Calls.Add($"UpdateTexture {texture.Id} {x},{y} {width}x{height}");
        LastTexturePixels = rgba.ToArray();
        if (!_texels.TryGetValue(texture.Id, out var t)) return;
        bool bottomUp = IsTextureBottomUp(texture);
        for (int row = 0; row < height; row++)
            rgba.Slice(row * width * 4, width * 4).CopyTo(
                t.Rgba.AsSpan(((bottomUp ? t.Height - 1 - (y + row) : y + row) * t.Width + x) * 4, width * 4));
    }

    public void SetTextureSampling(GpuHandle texture, TextureFilter filter, TextureWrap wrapU, TextureWrap wrapV, float anisotropy) =>
        Calls.Add($"SetTextureSampling {texture.Id} {filter} {wrapU} {wrapV} {F(anisotropy)}");

    public void SetTextureCompare(GpuHandle texture, bool compare) => Calls.Add($"SetTextureCompare {texture.Id} {compare}");

    /// <summary>Flips the stored rows of a top-down texture and marks it bottom-up, as the OpenGL device does.</summary>
    public void MakeTextureBottomUp(GpuHandle texture)
    {
        Calls.Add($"MakeTextureBottomUp {texture.Id}");
        if (IsTextureBottomUp(texture)) return;
        if (_texels.TryGetValue(texture.Id, out var t)) FlipRows(t.Rgba, t.Width * 4);
        _renderTargetTextures.Add(texture.Id);
    }

    public void GenerateMipmaps(GpuHandle texture) => Calls.Add($"GenerateMipmaps {texture.Id}");

    public void DestroyTexture(GpuHandle texture) => Calls.Add($"DestroyTexture {texture.Id}");

    /// <summary>Says which vertex sources fail to compile or link, as a driver would (null: none).</summary>
    public Func<string, bool>? ShaderFails { get; set; }

    public GpuHandle CreateShader(string vertexSource, string fragmentSource)
    {
        Calls.Add("CreateShader");
        if (ShaderFails?.Invoke(vertexSource) == true) throw new ShaderException("The shader program failed to link. Driver log: too many uniforms");
        VertexSources.Add(vertexSource);
        FragmentSources.Add(fragmentSource);
        var handle = Next();
        ShaderSources[handle.Id] = (vertexSource, fragmentSource);
        return handle;
    }

    /// <summary>The sources of every shader created, by its handle's id.</summary>
    public Dictionary<int, (string Vertex, string Fragment)> ShaderSources { get; } = new();

    public void SetUniform(GpuHandle shader, string name, UniformKind kind, ReadOnlySpan<float> values)
    {
        Calls.Add($"SetUniform {shader.Id} {name} {kind} [{string.Join(",", values.ToArray().Select(F))}]");
        Uniforms[(shader.Id, name)] = values.ToArray();
    }

    public int UniformArrayLength(GpuHandle shader, string name) => UniformArrayLengths.GetValueOrDefault(name);

    public void SetUniformArray(GpuHandle shader, string name, UniformKind kind, ReadOnlySpan<float> values)
    {
        Calls.Add($"SetUniformArray {shader.Id} {name} {kind} [{string.Join(",", values.ToArray().Select(F))}]");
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

    public void ReadBuffer(GpuHandle buffer, Span<byte> destination)
    {
        Calls.Add($"ReadBuffer {buffer.Id} {destination.Length}");
        BufferData.GetValueOrDefault(buffer.Id, []).AsSpan(0, destination.Length).CopyTo(destination);
    }

    public void DestroyBuffer(GpuHandle buffer) => Calls.Add($"DestroyBuffer {buffer.Id}");

    public GpuHandle CreateRenderTarget(GpuHandle colorTexture, bool withDepth)
    {
        Calls.Add($"CreateRenderTarget color={colorTexture.Id} depth={withDepth}");
        if (FailRenderTargets) throw new InvalidOperationException("The graphics driver rejected the render target.");
        _renderTargetTextures.Add(colorTexture.Id);
        return Next();
    }

    /// <summary>When set, creating a render target with a colour or depth texture throws, as a driver rejecting it would.</summary>
    public bool FailRenderTargets { get; set; }

    public GpuHandle CreateDepthTextureRenderTarget(GpuHandle colorTexture, GpuHandle depthTexture)
    {
        Calls.Add($"CreateDepthTextureRenderTarget color={colorTexture.Id} depth={depthTexture.Id}");
        if (FailRenderTargets) throw new InvalidOperationException("The graphics driver rejected the render target.");
        if (colorTexture.IsValid) _renderTargetTextures.Add(colorTexture.Id);
        _renderTargetTextures.Add(depthTexture.Id);
        return Next();
    }

    public void BlitDepth(GpuHandle source, GpuHandle destination, int width, int height) =>
        Calls.Add($"BlitDepth {source.Id} -> {destination.Id} {width}x{height}");

    /// <summary>What the device reports as its most samples per pixel; settable for tests.</summary>
    public int MaxSamples { get; set; } = 8;

    public GpuHandle CreateMultisampleRenderTarget(int width, int height, int samples, bool withDepth)
    {
        Calls.Add($"CreateMultisampleRenderTarget {width}x{height} samples={samples} depth={withDepth}");
        return Next();
    }

    public void DestroyRenderTarget(GpuHandle target) => Calls.Add($"DestroyRenderTarget {target.Id}");

    public void BlitColor(GpuHandle source, int sourceHeight, (int X, int Y, int W, int H) from,
        GpuHandle destination, int destinationHeight, (int X, int Y, int W, int H) to) =>
        Calls.Add($"BlitColor {source.Id} h={sourceHeight} {from.X},{from.Y} {from.W}x{from.H} -> " +
                  $"{destination.Id} h={destinationHeight} {to.X},{to.Y} {to.W}x{to.H}");

    public void SetTarget(GpuHandle target, int width, int height) =>
        Calls.Add($"SetTarget {target.Id} {width}x{height}");

    public void SetViewport(int x, int y, int width, int height) =>
        Calls.Add($"SetViewport {x},{y} {width}x{height}");

    /// <summary>True for textures attached to a render target, as on the OpenGL device. Not recorded in <see cref="Calls"/>.</summary>
    public bool IsTextureBottomUp(GpuHandle texture) => ForceBottomUp ?? _renderTargetTextures.Contains(texture.Id);

    public void Clear(Color color, bool clearDepth) =>
        Calls.Add($"Clear {color.R},{color.G},{color.B},{color.A} depth={clearDepth}");

    public void ClearViewport(Color? color, bool clearDepth) =>
        Calls.Add($"ClearViewport color={(color is { } c ? $"{c.R},{c.G},{c.B},{c.A}" : "none")} depth={clearDepth}");

    /// <summary>When set, every <see cref="Draw"/> throws it (after recording nothing): a device failing mid-frame.</summary>
    public Exception? ThrowOnDraw { get; set; }

    /// <summary>How many of the next <see cref="ReadCubeFacePixels"/> calls throw <see cref="InvalidOperationException"/>.</summary>
    public int FailingCubeReads { get; set; }

    public void Draw(in DrawCall call)
    {
        if (ThrowOnDraw is { } e) throw e;
        DrawCalls.Add(call);
        var tex = new List<int>();
        for (int i = 0; i < call.TextureCount; i++) tex.Add(call.Textures[i].Id);
        Calls.Add($"Draw vb={call.VertexBuffer.Id} ib={call.IndexBuffer.Id} shader={call.Shader.Id} " +
                  $"tex=[{string.Join(",", tex)}] blend={call.State.Blend} indices={call.IndexStart}+{call.IndexCount}" +
                  (call.InstanceCount > 0 ? $" instances={call.InstanceCount}" : "") +
                  (call.ShadowTexture.IsValid ? $" shadow={call.ShadowTexture.Id}" : ""));
    }

    public void ReadPixels(int x, int y, int width, int height, Span<byte> rgba) =>
        Calls.Add($"ReadPixels {x},{y} {width}x{height}");

    public void ReadTexturePixels(GpuHandle texture, int x, int y, int width, int height, Span<byte> rgba)
    {
        Calls.Add($"ReadTexturePixels {texture.Id} {x},{y} {width}x{height}");
        var t = _texels[texture.Id];
        bool bottomUp = IsTextureBottomUp(texture);
        for (int row = 0; row < height; row++)
            t.Rgba.AsSpan(((bottomUp ? t.Height - 1 - (y + row) : y + row) * t.Width + x) * 4, width * 4)
                .CopyTo(rgba.Slice(row * width * 4, width * 4));
    }

    /// <summary>What the device reports as its largest cube-map side; settable for tests.</summary>
    public int MaxCubeTextureSize { get; set; } = 16384;

    private readonly Dictionary<int, (int Size, byte[][] Faces)> _cubes = new();   // faces top row first

    public GpuHandle CreateCubeTexture(int size)
    {
        Calls.Add($"CreateCubeTexture {size}");
        var handle = Next();
        _cubes[handle.Id] = (size, Enumerable.Range(0, 6).Select(_ => new byte[size * size * 4]).ToArray());
        return handle;
    }

    public void UpdateCubeFace(GpuHandle cube, CubeFace face, int x, int y, int width, int height, ReadOnlySpan<byte> rgba)
    {
        Calls.Add($"UpdateCubeFace {cube.Id} {face} {x},{y} {width}x{height}");
        var (size, faces) = _cubes[cube.Id];
        for (int row = 0; row < height; row++)
            rgba.Slice(row * width * 4, width * 4).CopyTo(faces[(int)face].AsSpan(((y + row) * size + x) * 4, width * 4));
    }

    public void ReadCubeFacePixels(GpuHandle cube, CubeFace face, int x, int y, int width, int height, Span<byte> rgba)
    {
        if (FailingCubeReads > 0)
        {
            FailingCubeReads--;
            throw new InvalidOperationException("The cube face could not be read.");
        }
        Calls.Add($"ReadCubeFacePixels {cube.Id} {face} {x},{y} {width}x{height}");
        var (size, faces) = _cubes[cube.Id];
        for (int row = 0; row < height; row++)
            faces[(int)face].AsSpan(((y + row) * size + x) * 4, width * 4).CopyTo(rgba.Slice(row * width * 4, width * 4));
    }

    public GpuHandle CreateCubeFaceRenderTarget(GpuHandle cube, CubeFace face, bool withDepth)
    {
        Calls.Add($"CreateCubeFaceRenderTarget cube={cube.Id} {face} depth={withDepth}");
        return Next();
    }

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

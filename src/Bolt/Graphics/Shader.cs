using System.Numerics;
using System.Runtime.InteropServices;
using Bolt.Graphics.Gpu;

namespace Bolt;

/// <summary>A compiled GLSL program. Compile errors throw <see cref="ShaderException"/> with the compiler log.</summary>
public sealed class Shader : GraphicsResource
{
    private readonly GpuHandle _handle;

    private Shader(GpuHandle handle) => _handle = handle;

    internal GpuHandle Handle
    {
        get { ThrowIfDisposed(); return _handle; }
    }

    public static Shader Create(string vertexSource, string fragmentSource)
    {
        ArgumentNullException.ThrowIfNull(vertexSource);
        ArgumentNullException.ThrowIfNull(fragmentSource);
        GraphicsDevice.CheckThread();
        return new Shader(GraphicsDevice.Require().CreateShader(vertexSource, fragmentSource));
    }

    /// <summary>Reads the two source files and compiles them.</summary>
    public static Shader Load(string vertexPath, string fragmentPath) =>
        Create(ReadSource(vertexPath), ReadSource(fragmentPath));

    private static string ReadSource(string path)
    {
        ArgumentNullException.ThrowIfNull(path);
        var fullPath = Path.GetFullPath(path);
        if (!File.Exists(fullPath))
            throw new FileNotFoundException($"Shader file '{fullPath}' was not found. Check the path.", fullPath);
        return File.ReadAllText(fullPath);
    }

    public void Set(string name, int value)
    {
        ReadOnlySpan<float> v = [value];
        // Int uniforms travel as floats in the seam, so the integer is carried exactly only up to 2^24.
        Send(name, UniformKind.Int1, v);
    }

    public void Set(string name, float value) => Send(name, UniformKind.Float1, [value]);

    public void Set(string name, Vector2 value) => Send(name, UniformKind.Float2, [value.X, value.Y]);

    public void Set(string name, Vector3 value) => Send(name, UniformKind.Float3, [value.X, value.Y, value.Z]);

    public void Set(string name, Vector4 value) => Send(name, UniformKind.Float4, [value.X, value.Y, value.Z, value.W]);

    /// <summary>Sends the colour as four floats in 0..1.</summary>
    public void Set(string name, Color value) =>
        Send(name, UniformKind.Float4, [value.R / 255f, value.G / 255f, value.B / 255f, value.A / 255f]);

    /// <summary>Sends the matrix as 16 floats in field order M11..M44.</summary>
    public void Set(string name, Matrix4x4 value) =>
        Send(name, UniformKind.Matrix4, MemoryMarshal.Cast<Matrix4x4, float>(new ReadOnlySpan<Matrix4x4>(in value)));

    private void Send(string name, UniformKind kind, ReadOnlySpan<float> values)
    {
        ThrowIfDisposed();
        GraphicsDevice.CheckThread();
        ArgumentNullException.ThrowIfNull(name);
        GraphicsDevice.Require().SetUniform(_handle, name, kind, values);
    }

    private protected override void Free(IGpuDevice device) => device.DestroyShader(_handle);

    private protected override string Describe() => "Shader";
}

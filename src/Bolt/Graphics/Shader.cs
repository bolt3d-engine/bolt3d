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

    // Arrays. Each sets elements 0..values.Length-1 of the uniform array `name` (or from element k on for "name[k]") and
    // leaves the rest as they were. An empty span, or more values than the array has elements, throws ArgumentException;
    // a name the shader lacks is ignored, as for single values. The driver may report an array shorter than declared
    // when the shader reads only its first elements; the check uses what it reports.

    /// <summary>Sets an <c>int</c> array. Ints travel as floats in the seam, so each is exact only up to 2^24.</summary>
    public void Set(string name, ReadOnlySpan<int> values)
    {
        var floats = System.Buffers.ArrayPool<float>.Shared.Rent(Math.Max(1, values.Length));
        try
        {
            for (int i = 0; i < values.Length; i++) floats[i] = values[i];
            SendArray(name, UniformKind.Int1, values.Length, floats.AsSpan(0, values.Length));
        }
        finally
        {
            System.Buffers.ArrayPool<float>.Shared.Return(floats);
        }
    }

    /// <summary>Sets a <c>float</c> array.</summary>
    public void Set(string name, ReadOnlySpan<float> values) => SendArray(name, UniformKind.Float1, values.Length, values);

    /// <summary>Sets a <c>vec2</c> array.</summary>
    public void Set(string name, ReadOnlySpan<Vector2> values) =>
        SendArray(name, UniformKind.Float2, values.Length, MemoryMarshal.Cast<Vector2, float>(values));

    /// <summary>Sets a <c>vec3</c> array.</summary>
    public void Set(string name, ReadOnlySpan<Vector3> values) =>
        SendArray(name, UniformKind.Float3, values.Length, MemoryMarshal.Cast<Vector3, float>(values));

    /// <summary>Sets a <c>vec4</c> array.</summary>
    public void Set(string name, ReadOnlySpan<Vector4> values) =>
        SendArray(name, UniformKind.Float4, values.Length, MemoryMarshal.Cast<Vector4, float>(values));

    /// <summary>Sets a <c>mat4</c> array, each matrix as 16 floats in field order M11..M44, as the single-matrix setter does.</summary>
    public void Set(string name, ReadOnlySpan<Matrix4x4> values) =>
        SendArray(name, UniformKind.Matrix4, values.Length, MemoryMarshal.Cast<Matrix4x4, float>(values));

    private void SendArray(string name, UniformKind kind, int count, ReadOnlySpan<float> values)
    {
        ThrowIfDisposed();
        GraphicsDevice.CheckThread();
        ArgumentNullException.ThrowIfNull(name);
        if (count == 0)
            throw new ArgumentException($"No values were given for the uniform array '{name}'. Pass at least one.", nameof(values));
        var device = GraphicsDevice.Require();
        int length = device.UniformArrayLength(_handle, name);
        if (length == 0) return;   // the shader has no such uniform (or the compiler removed it)
        if (count > length)
            throw new ArgumentException(
                $"The uniform array '{name}' has {length} elements but {count} values were given. Pass at most {length}, or make the array in the shader longer.",
                nameof(values));
        device.SetUniformArray(_handle, name, kind, values);
    }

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

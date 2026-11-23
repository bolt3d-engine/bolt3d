using Silk.NET.OpenGL;

namespace Bolt.Graphics.Gpu.OpenGl;

internal sealed partial class GlDevice
{
    private const int MaxTextureSlots = 8;

    private sealed class ProgramRecord
    {
        public uint Name;
        public readonly Dictionary<string, int> Locations = new();
        public readonly HashSet<VertexLayout> CheckedLayouts = new(ReferenceEqualityComparer.Instance);   // see CheckAttributes
    }

    private sealed class BufferRecord
    {
        public uint Name;
        public int Size;
        public bool Dynamic;
    }

    private readonly Dictionary<int, ProgramRecord> _programs = new();
    private readonly Dictionary<int, BufferRecord> _buffers = new();

    private ProgramRecord GetProgram(GpuHandle handle) =>
        _programs.TryGetValue(handle.Id, out var p)
            ? p
            : throw new InvalidOperationException($"Shader handle {handle.Id} does not exist on this device.");

    private BufferRecord GetBuffer(GpuHandle handle) =>
        _buffers.TryGetValue(handle.Id, out var b)
            ? b
            : throw new InvalidOperationException($"Buffer handle {handle.Id} does not exist on this device.");

    public GpuHandle CreateShader(string vertexSource, string fragmentSource)
    {
        ArgumentNullException.ThrowIfNull(vertexSource);
        ArgumentNullException.ThrowIfNull(fragmentSource);
        uint vs = Compile(ShaderType.VertexShader, vertexSource, "vertex");
        uint fs;
        try
        {
            fs = Compile(ShaderType.FragmentShader, fragmentSource, "fragment");
        }
        catch
        {
            _gl.DeleteShader(vs);
            throw;
        }

        uint program = _gl.CreateProgram();
        _gl.AttachShader(program, vs);
        _gl.AttachShader(program, fs);
        _gl.LinkProgram(program);
        _gl.DetachShader(program, vs);
        _gl.DetachShader(program, fs);
        _gl.DeleteShader(vs);
        _gl.DeleteShader(fs);
        _gl.GetProgram(program, ProgramPropertyARB.LinkStatus, out int linked);
        if (linked == 0)
        {
            string log = _gl.GetProgramInfoLog(program);
            _gl.DeleteProgram(program);
            throw new ShaderException($"The shader program failed to link. Fix the shader sources. Driver log:\n{log.Trim()}");
        }

        var handle = NextHandle();
        var record = new ProgramRecord { Name = program };
        _programs.Add(handle.Id, record);

        // Samplers uTexture0..7 read texture units 0..7. Uniform values are program state, shared by every context.
        UseProgram(handle.Id, program);
        for (int i = 0; i < MaxTextureSlots; i++)
        {
            int location = Location(record, "uTexture" + i);
            if (location >= 0) _gl.Uniform1(location, i);
        }
        try
        {
            CheckGl("creating a shader");
        }
        catch
        {
            DestroyShader(handle);
            throw;
        }
        return handle;
    }

    private uint Compile(ShaderType type, string source, string stage)
    {
        uint shader = _gl.CreateShader(type);
        _gl.ShaderSource(shader, source);
        _gl.CompileShader(shader);
        _gl.GetShader(shader, ShaderParameterName.CompileStatus, out int ok);
        if (ok != 0) return shader;
        string log = _gl.GetShaderInfoLog(shader);
        _gl.DeleteShader(shader);
        throw new ShaderException($"The {stage} shader failed to compile. Fix the {stage} shader source. Driver log:\n{log.Trim()}");
    }

    private int Location(ProgramRecord record, string name)
    {
        if (!record.Locations.TryGetValue(name, out int location))
        {
            location = _gl.GetUniformLocation(record.Name, name);
            record.Locations.Add(name, location);
        }
        return location;
    }

    public unsafe void SetUniform(GpuHandle shader, string name, UniformKind kind, ReadOnlySpan<float> values)
    {
        var record = GetProgram(shader);
        int location = Location(record, name);
        if (location < 0) return;   // the shader has no such uniform (or the compiler removed it)
        int needed = kind switch
        {
            UniformKind.Int1 or UniformKind.Float1 => 1,
            UniformKind.Float2 => 2,
            UniformKind.Float3 => 3,
            UniformKind.Float4 => 4,
            UniformKind.Matrix4 => 16,
            _ => throw new ArgumentOutOfRangeException(nameof(kind)),
        };
        if (values.Length < needed)
            throw new ArgumentException($"Uniform '{name}' of kind {kind} needs {needed} values but {values.Length} were given.", nameof(values));
        UseProgram(shader.Id, record.Name);
        switch (kind)
        {
            case UniformKind.Int1: _gl.Uniform1(location, (int)values[0]); break;
            case UniformKind.Float1: _gl.Uniform1(location, values[0]); break;
            case UniformKind.Float2: _gl.Uniform2(location, values[0], values[1]); break;
            case UniformKind.Float3: _gl.Uniform3(location, values[0], values[1], values[2]); break;
            case UniformKind.Float4: _gl.Uniform4(location, values[0], values[1], values[2], values[3]); break;
            case UniformKind.Matrix4:
                // System.Numerics field order M11..M44, row-vector convention: uploaded untransposed (see Batcher.SetProjection).
                fixed (float* p = values) _gl.UniformMatrix4(location, 1, false, p);
                break;
        }
    }

    public void DestroyShader(GpuHandle shader)
    {
        if (!_programs.Remove(shader.Id, out var record)) return;
        _gl.DeleteProgram(record.Name);
    }

    private void UseProgram(int id, uint name)
    {
        var s = Cur;
        if (s.ProgramId == id) return;
        _gl.UseProgram(name);
        s.ProgramId = id;
    }

    public unsafe GpuHandle CreateBuffer(BufferKind kind, int sizeInBytes, bool dynamic)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(sizeInBytes, 1);
        var record = new BufferRecord { Name = _gl.GenBuffer(), Size = sizeInBytes, Dynamic = dynamic };
        // Uploads go through COPY_WRITE_BUFFER so they never touch a vertex array's element-buffer binding.
        _gl.BindBuffer(BufferTargetARB.CopyWriteBuffer, record.Name);
        _gl.BufferData(BufferTargetARB.CopyWriteBuffer, (nuint)sizeInBytes, null, Usage(dynamic));
        var handle = NextHandle();
        _buffers.Add(handle.Id, record);
        try
        {
            CheckGl($"creating a {kind.ToString().ToLowerInvariant()} buffer of {sizeInBytes} bytes");
        }
        catch
        {
            DestroyBuffer(handle);
            throw;
        }
        return handle;
    }

    public unsafe void UpdateBuffer(GpuHandle buffer, ReadOnlySpan<byte> data)
    {
        var record = GetBuffer(buffer);
        if (data.Length == 0) return;
        _gl.BindBuffer(BufferTargetARB.CopyWriteBuffer, record.Name);
        fixed (byte* p = data)
        {
            if (data.Length > record.Size)
            {
                record.Size = data.Length;
                _gl.BufferData(BufferTargetARB.CopyWriteBuffer, (nuint)data.Length, p, Usage(record.Dynamic));
            }
            else
            {
                // Orphan dynamic storage first so the driver need not wait for draws still reading the old contents.
                if (record.Dynamic) _gl.BufferData(BufferTargetARB.CopyWriteBuffer, (nuint)record.Size, null, Usage(true));
                _gl.BufferSubData(BufferTargetARB.CopyWriteBuffer, 0, (nuint)data.Length, p);
            }
        }
        CheckGl($"uploading {data.Length} bytes to a buffer");
    }

    public void DestroyBuffer(GpuHandle buffer)
    {
        if (!_buffers.Remove(buffer.Id, out var record)) return;
        // Vertex arrays referencing the buffer are per context: delete them here or when their context is next current.
        foreach (var state in _contexts.Values)
        {
            List<VaoKey>? stale = null;
            foreach (var key in state.Vaos.Keys)
                if (key.VertexBuffer == buffer.Id || key.IndexBuffer == buffer.Id) (stale ??= new()).Add(key);
            if (stale == null) continue;
            foreach (var key in stale)
            {
                state.Vaos.Remove(key, out uint vao);
                if (ReferenceEquals(state, _current))
                {
                    _gl.DeleteVertexArray(vao);
                    if (state.BoundVao == vao) state.BoundVao = uint.MaxValue;
                }
                else state.PendingVaoDeletes.Add(vao);
            }
        }
        _gl.DeleteBuffer(record.Name);
    }

    private static BufferUsageARB Usage(bool dynamic) => dynamic ? BufferUsageARB.DynamicDraw : BufferUsageARB.StaticDraw;
}

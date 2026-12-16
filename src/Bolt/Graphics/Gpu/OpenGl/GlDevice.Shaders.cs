using Silk.NET.OpenGL;

namespace Bolt.Graphics.Gpu.OpenGl;

internal sealed partial class GlDevice
{
    private const int MaxTextureSlots = 8;

    // Cube samplers uCube0..6 read units 8..14 and uShadowAtlas unit 15: a unit is never sampled as two kinds (which
    // OpenGL rejects at draw time), and 16 units is what a fragment shader is guaranteed on OpenGL 3.3 and ES 3.0.
    // A sampler named uCube7 (the mesh shader's eighth layer) starts on unit 14 beside uCube6, never on the default
    // unit 0 or on the shadow atlas's; the mesh shader points it at the cube unit it borrows for a draw.
    private const int CubeUnitBase = CubeTexture.FirstUnit;
    private const int MaxCubeSlots = CubeTexture.MaxPerDraw;
    private const int ShadowUnit = CubeUnitBase + MaxCubeSlots;
    private const int TextureUnits = ShadowUnit + 1;

    private sealed class ProgramRecord
    {
        public uint Name;
        public readonly Dictionary<string, int> Locations = new();
        public readonly HashSet<VertexLayout> CheckedLayouts = new(ReferenceEqualityComparer.Instance);   // see CheckAttributes
        public Dictionary<string, int>? UniformSizes;   // active uniform name (array names without "[0]") -> elements; read on first use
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

        // Samplers uTexture0..7 read texture units 0..7, uCube0..6 units 8..14, uShadowAtlas unit 15. Uniform values are program state, shared by every context.
        UseProgram(handle.Id, program);
        for (int i = 0; i < MaxTextureSlots; i++)
        {
            int location = Location(record, "uTexture" + i);
            if (location >= 0) _gl.Uniform1(location, i);
        }
        for (int i = 0; i < MaxCubeSlots; i++)
        {
            int location = Location(record, "uCube" + i);
            if (location >= 0) _gl.Uniform1(location, CubeUnitBase + i);
        }
        int eighthCube = Location(record, "uCube" + MaxCubeSlots);
        if (eighthCube >= 0) _gl.Uniform1(eighthCube, ShadowUnit - 1);
        int shadowLocation = Location(record, "uShadowAtlas");
        if (shadowLocation >= 0) _gl.Uniform1(shadowLocation, ShadowUnit);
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
        if (IsEs && source.StartsWith(ShaderPrelude.Vertex, StringComparison.Ordinal))   // SPIKE (Android): GLSL ES 3.00
            source = "#version 300 es\nprecision highp float;\nprecision highp int;\nprecision highp sampler2DShadow;\nprecision highp samplerCube;\nprecision highp sampler2D;\n"
                + source[ShaderPrelude.Vertex.Length..];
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

    /// <summary>
    /// Elements of the uniform array from <paramref name="name"/> on: the active size the driver reports for "a" (or "a[0]"),
    /// that size minus k for "a[k]", 1 for a uniform that is not an array, 0 for a name the program lacks. The driver
    /// may report an array shorter than declared when the shader reads only its first elements.
    /// </summary>
    public int UniformArrayLength(GpuHandle shader, string name)
    {
        var record = GetProgram(shader);
        var sizes = record.UniformSizes ??= ActiveUniformSizes(record.Name);
        if (sizes.TryGetValue(name, out int size)) return size;
        int open = name.LastIndexOf('[');
        if (open > 0 && name.EndsWith(']')
            && int.TryParse(name.AsSpan(open + 1, name.Length - open - 2), System.Globalization.NumberStyles.None,
                System.Globalization.CultureInfo.InvariantCulture, out int index)
            && sizes.TryGetValue(name[..open], out size))
            return Math.Max(0, size - index);
        return 0;
    }

    private Dictionary<string, int> ActiveUniformSizes(uint program)
    {
        var sizes = new Dictionary<string, int>();
        _gl.GetProgram(program, ProgramPropertyARB.ActiveUniforms, out int count);
        for (uint i = 0; i < count; i++)
        {
            string name = _gl.GetActiveUniform(program, i, out int size, out _);
            if (name.EndsWith("[0]", StringComparison.Ordinal)) name = name[..^3];
            sizes[name] = size;
        }
        return sizes;
    }

    public unsafe void SetUniformArray(GpuHandle shader, string name, UniformKind kind, ReadOnlySpan<float> values)
    {
        var record = GetProgram(shader);
        int location = Location(record, name);
        if (location < 0) return;   // the shader has no such uniform (or the compiler removed it)
        int per = kind switch
        {
            UniformKind.Int1 or UniformKind.Float1 => 1,
            UniformKind.Float2 => 2,
            UniformKind.Float3 => 3,
            UniformKind.Float4 => 4,
            UniformKind.Matrix4 => 16,
            _ => throw new ArgumentOutOfRangeException(nameof(kind)),
        };
        if (values.Length == 0 || values.Length % per != 0)
            throw new ArgumentException($"Uniform array '{name}' of kind {kind} needs a whole number of {per}-float elements but {values.Length} floats were given.", nameof(values));
        uint count = (uint)(values.Length / per);
        UseProgram(shader.Id, record.Name);
        if (kind == UniformKind.Int1)
        {
            var ints = System.Buffers.ArrayPool<int>.Shared.Rent(values.Length);
            try
            {
                for (int i = 0; i < values.Length; i++) ints[i] = (int)values[i];
                fixed (int* p = ints) _gl.Uniform1(location, count, p);
            }
            finally
            {
                System.Buffers.ArrayPool<int>.Shared.Return(ints);
            }
        }
        else
        {
            fixed (float* p = values)
            {
                switch (kind)
                {
                    case UniformKind.Float1: _gl.Uniform1(location, count, p); break;
                    case UniformKind.Float2: _gl.Uniform2(location, count, p); break;
                    case UniformKind.Float3: _gl.Uniform3(location, count, p); break;
                    case UniformKind.Float4: _gl.Uniform4(location, count, p); break;
                    case UniformKind.Matrix4:
                        // Field order M11..M44 per matrix, uploaded untransposed as SetUniform does.
                        _gl.UniformMatrix4(location, count, false, p);
                        break;
                }
            }
        }
        CheckGl($"setting the uniform array '{name}'");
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

    public unsafe void ReadBuffer(GpuHandle buffer, Span<byte> destination)
    {
        var record = GetBuffer(buffer);
        if (destination.Length == 0) return;
        if (destination.Length > record.Size)
            throw new ArgumentException($"Cannot read {destination.Length} bytes from a buffer of {record.Size} bytes.", nameof(destination));
        // Through COPY_READ_BUFFER, like uploads, so no vertex array binding changes.
        _gl.BindBuffer(BufferTargetARB.CopyReadBuffer, record.Name);
        void* p = _gl.MapBufferRange(BufferTargetARB.CopyReadBuffer, 0, (nuint)destination.Length, MapBufferAccessMask.ReadBit);
        if (p == null)
        {
            CheckGl("mapping a buffer for reading");
            throw new InvalidOperationException("The graphics driver could not map a buffer for reading.");
        }
        new ReadOnlySpan<byte>(p, destination.Length).CopyTo(destination);
        _gl.UnmapBuffer(BufferTargetARB.CopyReadBuffer);
        CheckGl($"reading {destination.Length} bytes from a buffer");
    }

    public void DestroyBuffer(GpuHandle buffer)
    {
        if (!_buffers.Remove(buffer.Id, out var record)) return;
        // Vertex arrays referencing the buffer are per context: delete them here or when their context is next current.
        foreach (var state in _contexts.Values)
        {
            List<VaoKey>? stale = null;
            foreach (var key in state.Vaos.Keys)
                if (key.VertexBuffer == buffer.Id || key.IndexBuffer == buffer.Id || key.ExtraVertexBuffer == buffer.Id
                    || key.InstanceBuffer == buffer.Id)
                    (stale ??= new()).Add(key);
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

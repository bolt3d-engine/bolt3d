using Silk.NET.OpenGL;

namespace Bolt.Graphics.Gpu.OpenGl;

/// <summary>
/// OpenGL 3.3 core implementation of the GPU seam. Textures, buffers, programs and renderbuffers are shared between
/// contexts; vertex arrays and framebuffers are not, so those are built per context on first use. All fixed-function
/// state is cached per context and redundant calls are skipped.
/// </summary>
/// <remarks>
/// Orientation: every target (window and render target) is drawn with the same projection, so render-target textures
/// end up stored bottom-up, as OpenGL stores them. Top-left coordinates are converted with the current target's height
/// for scissor and <see cref="ReadPixels"/>; <see cref="UpdateTexture"/> on a render target's texture writes its rows
/// flipped; and <see cref="Frame"/> samples render-target textures with V flipped so they draw upright.
/// </remarks>
internal sealed partial class GlDevice : IGpuDevice
{
    private readonly GL _gl;
    private readonly Dictionary<object, ContextState> _contexts = new(ReferenceEqualityComparer.Instance);
    private ContextState? _current;
    private int _nextId = 1;

    public GlDevice(GL gl)
    {
        ArgumentNullException.ThrowIfNull(gl);
        _gl = gl;
    }

    private int _maxTextureSize;

    /// <summary>GL_MAX_TEXTURE_SIZE of the context, asked once.</summary>
    public int MaxTextureSize => _maxTextureSize != 0 ? _maxTextureSize : _maxTextureSize = Math.Max(1, _gl.GetInteger(GetPName.MaxTextureSize));

    private int _maxVertexUniformVectors;

    /// <summary>GL_MAX_VERTEX_UNIFORM_COMPONENTS / 4 of the context (OpenGL 3.3 core has no vector count of its own), asked once.</summary>
    public int MaxVertexUniformVectors => _maxVertexUniformVectors != 0 ? _maxVertexUniformVectors
        : _maxVertexUniformVectors = Math.Max(1, _gl.GetInteger(GetPName.MaxVertexUniformComponents) / 4);

    private int _maxVertexAttributes;

    /// <summary>GL_MAX_VERTEX_ATTRIBS of the context, asked once.</summary>
    public int MaxVertexAttributes => _maxVertexAttributes != 0 ? _maxVertexAttributes
        : _maxVertexAttributes = Math.Max(1, _gl.GetInteger(GetPName.MaxVertexAttribs));

    private bool? _isMesa;

    /// <summary>Whether the driver is Mesa (GL_VERSION names it: iris, llvmpipe, radeonsi...), asked once. For tests
    /// that must allow for Mesa's own behaviour.</summary>
    internal bool IsMesa => _isMesa ??= (_gl.GetStringS(StringName.Version) ?? "").Contains("Mesa", StringComparison.Ordinal);

    private ContextState Cur =>
        _current ?? throw new InvalidOperationException("No OpenGL context is current. Create a Window first.");

    private GpuHandle NextHandle() => new(_nextId++);

    /// <summary>
    /// With <see cref="Diagnostics.Enabled"/>, throws if OpenGL has recorded an error, naming the operation that just ran.
    /// Does nothing (and calls nothing) when diagnostics are off.
    /// </summary>
    private void CheckGl(string operation)
    {
        if (!Diagnostics.Enabled) return;
        var error = (GLEnum)_gl.GetError();
        if (error == GLEnum.NoError) return;
        var errors = new List<GLEnum> { error };
        for (int i = 0; i < 8 && (error = (GLEnum)_gl.GetError()) != GLEnum.NoError; i++) errors.Add(error);
        throw new InvalidOperationException(
            $"OpenGL reported {string.Join(", ", errors)} after {operation}. OutOfMemory means the GPU has no room: use " +
            "smaller or fewer textures and buffers. InvalidValue on a texture usually means it is larger than the GPU " +
            "supports. Anything else is a bug in Bolt or the driver: please report it.");
    }

    /// <summary>Called while a context is still current, just before another one is made current or this one is destroyed.
    /// Sends its pending commands to the driver: what one context did to a shared texture or buffer is promised to the
    /// other contexts only once the commands were flushed (Apple's driver holds to that: a buffer filled in one context
    /// and drawn from in another straight away is still empty there).</summary>
    internal void ContextLeaving() => _gl.Flush();

    /// <summary>Called whenever a context is made current. The first call for a context sets up its default state.</summary>
    internal void ContextChanged(object contextKey)
    {
        ArgumentNullException.ThrowIfNull(contextKey);
        if (!_contexts.TryGetValue(contextKey, out var state))
        {
            state = new ContextState();
            _contexts.Add(contextKey, state);
            _current = state;
            _gl.PixelStore(PixelStoreParameter.UnpackAlignment, 1);
            _gl.PixelStore(PixelStoreParameter.PackAlignment, 1);
            _gl.Disable(EnableCap.FramebufferSrgb);
            _gl.FrontFace(FrontFaceDirection.CW);
            EnableSeamlessCubeMaps();
        }
        _current = state;
        DeletePending(state);
    }

    /// <summary>Called while the context is still current, just before it is destroyed: frees its vertex arrays and framebuffers.</summary>
    internal void ContextClosed(object contextKey)
    {
        if (!_contexts.Remove(contextKey, out var state)) return;
        foreach (var vao in state.Vaos.Values) _gl.DeleteVertexArray(vao);
        foreach (var fbo in state.Fbos.Values) _gl.DeleteFramebuffer(fbo);
        state.Vaos.Clear();
        state.Fbos.Clear();
        state.PendingVaoDeletes.Clear();
        state.PendingFboDeletes.Clear();
        if (ReferenceEquals(_current, state)) _current = null;
    }

    /// <summary>Deletes per-context objects whose shared resources were destroyed while another context was current.</summary>
    private void DeletePending(ContextState state)
    {
        if (state.PendingVaoDeletes.Count > 0)
        {
            foreach (var vao in state.PendingVaoDeletes) _gl.DeleteVertexArray(vao);
            state.PendingVaoDeletes.Clear();
            state.BoundVao = uint.MaxValue;
        }
        if (state.PendingFboDeletes.Count > 0)
        {
            foreach (var fbo in state.PendingFboDeletes) _gl.DeleteFramebuffer(fbo);
            state.PendingFboDeletes.Clear();
            state.TargetId = -1;
        }
    }

    /// <summary>The device lives until process exit together with its hidden context, so there is nothing to release.</summary>
    public void Dispose()
    {
    }

    // InstanceBuffer 0 and InstanceLayout null for a plain (not instanced) draw's vertex array.
    private readonly record struct VaoKey(int VertexBuffer, int IndexBuffer, VertexLayout Layout, int ExtraVertexBuffer, VertexLayout? ExtraLayout,
        int InstanceBuffer, VertexLayout? InstanceLayout);

    /// <summary>Per-context cache of objects that are not shared and of the fixed-function state.</summary>
    private sealed class ContextState
    {
        public readonly Dictionary<VaoKey, uint> Vaos = new();
        public readonly Dictionary<int, uint> Fbos = new();
        public readonly List<uint> PendingVaoDeletes = new();
        public readonly List<uint> PendingFboDeletes = new();

        public int ProgramId = -1;
        public int ActiveUnit = -1;
        public readonly int[] TextureIds = Enumerable.Repeat(-1, TextureUnits).ToArray();   // per unit: 2D on 0..7, cube on 8..14, the shadow atlas on 15
        public uint BoundVao = uint.MaxValue;

        public int TargetId = -1;               // 0 = window, -1 = unknown
        public int TargetWidth, TargetHeight;

        public BlendMode? Blend;
        public DepthMode? Depth;
        public CullMode? Cull;
        public bool? DepthMask;
        public bool? ColorMask;
        public PolygonOffset? Offset;
        public bool? ScissorOn;
        public (int X, int Y, int W, int H) ScissorBox = (-1, -1, -1, -1);
        public (int X, int Y, int W, int H) ViewportBox = (-1, -1, -1, -1);   // OpenGL (bottom-left) coordinates
    }
}

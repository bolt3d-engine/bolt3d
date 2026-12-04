using System.Numerics;
using Bolt.Graphics.Gpu;

namespace Bolt;

/// <summary>
/// The drawing surface for one frame. Shapes and textures are batched; <see cref="Draw"/> issues raw geometry.
/// All coordinates are physical pixels, origin top-left, Y down. A frame with a zero width or height discards every draw.
/// The window hands out the same instance every frame; using it after Dispose, before the next BeginFrame, throws.
/// </summary>
public sealed class Frame : IDisposable
{
    private readonly IGpuDevice _device;
    private readonly Batcher _batcher;
    private readonly Action _onEnd;
    private readonly List<(int X, int Y)> _pixels = new();
    private readonly HashSet<(int X, int Y)> _outline = new();
    private int _windowWidth, _windowHeight;
    private BlendMode _blend = BlendMode.Alpha;
    private Rect? _scissor;
    private Rect? _viewport;
    private RenderTarget? _target;
    private bool _disposed;
    private long _drawCallsAtBegin, _quadsAtBegin;
    private int _rawDraws;

    internal Frame(IGpuDevice device, Batcher batcher, Action onEnd)
    {
        ArgumentNullException.ThrowIfNull(device);
        ArgumentNullException.ThrowIfNull(batcher);
        ArgumentNullException.ThrowIfNull(onEnd);
        _device = device;
        _batcher = batcher;
        _onEnd = onEnd;
    }

    /// <summary>
    /// The frames begun and not yet ended on this thread: every frame that can hold batched drawing (one not yet begun has
    /// no size, so it draws nothing). A frame is used only on the graphics thread, so one list per thread is exact.
    /// Joined when <see cref="Begin"/> succeeds, left on <see cref="Dispose"/>; a window disposes its open frame.
    /// </summary>
    [ThreadStatic] private static List<Frame>? s_open;

    private static List<Frame> Open => s_open ??= new List<Frame>();

    /// <summary>
    /// Sends the batched drawing of every frame still open on this thread: needed before a texture's way up changes
    /// (<see cref="RenderTarget.CreateOver"/>), since a batched quad's texture coordinates were set for the old way up.
    /// </summary>
    internal static void FlushAllOpen()
    {
        if (s_open == null) return;
        foreach (var frame in s_open.ToArray()) frame.FlushPending();
    }

    public int Width { get; private set; }

    public int Height { get; private set; }

    /// <summary>How shapes and textures are blended. Defaults to <see cref="BlendMode.Alpha"/> at the start of each frame.</summary>
    public BlendMode Blend
    {
        get => _blend;
        set
        {
            ThrowIfEnded();
            _blend = value;
        }
    }

    /// <summary>
    /// Clips shapes, textures and text to this rectangle (pixels, top-left origin). Null means no clipping. Raw
    /// <see cref="Draw"/> calls ignore it; their own <see cref="RenderState.Scissor"/> follows the same rule.
    /// The rectangle is in pixels of the whole current target and does not depend on <see cref="Viewport"/>: the viewport
    /// does not move or scale it, and the scissor does not move or shrink the viewport. Drawing is first mapped into the
    /// viewport and then clipped to the scissor, so a pixel appears only when it is inside both. To clip inside a
    /// viewport, give the scissor in target pixels, for example the viewport rectangle itself.
    /// Reset to null by BeginFrame; <see cref="SetTarget"/> keeps it.
    /// </summary>
    public Rect? Scissor
    {
        get => _scissor;
        set
        {
            ThrowIfEnded();
            _scissor = value;
        }
    }

    /// <summary>
    /// The rectangle of the current target (pixels, top-left origin) that drawing is mapped into; null means the whole
    /// target. Applies to shapes, textures, text and raw <see cref="Draw"/> calls. The 2D coordinates stay those of the
    /// whole target: the full target is scaled into this rectangle. Reset to null by BeginFrame and <see cref="SetTarget"/>.
    /// <see cref="Scissor"/> is not affected by it (see there). Pending drawing is flushed first.
    /// </summary>
    public Rect? Viewport
    {
        get => _viewport;
        set
        {
            ThrowIfEnded();
            if (!IsEmpty) _batcher.Flush();
            _viewport = value;
            if (IsEmpty) return;
            ApplyViewport();
        }
    }

    /// <summary>Gives the device the frame's <see cref="Viewport"/> (the whole target when it is null).</summary>
    private void ApplyViewport()
    {
        if (_viewport is not { } r)
        {
            _device.SetViewport(0, 0, Width, Height);
            return;
        }
        int left = (int)MathF.Round(r.X), top = (int)MathF.Round(r.Y);
        int right = (int)MathF.Round(r.X + r.Width), bottom = (int)MathF.Round(r.Y + r.Height);
        _device.SetViewport(left, top, Math.Max(0, right - left), Math.Max(0, bottom - top));
    }

    private bool IsEmpty => Width <= 0 || Height <= 0;

    /// <summary>
    /// GPU draw calls this frame has sent since it began: one per batch of 2D drawing (consecutive shapes, textures and
    /// text that share a texture, blend mode and scissor form one batch; a full batch buffer also starts a new one), plus
    /// one per <see cref="Draw"/> call. Drawing still pending in the current batch is not counted until it is sent
    /// (<see cref="Flush"/>, a target or state change, or the end of the frame). For measuring how well drawing batches.
    /// </summary>
    public int DrawCalls => (int)(_batcher.DrawCallsSent - _drawCallsAtBegin) + _rawDraws;

    /// <summary>
    /// Quads this frame has queued since it began: each rectangle fill, texture draw and glyph is one; triangles, ovals and
    /// lines drawn as triangles are not counted. Counted when queued, so pending drawing is included.
    /// </summary>
    public int QuadsDrawn => (int)(_batcher.QuadsAdded - _quadsAtBegin);

    internal void Begin(int width, int height, Color? clear)
    {
        BeginCore(width, height, clear);
        if (!Open.Contains(this)) Open.Add(this);
    }

    private static long s_begun;

    /// <summary>Which frame this is: a number no other frame has had, given when it begins (0 before), so the layers
    /// above can tell one displayed frame from the next although the window hands out the same instance.</summary>
    internal long Number { get; private set; }

    private void BeginCore(int width, int height, Color? clear)
    {
        GraphicsDevice.CheckThread();
        Number = Interlocked.Increment(ref s_begun);
        _disposed = false;
        _blend = BlendMode.Alpha;
        _scissor = null;
        _viewport = null;
        _drawCallsAtBegin = _batcher.DrawCallsSent;
        _quadsAtBegin = _batcher.QuadsAdded;
        _rawDraws = 0;
        BindTarget(null);
        _windowWidth = Width = Math.Max(0, width);
        _windowHeight = Height = Math.Max(0, height);
        if (IsEmpty) return;
        _batcher.SetProjection(Width, Height);
        _device.SetTarget(default, Width, Height);
        if (clear is { } c) _device.Clear(c, true);
    }

    /// <summary>Fills the whole current target with the colour and clears depth.</summary>
    public void Clear(Color color)
    {
        ThrowIfEnded();
        if (IsEmpty) return;
        _batcher.Flush();
        _device.Clear(color, true);
    }

    /// <summary>
    /// Fills the current <see cref="Viewport"/> (the whole target when it is null) with the colour; pixels outside it and
    /// the depth buffer are untouched. <see cref="Scissor"/> does not apply. Pending drawing is flushed first.
    /// </summary>
    public void ClearColor(Color color)
    {
        ThrowIfEnded();
        if (IsEmpty) return;
        _batcher.Flush();
        _device.ClearViewport(color, false);
    }

    /// <summary>
    /// Resets depth to the farthest value inside the current <see cref="Viewport"/> (the whole target when it is null),
    /// so anything drawn there next passes the depth test; colour and depth outside it are untouched. Does nothing to a
    /// target without depth. <see cref="Scissor"/> does not apply. Pending drawing is flushed first.
    /// </summary>
    public void ClearDepth()
    {
        ThrowIfEnded();
        if (IsEmpty) return;
        _batcher.Flush();
        _device.ClearViewport(null, true);
    }

    /// <summary>The render target drawing goes into, or null for the window (see <see cref="SetTarget"/>).</summary>
    public RenderTarget? Target => _target;

    /// <summary>Draws into the render target instead of the window; null goes back to the window. Pending drawing is flushed first.</summary>
    public void SetTarget(RenderTarget? target)
    {
        ThrowIfEnded();
        _batcher.Flush();
        _viewport = null;   // the device resets its viewport to the whole new target
        GpuHandle handle = default;
        if (target == null)
        {
            Width = _windowWidth;
            Height = _windowHeight;
        }
        else
        {
            handle = target.Handle;   // throws for a disposed target, before anything changes
            Width = target.Width;
            Height = target.Height;
        }
        BindTarget(target);
        if (IsEmpty) return;
        _device.SetTarget(handle, Width, Height);
        _batcher.SetProjection(Width, Height);
    }

    public void DrawRectangle(Rect rect, Color color)
    {
        ThrowIfEnded();
        if (IsEmpty) return;
        FillRect(rect.X, rect.Y, rect.X + rect.Width, rect.Y + rect.Height, color);
    }

    public void DrawRectangleLines(Rect rect, Color color)
    {
        ThrowIfEnded();
        if (IsEmpty || rect.Width <= 0 || rect.Height <= 0) return;
        float l = rect.X, t = rect.Y, r = rect.X + rect.Width, b = rect.Y + rect.Height;
        if (rect.Width <= 2 || rect.Height <= 2)
        {
            FillRect(l, t, r, b, color);   // too small to have an inside
            return;
        }
        FillRect(l, t, r, t + 1, color);
        FillRect(l, b - 1, r, b, color);
        FillRect(l, t + 1, l + 1, b - 1, color);
        FillRect(r - 1, t + 1, r, b - 1, color);
    }

    public void DrawLine(Vector2 from, Vector2 to, Color color)
    {
        ThrowIfEnded();
        if (IsEmpty) return;
        Line(from, to, color);
    }

    public void DrawTriangle(Vector2 a, Vector2 b, Vector2 c, Color color)
    {
        ThrowIfEnded();
        if (IsEmpty) return;
        _batcher.AddTriangle(V(a, default, color), V(b, default, color), V(c, default, color),
            _batcher.WhiteTexture, Blend, Scissor);
    }

    public void DrawTriangleLines(Vector2 a, Vector2 b, Vector2 c, Color color)
    {
        ThrowIfEnded();
        if (IsEmpty) return;
        (int X, int Y) pa = Px(a), pb = Px(b), pc = Px(c);
        _outline.Clear();
        OutlineSegment(pa, pb, color);
        OutlineSegment(pb, pc, color);
        OutlineSegment(pc, pa, color);
    }

    public void DrawOval(Rect bounds, Color color)
    {
        ThrowIfEnded();
        if (IsEmpty || bounds.Width <= 0 || bounds.Height <= 0) return;
        int n = OvalSegments(bounds);
        var center = new Vector2(bounds.X + bounds.Width / 2, bounds.Y + bounds.Height / 2);
        var radius = new Vector2(bounds.Width / 2, bounds.Height / 2);
        var hub = V(center, default, color);
        var prev = V(OvalPoint(center, radius, 0, n), default, color);
        for (int i = 1; i <= n; i++)
        {
            var next = V(OvalPoint(center, radius, i, n), default, color);
            _batcher.AddTriangle(hub, prev, next, _batcher.WhiteTexture, Blend, Scissor);
            prev = next;
        }
    }

    public void DrawOvalLines(Rect bounds, Color color)
    {
        ThrowIfEnded();
        if (IsEmpty || bounds.Width <= 0 || bounds.Height <= 0) return;
        int n = OvalSegments(bounds);
        // Pixel centres lie half a pixel inside the bounds, so the outline is traced on that smaller ellipse.
        var center = new Vector2(bounds.X + bounds.Width / 2, bounds.Y + bounds.Height / 2);
        var radius = new Vector2(MathF.Max(0, bounds.Width / 2 - 0.5f), MathF.Max(0, bounds.Height / 2 - 0.5f));
        _outline.Clear();
        var prev = OutlinePixel(OvalPoint(center, radius, 0, n));
        for (int i = 1; i <= n; i++)
        {
            var next = OutlinePixel(OvalPoint(center, radius, i, n));
            OutlineSegment(prev, next, color);
            prev = next;
        }
    }

    public void DrawCircle(Vector2 center, float radius, Color color) =>
        DrawOval(new Rect(center.X - radius, center.Y - radius, 2 * radius, 2 * radius), color);

    public void DrawCircleLines(Vector2 center, float radius, Color color) =>
        DrawOvalLines(new Rect(center.X - radius, center.Y - radius, 2 * radius, 2 * radius), color);

    public void DrawTexture(Texture texture, Vector2 position) => DrawTexture(texture, position, Color.White);

    public void DrawTexture(Texture texture, Vector2 position, Color tint)
    {
        ArgumentNullException.ThrowIfNull(texture);
        ThrowIfEnded();
        if (IsEmpty) return;
        TextureQuad(texture, new Rect(0, 0, texture.Width, texture.Height),
            new Rect(position.X, position.Y, texture.Width, texture.Height), 0, default, tint);
    }

    /// <summary>
    /// Draws part of a texture into a destination rectangle. <paramref name="origin"/> is in destination pixels from the
    /// destination's top-left; the quad turns clockwise around it and <c>destination.X, Y</c> is where it lands.
    /// A negative source width or height flips the image.
    /// </summary>
    public void DrawTexture(Texture texture, Rect source, Rect destination, float rotationDegrees = 0,
        Vector2 origin = default, Color? tint = null)
    {
        ArgumentNullException.ThrowIfNull(texture);
        ThrowIfEnded();
        if (IsEmpty) return;
        TextureQuad(texture, source, destination, rotationDegrees, origin, tint ?? Color.White);
    }

    /// <summary>Draws text with its top-left at <paramref name="position"/>. Glyphs land on whole pixels; '\n' starts a new line.</summary>
    public void DrawText(Font font, string text, Vector2 position, Color color)
    {
        ArgumentNullException.ThrowIfNull(font);
        ThrowIfEnded();
        if (IsEmpty || string.IsNullOrEmpty(text)) return;
        var atlas = font.Atlas;
        float x = position.X, y = position.Y;
        foreach (char c in text)
        {
            if (c == '\n') { x = position.X; y += font.LineHeight; continue; }
            if (c == '\r' || !font.TryGetGlyphOrFallback(c, out var g)) continue;
            if (g.Source.Width > 0 && g.Source.Height > 0)
            {
                float gx = MathF.Floor(x + g.Offset.X + 0.5f), gy = MathF.Floor(y + g.Offset.Y + 0.5f);
                TextureQuad(atlas, g.Source, new Rect(gx, gy, g.Source.Width, g.Source.Height), 0, default, color);
            }
            x += g.Advance;
        }
    }

    /// <summary>
    /// Draws one character with the pen at <paramref name="x"/> and the top of the line's cell at <paramref name="y"/>
    /// (whole pixels), for laying text out yourself with <see cref="Font.GetMetrics"/>. A character the font lacks is
    /// drawn as the font's own missing glyph (the text calls such as <see cref="DrawText(Font, string, Vector2, Color)"/> draw '?' instead). Glyphs of one font share one atlas texture, so they batch together.
    /// </summary>
    public void DrawGlyph(Font font, char c, int x, int y, Color color)
    {
        ArgumentNullException.ThrowIfNull(font);
        ThrowIfEnded();
        if (IsEmpty) return;
        var g = font.GlyphOrMissing(c);
        if (g.Source.Width <= 0 || g.Source.Height <= 0) return;
        float gx = x + MathF.Floor(g.Offset.X + 0.5f), gy = y + MathF.Floor(g.Offset.Y + 0.5f);
        TextureQuad(font.Atlas, g.Source, new Rect(gx, gy, g.Source.Width, g.Source.Height), 0, default, color);
    }

    /// <summary>Draws text with <see cref="Font.Default"/>.</summary>
    public void DrawText(string text, Vector2 position, Color color)
    {
        ThrowIfEnded();
        if (IsEmpty || string.IsNullOrEmpty(text)) return;
        DrawText(Font.Default, text, position, color);
    }

    /// <summary>
    /// Flushes pending 2D drawing, then draws the geometry with the shader. The scissor in <paramref name="state"/> is used
    /// as is. <paramref name="textures"/> (at most 8) are read by <c>uniform sampler2D uTexture0..7</c>, in order;
    /// <paramref name="cubeTextures"/> (at most <see cref="CubeTexture.MaxPerDraw"/>) by <c>uniform samplerCube uCube0..6</c>
    /// (look them up with <see cref="CubeTexture.GlslLookup"/>). The two kinds use separate texture units, so a shader may
    /// declare both. Samplers of other names all read unit 0 (uTexture0's): do not give a shader other cube samplers.
    /// Textures and cubes with mipmaps whose pixels changed have them remade first. A cube whose face is the current
    /// target cannot be sampled (a feedback loop): <see cref="InvalidOperationException"/>, before anything is sent.
    /// </summary>
    public void Draw(Geometry geometry, Shader shader, in RenderState state, ReadOnlySpan<Texture> textures = default,
        int indexStart = 0, int indexCount = -1, ReadOnlySpan<CubeTexture> cubeTextures = default) =>
        DrawGeometry(geometry, shader, state, null, textures, indexStart, indexCount, cubeTextures, null);

    /// <summary>
    /// Draws <c>instances.Count</c> copies of the geometry in one draw call: as
    /// <see cref="Draw(Geometry, Shader, in RenderState, ReadOnlySpan{Texture}, int, int, ReadOnlySpan{CubeTexture})"/>,
    /// and copy i also reads element i of <paramref name="instances"/> at the locations of its
    /// <see cref="InstanceBuffer.Layout"/> (the vertex shader declares them with <c>layout(location = ...)</c>; telling the
    /// copies apart is up to it, for example by an offset or a matrix among those attributes). Zero instances draw nothing.
    /// </summary>
    /// <exception cref="ArgumentException">The instance layout's locations overlap the geometry's (either stream) or go
    /// beyond the device's vertex attributes.</exception>
    /// <exception cref="ObjectDisposedException">The instance buffer was disposed.</exception>
    public void Draw(Geometry geometry, Shader shader, in RenderState state, InstanceBuffer instances,
        ReadOnlySpan<Texture> textures = default, int indexStart = 0, int indexCount = -1, ReadOnlySpan<CubeTexture> cubeTextures = default)
    {
        ArgumentNullException.ThrowIfNull(instances);
        DrawGeometry(geometry, shader, state, instances, textures, indexStart, indexCount, cubeTextures, null);
    }

    /// <summary><paramref name="shadowAtlas"/>, when given, is bound for <c>uShadowAtlas</c> (a texture unit of its own).</summary>
    private void DrawGeometry(Geometry geometry, Shader shader, in RenderState state, InstanceBuffer? instances,
        ReadOnlySpan<Texture> textures, int indexStart, int indexCount, ReadOnlySpan<CubeTexture> cubeTextures, Texture? shadowAtlas)
    {
        ArgumentNullException.ThrowIfNull(geometry);
        ArgumentNullException.ThrowIfNull(shader);
        ThrowIfEnded();
        if (instances != null) CheckInstances(geometry, instances);
        CheckTextures(textures);
        if (cubeTextures.Length > CubeTexture.MaxPerDraw)
            throw new ArgumentException(
                $"A draw call can use at most {CubeTexture.MaxPerDraw} cube textures but {cubeTextures.Length} were given.", nameof(cubeTextures));
        for (int i = 0; i < cubeTextures.Length; i++)
        {
            if (cubeTextures[i] == null)
                throw new ArgumentNullException(nameof(cubeTextures), $"Cube texture {i} is null. Pass only cube textures that exist.");
            ObjectDisposedException.ThrowIf(cubeTextures[i].IsDisposed, cubeTextures[i]);
            if (_target?.Cube is { } drawnInto && ReferenceEquals(drawnInto, cubeTextures[i]))
                throw new InvalidOperationException(
                    $"Cube texture {i} of this draw is the cube whose {_target.Face} face is the current render target: a " +
                    "draw cannot sample the cube it draws into. Draw into another target, or sample another cube.");
        }
        if (IsEmpty) return;
        int total = geometry.IndexCount;
        if (indexStart < 0 || indexStart > total)
            throw new ArgumentOutOfRangeException(nameof(indexStart), $"indexStart {indexStart} is outside the geometry's {total} indices.");
        if (indexCount < 0) indexCount = total - indexStart;
        else if (indexCount > total - indexStart)
            throw new ArgumentOutOfRangeException(nameof(indexCount), $"indexStart {indexStart} plus indexCount {indexCount} is more than the geometry's {total} indices.");
        if (instances is { Count: 0 }) return;

        var call = new DrawCall
        {
            VertexBuffer = geometry.VertexBuffer, IndexBuffer = geometry.IndexBuffer, Shader = shader.Handle,
            Layout = geometry.Layout, ExtraVertexBuffer = geometry.ExtraVertexBuffer, ExtraLayout = geometry.ExtraLayout,
            State = state, IndexStart = indexStart, IndexCount = indexCount,
            TextureCount = textures.Length, CubeTextureCount = cubeTextures.Length,
        };
        if (instances != null)
        {
            call.InstanceBuffer = instances.Buffer;
            call.InstanceLayout = instances.Layout;
            call.InstanceCount = instances.Count;
        }
        for (int i = 0; i < textures.Length; i++) call.Textures[i] = textures[i].Handle;
        for (int i = 0; i < cubeTextures.Length; i++) call.CubeTextures[i] = cubeTextures[i].Handle;
        if (shadowAtlas != null) call.ShadowTexture = shadowAtlas.Handle;   // throws for a disposed texture
        _batcher.Flush();
        foreach (var texture in textures) texture.PrepareForSampling();
        foreach (var cube in cubeTextures) cube.PrepareForSampling();
        _device.Draw(call);
        _rawDraws++;
    }

    /// <summary>At most 8 textures, none of them null.</summary>
    private static void CheckTextures(ReadOnlySpan<Texture> textures)
    {
        if (textures.Length > 8)
            throw new ArgumentException($"A draw call can use at most 8 textures but {textures.Length} were given.", nameof(textures));
        for (int i = 0; i < textures.Length; i++)
        {
            if (textures[i] == null)
                throw new ArgumentNullException(nameof(textures), $"Texture {i} is null. Pass only textures that exist.");
        }
    }

    /// <summary>
    /// Runs a fragment shader over the picture: one draw call covering <paramref name="area"/>, in which each pixel is
    /// written once by <paramref name="shader"/>. This is how a camera effect reads the picture so far as
    /// <c>uTexture0</c> and writes the next one. Give the shader <see cref="ShaderPrelude.FullScreenVertex"/> as its vertex
    /// shader: <c>texture(uTexture0, vUv)</c> is the pixel of <c>uTexture0</c> at the place of the picture being
    /// written, whether <c>uTexture0</c> is a top-down texture (uploaded or loaded) or a bottom-up one (a render
    /// target's), and whether this frame draws into the window or a render target. The row order of
    /// <c>textures[0]</c> is sent as the shader's <c>uTexture0BottomUp</c> before the draw. The textures should not
    /// include the current target's own texture: what a pass reads from the target it writes is undefined.
    /// <para>
    /// Textures 1..7 are bound as they are, without any adjustment. One with the same row order as texture 0
    /// (<see cref="Texture.IsBottomUp"/> equal) is sampled at <c>vUv</c> too, for example a render target's
    /// <see cref="RenderTarget.DepthTexture"/> beside its colour texture; one whose row order differs is sampled at
    /// <c>vec2(vUv.x, 1.0 - vUv.y)</c>. <c>vPicture</c> is the place in the picture whatever the row order: a top-down
    /// texture is sampled at <c>vPicture</c>, a bottom-up one at <c>vec2(vPicture.x, 1.0 - vPicture.y)</c>.
    /// </para>
    /// <para>
    /// The picture is the whole current target: <c>vUv</c> and <c>vPicture</c> run from 0 to 1 across the whole target,
    /// not across <paramref name="area"/> or <see cref="Viewport"/>. <paramref name="area"/> (target pixels, top-left
    /// origin, edges rounded to whole pixels as for <see cref="Viewport"/>; null means the current <see cref="Viewport"/>,
    /// or the whole target when that is null) only limits which pixels are written; an empty one writes nothing.
    /// Samplers <c>uTexture0..7</c> read <paramref name="textures"/> as in
    /// <see cref="Draw(Geometry, Shader, in RenderState, ReadOnlySpan{Texture}, int, int, ReadOnlySpan{CubeTexture})"/>;
    /// <paramref name="blend"/> combines the result with the target; depth is neither tested nor written; no face is
    /// culled; <see cref="Scissor"/> and <see cref="Blend"/> do not apply. Pending drawing is flushed first, and
    /// <see cref="Viewport"/>, <see cref="Scissor"/> and <see cref="Blend"/> are as they were afterwards. Counts as one
    /// of <see cref="DrawCalls"/>.
    /// </para>
    /// </summary>
    /// <exception cref="ArgumentNullException">The shader or one of the textures is null.</exception>
    /// <exception cref="ArgumentException">More than 8 textures.</exception>
    /// <exception cref="ObjectDisposedException">The shader or one of the textures was disposed.</exception>
    public void DrawFullScreen(Shader shader, ReadOnlySpan<Texture> textures, BlendMode blend = BlendMode.None, Rect? area = null)
    {
        ArgumentNullException.ThrowIfNull(shader);
        ThrowIfEnded();
        CheckTextures(textures);
        var shaderHandle = shader.Handle;   // throws for a disposed shader
        var call = new DrawCall { Shader = shaderHandle, Layout = Batcher.FullScreenLayout, TextureCount = textures.Length, IndexCount = 3 };
        for (int i = 0; i < textures.Length; i++) call.Textures[i] = textures[i].Handle;   // throws for a disposed texture
        if (IsEmpty) return;
        var r = area ?? _viewport ?? new Rect(0, 0, Width, Height);
        int left = (int)MathF.Round(r.X), top = (int)MathF.Round(r.Y);
        int right = (int)MathF.Round(r.X + r.Width), bottom = (int)MathF.Round(r.Y + r.Height);
        if (right <= left || bottom <= top) return;

        (call.VertexBuffer, call.IndexBuffer) = _batcher.FullScreenTriangle();
        call.State = new RenderState(blend, DepthMode.None, CullMode.None, r);
        bool bottomUp = textures.Length > 0 && _device.IsTextureBottomUp(call.Textures[0]);
        _device.SetUniform(shaderHandle, "uTexture0BottomUp", UniformKind.Float1, [bottomUp ? 1f : 0f]);
        _batcher.Flush();
        foreach (var texture in textures) texture.PrepareForSampling();
        // The triangle covers the viewport, so the viewport is the whole target for the pass and the scissor is the area.
        _device.SetViewport(0, 0, Width, Height);
        try
        {
            _device.Draw(call);
            _rawDraws++;
        }
        finally
        {
            ApplyViewport();
        }
    }

    /// <summary>The instance layout must feed locations of its own, within the device's vertex attributes.</summary>
    private void CheckInstances(Geometry geometry, InstanceBuffer instances)
    {
        ObjectDisposedException.ThrowIf(instances.IsDisposed, instances);
        var layout = instances.Layout;
        string range = $"{layout.FirstLocation}..{layout.EndLocation - 1}";
        int end = Math.Max(geometry.Layout.EndLocation, geometry.ExtraLayout?.EndLocation ?? 0);
        if (layout.Overlaps(geometry.Layout))
            throw new ArgumentException(
                $"The instance layout feeds attribute locations {range}, which overlap the geometry's " +
                $"{geometry.Layout.FirstLocation}..{geometry.Layout.EndLocation - 1}. Give the instance layout a first location of {end} or more.",
                nameof(instances));
        if (geometry.ExtraLayout is { } extra && layout.Overlaps(extra))
            throw new ArgumentException(
                $"The instance layout feeds attribute locations {range}, which overlap the geometry's extra vertex stream's " +
                $"{extra.FirstLocation}..{extra.EndLocation - 1}. Give the instance layout a first location of {end} or more.",
                nameof(instances));
        int attributes = _device.MaxVertexAttributes;
        if (layout.EndLocation > attributes)
            throw new ArgumentException(
                $"The instance layout feeds attribute locations {range}, but this graphics device has {attributes} vertex " +
                $"attributes (locations 0..{attributes - 1}). Use fewer elements or a lower first location.", nameof(instances));
    }

    /// <summary>
    /// Draws a mesh lit and textured with Blitz3D's formulas, through the camera, into the camera's
    /// <see cref="Camera.Viewport"/> (the whole target when it is null). Pending 2D drawing is flushed first; the frame's
    /// own <see cref="Viewport"/> is put back afterwards. One draw call. Nothing is drawn for a mesh without triangles, a
    /// camera with <see cref="CameraProjection.None"/>, <see cref="Camera.Near"/> at or below 0 or
    /// <see cref="Camera.Far"/> equal to it, or a viewport with no area. Front faces are clockwise (counter-clockwise
    /// for a <see cref="Camera.Mirrored"/> camera); back faces are culled unless the material is
    /// <see cref="MaterialEffects.TwoSided"/>. Lights beyond
    /// <c>min(scene.MaxLights, 32)</c> are ignored. The target needs depth for <paramref name="depth"/> to have effect.
    /// The material's texture layers in use are bound to texture units in order (a cube layer, <see cref="TextureLayer.Cube"/>,
    /// to a cube unit; there are <see cref="CubeTexture.MaxPerDraw"/> cube units, so of eight cube layers the eighth
    /// is left out and <see cref="SceneSettings.Warning"/> says so); fog comes from the camera. With
    /// <see cref="SceneSettings.Wireframe"/> only the edges of the drawn (front-facing, or all with TwoSided) triangles
    /// are drawn, about one pixel wide inside each triangle, in the colours the filled triangle would have.
    /// <paramref name="blend"/>, when given, is drawn with instead of <see cref="Material.EffectiveBlend"/>: for a caller
    /// that decided the blend itself (and sorted by it), so what it queued and what is drawn cannot differ.
    /// A skinned mesh (<see cref="Mesh.CreateSkinned"/>) takes <paramref name="bones"/>: at least
    /// <see cref="Mesh.BoneCount"/> and at most <see cref="Mesh.MaxBones"/> matrices, bone i's bind-pose-to-current
    /// transform in the model's own space, row-vector convention as everywhere (a vertex is <c>p * bones[i]</c> before
    /// <paramref name="world"/>); each must be affine (fourth column 0, 0, 0, 1). A morphed mesh
    /// (<see cref="Mesh.CreateMorphed"/>) takes <paramref name="morph"/>: 0 draws the first frame, 1 the second, values
    /// between blend position and normal linearly (used as given, not clamped). Should the skinned, morphed or cube
    /// variant of the mesh shader fail to compile or link on this GPU, no <see cref="ShaderException"/> comes out of
    /// the draw: a skinned or morphed mesh is drawn unanimated, a material with a cube layer is not drawn, and
    /// <see cref="Diagnostics"/> is told once.
    /// With <paramref name="colorWrite"/> false the draw writes depth only (as <paramref name="depth"/> says) and leaves
    /// colour alone; pixels a masked layer 0 or the wireframe rejects are still left out, so the depth has their holes.
    /// <paramref name="offset"/> pushes the depth written away from (or towards) the viewer, as
    /// <see cref="RenderState.Offset"/>: together they draw a shadow map.
    /// </summary>
    /// <exception cref="ObjectDisposedException">
    /// The mesh was disposed, or the texture or cube of a layer in use (present, blend other than None) was; the message
    /// names the layer index. Checked before anything is sent to the GPU.
    /// </exception>
    /// <exception cref="InvalidOperationException">A cube layer in use samples the cube whose face is the current target
    /// (the message names the layer). Checked before anything is sent to the GPU.</exception>
    /// <exception cref="ArgumentException">
    /// More than <see cref="Mesh.MaxBones"/> bones, or more than this device has room for (the message names its limit);
    /// fewer bones than the mesh uses; bones for a mesh that is not skinned, or a morph factor other than 0 for one that
    /// is not morphed; a layer in use with neither a texture nor a cube (names the layer). Checked before anything is
    /// sent to the GPU.
    /// </exception>
    public void DrawMesh(Mesh mesh, Material material, in Matrix4x4 world, Camera camera, SceneSettings scene,
        DepthMode depth = DepthMode.TestAndWrite, MaterialBlend? blend = null, ReadOnlySpan<Matrix4x4> bones = default,
        float morph = 0, bool colorWrite = true, PolygonOffset offset = default) =>
        DrawMeshCopies(mesh, material, world, null, camera, scene, depth, blend, bones, morph, colorWrite, offset);

    /// <summary><see cref="DrawMesh"/>, or with <paramref name="worlds"/> <see cref="DrawMeshInstanced"/> (then
    /// <paramref name="world"/> is the identity and there are no bones and no morph).</summary>
    private void DrawMeshCopies(Mesh mesh, Material material, in Matrix4x4 world, InstanceBuffer? worlds, Camera camera,
        SceneSettings scene, DepthMode depth, MaterialBlend? blend, ReadOnlySpan<Matrix4x4> bones, float morph,
        bool colorWrite, PolygonOffset offset)
    {
        ArgumentNullException.ThrowIfNull(mesh);
        ArgumentNullException.ThrowIfNull(material);
        ArgumentNullException.ThrowIfNull(camera);
        ArgumentNullException.ThrowIfNull(scene);
        ObjectDisposedException.ThrowIf(mesh.IsDisposed, mesh);
        if (worlds != null) CheckInstancedMesh(mesh, worlds);
        CheckAnimation(mesh, bones, morph);
        for (int i = 0; i < material.Layers.Length; i++)
        {
            if (material.Layers[i] is not { Blend: not LayerBlend.None } layer) continue;
            if (layer is { Texture: null, Cube: null })
                throw new ArgumentException(
                    $"Material layer {i} has neither a texture nor a cube. Give it a Texture or a Cube, or remove the layer.", nameof(material));
            if (layer is { Texture: { IsDisposed: true } gone })
                throw new ObjectDisposedException(gone.GetType().Name,
                    $"The texture of material layer {i} was disposed. Remove the layer or give it a texture that exists.");
            if (layer is { Cube: { IsDisposed: true } goneCube })
                throw new ObjectDisposedException(goneCube.GetType().Name,
                    $"The cube texture of material layer {i} was disposed. Remove the layer or give it a cube that exists.");
            if (layer.Cube is { } cube && _target?.Cube is { } drawnInto && ReferenceEquals(drawnInto, cube))
                throw new InvalidOperationException(
                    $"The cube texture of material layer {i} is the cube whose {_target.Face} face is the current render " +
                    "target: a draw cannot sample the cube it draws into. Draw into another target, or sample another cube.");
        }
        ThrowIfEnded();
        if (IsEmpty || mesh.TriangleCount == 0 || camera.Projection == CameraProjection.None) return;
        if (!(camera.Near > 0) || camera.Far == camera.Near) return;   // no usable depth range
        var area = camera.Viewport ?? new Rect(0, 0, Width, Height);
        // The same rounding as the Viewport setter, so the projection's aspect is that of the pixels drawn into.
        int width = (int)MathF.Round(area.X + area.Width) - (int)MathF.Round(area.X);
        int height = (int)MathF.Round(area.Y + area.Height) - (int)MathF.Round(area.Y);
        if (width <= 0 || height <= 0) return;
        if (worlds is { Count: 0 }) return;   // no copies: nothing to draw, and no program to make for it

        var projection = camera.GetProjection(width, height);
        var blendMode = (blend ?? material.EffectiveBlend) switch
        {
            MaterialBlend.Alpha => BlendMode.Alpha,
            MaterialBlend.Multiply => BlendMode.Multiply,
            MaterialBlend.Add => BlendMode.Additive,
            _ => BlendMode.None,
        };
        // An unblended draw for a camera with OpaqueAlpha (a mirror's reflection pass) writes alpha 1: the reflection is
        // composited by its alpha, and an opaque item covers whatever its vertex or material alpha. (Otherwise an
        // unblended draw writes its alpha.)
        var classic = ClassicShader.ForCurrentDevice();
        var shader = classic.Prepare(material, world, camera, projection, scene, mesh.Animation,
            bones, morph, out var textures, out var cubes, out var shadowAtlas,
            opaque: blendMode == BlendMode.None && camera.OpaqueAlpha, instanced: worlds != null,
            targetWidth: Width, targetHeight: Height);
        if (shader == null) return;   // the program this draw needs does not compile on this device (reported once)
        var effects = material.Effects;
        var state = new RenderState(
            blendMode,
            depth,
            (effects & MaterialEffects.TwoSided) != 0 ? CullMode.None : camera.Mirrored ? CullMode.Front : CullMode.Back,
            ColorWrite: colorWrite, Offset: offset);
        // Wireframe draws the mesh's wireframe copy, whose triangles are already rotated for flat shading.
        var geometry = scene.Wireframe ? mesh.WireframeGeometry : mesh.Geometry;
        int start = !scene.Wireframe && (effects & MaterialEffects.FlatShaded) != 0 ? mesh.FlatIndexStart : 0;

        var previous = _viewport;
        if (previous != camera.Viewport) Viewport = camera.Viewport;
        try
        {
            DrawGeometry(geometry, shader, state, worlds, textures, start, mesh.TriangleCount * 3, cubes, shadowAtlas);
        }
        finally
        {
            classic.ForgetTextures();   // the shader's hold on them was only for this draw
            if (previous != camera.Viewport) Viewport = previous;
        }
    }

    /// <summary>
    /// Draws <c>worlds.Count</c> copies of a mesh in one draw call, exactly as <see cref="DrawMesh"/> draws one (the
    /// same material, camera, lights, fog, blend, depth, culling and viewport handling, and the same checks before
    /// anything is sent): copy i with element i of <paramref name="worlds"/> as its world matrix. The buffer has the
    /// layout <see cref="Mesh.InstanceLayout"/> (a <see cref="Matrix4x4"/> for each copy, at attribute locations 8 to
    /// 11). Normals follow each copy's own matrix, so copies scaled unevenly or mirrored are lit as they would be
    /// drawn one by one; a mirrored copy shows its faces the other way round, as it does with <see cref="DrawMesh"/>.
    /// All copies are drawn or none: nothing is left out for being outside the view. The copies are drawn in the
    /// buffer's order, which matters only with blending or without depth. Zero copies draw nothing. The first
    /// instanced draw of a kind compiles its variant of the mesh shader; should that fail on this GPU, nothing is
    /// drawn and <see cref="SceneSettings.Warning"/> says so once.
    /// <paramref name="colorWrite"/> and <paramref name="offset"/> are as for <see cref="DrawMesh"/>: with them a
    /// shadow map can be drawn from the same buffer of matrices.
    /// </summary>
    /// <exception cref="ArgumentException">The mesh is skinned or morphed (each copy would need its own pose: draw
    /// those with <see cref="DrawMesh"/>); the buffer's layout is not <see cref="Mesh.InstanceLayout"/>; or what
    /// <see cref="DrawMesh"/> refuses in a material.</exception>
    /// <exception cref="ObjectDisposedException">The mesh, the buffer, or the texture or cube of a layer in use was
    /// disposed.</exception>
    /// <exception cref="InvalidOperationException">As <see cref="DrawMesh"/>.</exception>
    public void DrawMeshInstanced(Mesh mesh, Material material, InstanceBuffer worlds, Camera camera, SceneSettings scene,
        DepthMode depth = DepthMode.TestAndWrite, MaterialBlend? blend = null, bool colorWrite = true, PolygonOffset offset = default)
    {
        ArgumentNullException.ThrowIfNull(worlds);
        DrawMeshCopies(mesh, material, Matrix4x4.Identity, worlds, camera, scene, depth, blend, default, 0, colorWrite, offset);
    }

    /// <summary>An instanced mesh draw takes an unanimated mesh and a live buffer of world matrices
    /// (<see cref="Mesh.InstanceLayout"/>, or a layout equal to it).</summary>
    private static void CheckInstancedMesh(Mesh mesh, InstanceBuffer worlds)
    {
        ObjectDisposedException.ThrowIf(worlds.IsDisposed, worlds);
        if (mesh.IsSkinned || mesh.IsMorphed)
            throw new ArgumentException(
                $"A {(mesh.IsSkinned ? "skinned" : "morphed")} mesh cannot be drawn instanced: each copy would need its own " +
                $"{(mesh.IsSkinned ? "bones" : "morph factor")}. Draw each copy with Frame.DrawMesh.", nameof(mesh));
        var layout = worlds.Layout;
        bool matrices = layout.FirstLocation == Mesh.InstanceLocation && layout.Elements.Count == 4;
        for (int i = 0; matrices && i < 4; i++) matrices = layout.Elements[i].Format == VertexFormat.Float4;
        if (!matrices)
            throw new ArgumentException(
                "The instance buffer of an instanced mesh draw holds one world matrix for each copy: create it with " +
                "InstanceBuffer.Create(Mesh.InstanceLayout) and fill it with Update<Matrix4x4>.", nameof(worlds));
    }

    private void CheckAnimation(Mesh mesh, ReadOnlySpan<Matrix4x4> bones, float morph)
    {
        if (!bones.IsEmpty && !mesh.IsSkinned)
            throw new ArgumentException(
                $"{bones.Length} bone matrices were given for a mesh that is not skinned. Pass none, or create the mesh with Mesh.CreateSkinned.",
                nameof(bones));
        if (morph != 0 && !mesh.IsMorphed)
            throw new ArgumentException(
                $"A morph factor of {morph} was given for a mesh that is not morphed. Pass 0, or create the mesh with Mesh.CreateMorphed.",
                nameof(morph));
        if (!mesh.IsSkinned) return;
        if (bones.Length > Mesh.MaxBones)
            throw new ArgumentException(
                $"{bones.Length} bone matrices were given, but a draw can have at most {Mesh.MaxBones} bones.", nameof(bones));
        // What the device's uniforms have room for, also once the skinned shader has failed to link (when
        // Mesh.MaxBonesOnThisDevice answers 0): draws already set up with bones are then drawn unskinned, not refused.
        int capacity = ClassicShader.BoneCapacity(Shader.MaxVertexUniformVectors);
        if (bones.Length > capacity)
            throw new ArgumentException(
                $"{bones.Length} bone matrices were given, but this graphics device has room for only {capacity} bones a draw " +
                $"({Shader.MaxVertexUniformVectors} vertex uniform vectors; {Mesh.MaxBones} bones need " +
                $"{ClassicShader.ReservedVertexVectors + 3 * Mesh.MaxBones}). Split the mesh into parts with fewer bones.", nameof(bones));
        if (bones.Length < mesh.BoneCount)
            throw new ArgumentException(
                $"The mesh uses {mesh.BoneCount} bones but {bones.Length} bone matrices were given. Pass one matrix per bone, at least {mesh.BoneCount}.",
                nameof(bones));
    }

    /// <summary>Reads one pixel of the current target (top-left origin). Flushes first.</summary>
    internal Color ReadPixel(int x, int y)
    {
        ThrowIfEnded();
        ThrowIfReadingMultisampled();
        if (IsEmpty) return Color.Transparent;
        _batcher.Flush();
        Span<byte> rgba = stackalloc byte[4];
        _device.ReadPixels(x, y, 1, 1, rgba);
        return new Color(rgba[0], rgba[1], rgba[2], rgba[3]);
    }

    /// <summary>
    /// Reads a rectangle of the current target (the window when none is set) into <paramref name="destination"/>, pixels,
    /// top-left origin, row by row, top row first. Pending drawing is flushed first, so the frame can go on drawing
    /// afterwards. The destination needs at least <c>width * height</c> elements (<see cref="ArgumentException"/> otherwise);
    /// a zero width or height reads nothing. This waits for the GPU, so avoid calling it every frame. A non-empty read
    /// of a zero-size window (for example a minimised one) throws <see cref="ArgumentOutOfRangeException"/>, as nothing fits inside it.
    /// A multisampled current target throws <see cref="InvalidOperationException"/>: copy it with <see cref="Blit"/> first.
    /// </summary>
    public void ReadPixels(int x, int y, int width, int height, Span<Color> destination)
    {
        ThrowIfEnded();
        ThrowIfReadingMultisampled();
        Texture.CheckReadRegion(x, y, width, height, destination.Length, Width, Height, "target");
        if (width == 0 || height == 0) return;
        _batcher.Flush();
        _device.ReadPixels(x, y, width, height, System.Runtime.InteropServices.MemoryMarshal.AsBytes(destination));
    }

    /// <summary>
    /// Copies colour (all four channels, no blending) from a rectangle of <paramref name="source"/> to a rectangle of
    /// <paramref name="destination"/>; null is the window, whatever the current target is. Rectangles are pixels of their
    /// own target, top-left origin, edges rounded to whole pixels as for <see cref="Viewport"/>; the picture keeps its way up.
    /// A multisampled source is resolved (its samples averaged per pixel); a plain source copied into a multisampled
    /// destination fills every sample of each pixel. Between two plain targets the rectangles may differ in size and the
    /// picture is stretched, nearest pixel. Depth is not copied (<see cref="BlitDepth"/> does that). <see cref="Scissor"/> and <see cref="Viewport"/> do not
    /// apply. Pending drawing is flushed first; the current target, viewport, scissor and other state stay as they were.
    /// </summary>
    /// <exception cref="ArgumentException">
    /// Source and destination are the same target (the window counts as one: copy through a second target instead); a
    /// rectangle has a negative size; either side is multisampled and the rectangles differ in size; both are
    /// multisampled with different <see cref="RenderTarget.Samples"/>; or either side draws depth only
    /// (<see cref="RenderTarget.CreateDepthOnly"/>).
    /// </exception>
    /// <exception cref="ArgumentOutOfRangeException">A rectangle does not lie inside its target.</exception>
    /// <exception cref="ObjectDisposedException">Either target was disposed.</exception>
    /// <remarks>
    /// An empty rectangle (zero width or height) copies nothing.
    /// Portability: OpenGL ES 3.0 is stricter than desktop OpenGL. There a multisampled target cannot be the destination
    /// of a blit, and a resolve (multisampled source) needs the source and destination rectangles at the same position
    /// as well as the same size. The portable pattern is to seed a multisampled target by drawing the other target's
    /// texture into it as a quad (<see cref="DrawTexture(Texture, Rect, Rect, float, Vector2, Color?)"/> with a plain
    /// <see cref="RenderTarget"/>), and to resolve into a plain target at the same rectangle. On desktop OpenGL, when either
    /// side is multisampled both must have the same pixel format; the window and engine render targets are both RGBA8.
    /// </remarks>
    public void Blit(RenderTarget? source, Rect sourceRect, RenderTarget? destination, Rect destinationRect)
    {
        ThrowIfEnded();
        if (ReferenceEquals(source, destination))
            throw new ArgumentException(
                $"Blit cannot copy {(source == null ? "the window" : "a render target")} onto itself. Copy through a second render target.",
                nameof(destination));
        GpuHandle from = source?.Handle ?? default, to = destination?.Handle ?? default;   // throw for disposed targets
        if (source is { IsDepthOnly: true } || destination is { IsDepthOnly: true })
            throw new ArgumentException(
                $"Blit copies colour, but the {(source is { IsDepthOnly: true } ? "source" : "destination")} render target draws depth " +
                "only. Copy its depth with Frame.BlitDepth.", source is { IsDepthOnly: true } ? nameof(source) : nameof(destination));
        var s = BlitBox(sourceRect, source?.Width ?? _windowWidth, source?.Height ?? _windowHeight, "source", nameof(sourceRect));
        var d = BlitBox(destinationRect, destination?.Width ?? _windowWidth, destination?.Height ?? _windowHeight,
            "destination", nameof(destinationRect));
        int fromSamples = source?.Samples ?? 1, toSamples = destination?.Samples ?? 1;
        if ((fromSamples > 1 || toSamples > 1) && (s.W != d.W || s.H != d.H))
            throw new ArgumentException(
                $"A multisampled render target can only be copied to or from a rectangle of the same size, but the source is " +
                $"{s.W}x{s.H} and the destination {d.W}x{d.H}. Copy through a plain render target to stretch.", nameof(destinationRect));
        if (fromSamples > 1 && toSamples > 1 && fromSamples != toSamples)
            throw new ArgumentException(
                $"Two multisampled render targets must have the same samples to be copied, but the source has {fromSamples} " +
                $"and the destination {toSamples}.", nameof(destination));
        if (s.W == 0 || s.H == 0 || d.W == 0 || d.H == 0) return;

        _batcher.Flush();
        if (source?.DrawingFrame is { } sf && sf != this) sf.FlushPending();
        if (destination?.DrawingFrame is { } df && df != this) df.FlushPending();
        _device.BlitColor(from, source?.Height ?? _windowHeight, s, to, destination?.Height ?? _windowHeight, d);
        destination?.MarkPixelsChanged();
    }

    /// <summary>
    /// Copies the whole depth of <paramref name="source"/> into <paramref name="destination"/>; null is the window, whatever
    /// the current target is. Both must have depth (a buffer or a <see cref="RenderTarget.DepthTexture"/>; the window has a
    /// depth buffer) and be the same size; depth values are copied as they are, nearest pixel. A multisampled source is
    /// resolved (each pixel gets a depth the driver picks from its samples). Colour is not copied (that is <see cref="Blit"/>). Pending drawing is
    /// flushed first; the current target, viewport, scissor and other state stay as they were. Use it to draw into a
    /// target with the depth of a scene drawn elsewhere, or to make a multisampled target's depth samplable.
    /// </summary>
    /// <exception cref="ArgumentException">
    /// Source and destination are the same target (or both the window); either has no depth; their sizes differ; or both
    /// are multisampled with different <see cref="RenderTarget.Samples"/>.
    /// </exception>
    /// <exception cref="ObjectDisposedException">Either target was disposed.</exception>
    /// <remarks>
    /// Portability: on OpenGL ES 3.0 a multisampled target cannot be the destination of a copy; copy from it, not into it.
    /// </remarks>
    public void BlitDepth(RenderTarget? source, RenderTarget? destination)
    {
        ThrowIfEnded();
        if (ReferenceEquals(source, destination))
            throw new ArgumentException(
                $"BlitDepth cannot copy {(source == null ? "the window" : "a render target")} onto itself. Copy through a second render target.",
                nameof(destination));
        GpuHandle from = source?.Handle ?? default, to = destination?.Handle ?? default;   // throw for disposed targets
        if (source is { HasDepth: false } || destination is { HasDepth: false })
            throw new ArgumentException(
                $"BlitDepth copies depth, but the {(source is { HasDepth: false } ? "source" : "destination")} render target has none. " +
                "Create it with depth: a buffer or a depth texture.", source is { HasDepth: false } ? nameof(source) : nameof(destination));
        int width = source?.Width ?? _windowWidth, height = source?.Height ?? _windowHeight;
        int toWidth = destination?.Width ?? _windowWidth, toHeight = destination?.Height ?? _windowHeight;
        if (width != toWidth || height != toHeight)
            throw new ArgumentException(
                $"BlitDepth copies between targets of the same size, but the source is {width}x{height} and the destination {toWidth}x{toHeight}.",
                nameof(destination));
        int fromSamples = source?.Samples ?? 1, toSamples = destination?.Samples ?? 1;
        if (fromSamples > 1 && toSamples > 1 && fromSamples != toSamples)
            throw new ArgumentException(
                $"Two multisampled render targets must have the same samples to be copied, but the source has {fromSamples} " +
                $"and the destination {toSamples}.", nameof(destination));
        _batcher.Flush();
        if (source?.DrawingFrame is { } sf && sf != this) sf.FlushPending();
        if (destination?.DrawingFrame is { } df && df != this) df.FlushPending();
        _device.BlitDepth(from, to, width, height);
    }

    /// <summary>A blit rectangle in whole pixels, rounded as the viewport is; checked to lie inside a target of that size.</summary>
    private static (int X, int Y, int W, int H) BlitBox(Rect r, int targetWidth, int targetHeight, string side, string paramName)
    {
        int left = (int)MathF.Round(r.X), top = (int)MathF.Round(r.Y);
        int right = (int)MathF.Round(r.X + r.Width), bottom = (int)MathF.Round(r.Y + r.Height);
        if (right < left || bottom < top)
            throw new ArgumentException($"The {side} rectangle {r} has a negative size.", paramName);
        if (left < 0 || top < 0 || right > targetWidth || bottom > targetHeight)
            throw new ArgumentOutOfRangeException(paramName,
                $"The {side} rectangle {left},{top} {right - left}x{bottom - top} does not lie inside the {side}, which is {targetWidth}x{targetHeight}.");
        return (left, top, right - left, bottom - top);
    }

    /// <summary>
    /// Sends the drawing batched so far to the GPU now. Drawing is otherwise sent when the batch fills, the target or
    /// state changes, or the frame ends, so call this before disposing a texture or render target this frame has drawn
    /// with or into while the frame goes on (and set another target first if it is the current one).
    /// </summary>
    public void Flush()
    {
        ThrowIfEnded();
        _batcher.Flush();
    }

    /// <summary>Flushes batched drawing before another object reads the target this frame draws into.</summary>
    internal void FlushPending()
    {
        if (!_disposed) _batcher.Flush();
    }

    /// <summary>
    /// Records which render target this frame draws into, so a read of it can flush this frame first. Its texture is
    /// marked changed both when drawing into it starts and when it stops, so mipmaps are remade before it is next sampled.
    /// </summary>
    private void BindTarget(RenderTarget? target)
    {
        if (_target != null)
        {
            _target.DrawingFrame = null;
            _target.MarkPixelsChanged();
        }
        _target = target;
        if (target != null)
        {
            target.DrawingFrame = this;
            target.MarkPixelsChanged();
        }
    }

    /// <summary>A multisampled or depth-only current target cannot be read directly.</summary>
    private void ThrowIfReadingMultisampled()
    {
        if (_target is { IsDepthOnly: true })
            throw new InvalidOperationException(
                "The current render target draws depth only, so it has no colour to read. Sample its DepthTexture in a draw instead.");
        if (_target is { Samples: > 1 } t)
            throw new InvalidOperationException(
                $"The current render target is multisampled ({t.Samples} samples) and cannot be read directly. Copy it into " +
                "a plain render target with Frame.Blit and read that one.");
    }

    /// <summary>Flushes pending drawing and ends the frame.</summary>
    public void Dispose()
    {
        if (_disposed) return;
        GraphicsDevice.CheckThread();   // before the flag, so a wrong-thread Dispose leaves the frame open, not stuck
        _disposed = true;
        Open.Remove(this);
        try
        {
            _batcher.Flush();
            BindTarget(null);
        }
        finally
        {
            _onEnd();   // even when the final flush throws, so the window does not stay "frame open"
        }
    }

    /// <summary>Checks the thread, then throws if the frame was disposed and not begun again.</summary>
    private void ThrowIfEnded()
    {
        GraphicsDevice.CheckThread();
        if (_disposed)
            throw new InvalidOperationException("This frame has ended. Draw inside window.BeginFrame() ... Dispose.");
    }

    private static Vertex2D V(Vector2 p, Vector2 uv, Color c) =>
        new() { Position = new Vector3(p.X, p.Y, 0), TexCoord = uv, Color = c };

    private void FillRect(float l, float t, float r, float b, Color color) =>
        _batcher.AddQuad(V(new(l, t), default, color), V(new(r, t), default, color),
            V(new(r, b), default, color), V(new(l, b), default, color), _batcher.WhiteTexture, Blend, Scissor);

    /// <summary>Both end pixels are covered; see the pixel rules in the task brief.</summary>
    private void Line(Vector2 from, Vector2 to, Color color)
    {
        if (from.Y == to.Y)
        {
            float l = MathF.Min(from.X, to.X), r = MathF.Max(from.X, to.X) + 1;
            FillRect(l, from.Y, r, from.Y + 1, color);
        }
        else if (from.X == to.X)
        {
            float t = MathF.Min(from.Y, to.Y), b = MathF.Max(from.Y, to.Y) + 1;
            FillRect(from.X, t, from.X + 1, b, color);
        }
        else
        {
            _pixels.Clear();
            Rasterize(Px(from), Px(to), _pixels);
            FillRuns(_pixels, color);
        }
    }

    /// <summary>
    /// One segment of a closed outline. Pixels already drawn by an earlier segment of the same outline (shared corners,
    /// the closing pixel) are skipped, so a translucent outline has no darker dots. Clear <see cref="_outline"/> first.
    /// </summary>
    private void OutlineSegment((int X, int Y) from, (int X, int Y) to, Color color)
    {
        _pixels.Clear();
        Rasterize(from, to, _pixels);
        int kept = 0;
        for (int i = 0; i < _pixels.Count; i++)
            if (_outline.Add(_pixels[i])) _pixels[kept++] = _pixels[i];
        _pixels.RemoveRange(kept, _pixels.Count - kept);
        FillRuns(_pixels, color);
    }

    /// <summary>The pixel a coordinate rounds to.</summary>
    private static (int X, int Y) Px(Vector2 p) => ((int)MathF.Floor(p.X + 0.5f), (int)MathF.Floor(p.Y + 0.5f));

    /// <summary>
    /// Bresenham: one pixel per column (or per row for steep lines), both end pixels included. The line is always walked
    /// from the end with the smaller major coordinate, so it covers the same pixels whichever way it is drawn.
    /// </summary>
    private static void Rasterize((int X, int Y) from, (int X, int Y) to, List<(int X, int Y)> pixels)
    {
        int dx = Math.Abs(to.X - from.X), dy = Math.Abs(to.Y - from.Y);
        bool xMajor = dx >= dy;
        if (xMajor ? from.X > to.X : from.Y > to.Y) (from, to) = (to, from);
        if (xMajor)
        {
            int step = to.Y >= from.Y ? 1 : -1, err = 2 * dy - dx, y = from.Y;
            for (int x = from.X; ; x++)
            {
                pixels.Add((x, y));
                if (x == to.X) break;
                if (err > 0) { y += step; err -= 2 * dx; }
                err += 2 * dy;
            }
        }
        else
        {
            int step = to.X >= from.X ? 1 : -1, err = 2 * dx - dy, x = from.X;
            for (int y = from.Y; ; y++)
            {
                pixels.Add((x, y));
                if (y == to.Y) break;
                if (err > 0) { x += step; err -= 2 * dy; }
                err += 2 * dx;
            }
        }
    }

    /// <summary>Draws the pixels as one 1-pixel-thick quad per horizontal or vertical run of neighbouring pixels.</summary>
    private void FillRuns(List<(int X, int Y)> pixels, Color color)
    {
        int i = 0;
        while (i < pixels.Count)
        {
            var start = pixels[i];
            var end = start;
            int dirX = 0, dirY = 0;   // the run's direction once it has two pixels
            int j = i + 1;
            for (; j < pixels.Count; j++)
            {
                var p = pixels[j];
                int sx = p.X - end.X, sy = p.Y - end.Y;
                bool neighbour = (sy == 0 && Math.Abs(sx) == 1) || (sx == 0 && Math.Abs(sy) == 1);
                if (!neighbour || (j > i + 1 && (sx != dirX || sy != dirY))) break;
                (dirX, dirY) = (sx, sy);
                end = p;
            }
            FillRect(Math.Min(start.X, end.X), Math.Min(start.Y, end.Y),
                Math.Max(start.X, end.X) + 1, Math.Max(start.Y, end.Y) + 1, color);
            i = j;
        }
    }

    private static int OvalSegments(Rect bounds) =>
        Math.Max(12, (int)MathF.Ceiling((bounds.Width + bounds.Height) / 4));

    private static Vector2 OvalPoint(Vector2 center, Vector2 radius, int i, int n)
    {
        if (i >= n) i = 0;   // close the loop exactly
        float a = MathF.Tau * i / n;
        return new Vector2(center.X + radius.X * MathF.Cos(a), center.Y + radius.Y * MathF.Sin(a));
    }

    /// <summary>The pixel whose centre is nearest the point.</summary>
    private static (int X, int Y) OutlinePixel(Vector2 p) => ((int)MathF.Round(p.X - 0.5f), (int)MathF.Round(p.Y - 0.5f));

    private void TextureQuad(Texture texture, Rect source, Rect destination, float rotationDegrees, Vector2 origin, Color tint)
    {
        var handle = texture.Handle;   // throws if the texture was disposed
        texture.PrepareForSampling();
        float u0 = source.X / texture.Width, u1 = (source.X + source.Width) / texture.Width;
        float v0 = source.Y / texture.Height, v1 = (source.Y + source.Height) / texture.Height;
        if (_device.IsTextureBottomUp(handle))
        {
            // A render target's texture is stored bottom-up (see GlDevice); sample it so it draws upright.
            v0 = 1 - v0;
            v1 = 1 - v1;
        }
        float w = destination.Width, h = destination.Height;
        Vector2 tl = new(-origin.X, -origin.Y), tr = new(w - origin.X, -origin.Y);
        Vector2 br = new(w - origin.X, h - origin.Y), bl = new(-origin.X, h - origin.Y);
        var at = new Vector2(destination.X, destination.Y);
        if (rotationDegrees != 0)
        {
            float rad = rotationDegrees * (MathF.PI / 180f);
            float cos = MathF.Cos(rad), sin = MathF.Sin(rad);
            Vector2 Rot(Vector2 p) => new(p.X * cos - p.Y * sin, p.X * sin + p.Y * cos);
            tl = Rot(tl); tr = Rot(tr); br = Rot(br); bl = Rot(bl);
        }
        _batcher.AddQuad(V(at + tl, new(u0, v0), tint), V(at + tr, new(u1, v0), tint),
            V(at + br, new(u1, v1), tint), V(at + bl, new(u0, v1), tint), handle, Blend, Scissor);
    }
}

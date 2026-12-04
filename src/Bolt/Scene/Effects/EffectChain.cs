using System.Buffers;
using System.Numerics;

namespace Bolt.Scene;

/// <summary>
/// What an <see cref="Effect"/> works with while it changes one camera's picture (<see cref="Effect.Apply"/>): the
/// picture so far, and the passes that make the next one. Valid during that call only; afterwards every member throws
/// <see cref="InvalidOperationException"/>.
/// </summary>
/// <remarks>
/// <para>The picture is a copy of the camera's whole target, 8-bit RGBA, with its depth beside it. An effect changes it
/// by passes: <see cref="Draw"/> runs an <see cref="EffectShader"/> over the camera's rectangle (<see cref="Area"/>),
/// reading the picture so far and writing the next one; two colour textures are swapped behind it, so the next pass,
/// of this effect or the next, reads what this one wrote. After the last effect the camera's rectangle goes back to the
/// camera's target; nothing outside it changes, and nothing outside it is read (see <see cref="EffectShader"/>:
/// shaders read the picture through <c>picture(uv)</c> and <c>sceneDepth(uv)</c>, which clamp to the rectangle).</para>
/// <para>An effect that needs a smaller or a second picture (a blur in two directions at half size) takes scratch
/// targets from <see cref="Scratch"/>, fills one from the picture with <see cref="DrawInto"/>, another from the first,
/// and gives the result to a last <see cref="Draw"/> as one of its textures. A glow, for example:</para>
/// <code>
/// RenderTarget a = pass.Scratch(2), b = pass.Scratch(2, 1);
/// pass.DrawInto(a, bright);             // picture(uv) above a threshold
/// pass.DrawInto(b, blurAcross, a.Texture);   // scratch(uTexture2, uv + k * scratchTexel(uTexture2) * vec2(1, 0))
/// pass.DrawInto(a, blurDown, b.Texture);
/// pass.Draw(add, a.Texture);            // picture(uv) + scratch(uTexture2, uv)
/// </code>
/// </remarks>
public sealed class EffectPass
{
    readonly EffectChain _chain;
    readonly Texture[] _textures = new Texture[8];   // reused by DrawInto
    Frame? _frame;
    ScenePicture? _picture;
    CameraEntity? _camera;
    Vector4 _viewport, _area;   // the camera's rectangle in vUv: corner and size; lowest and highest place to sample
    Matrix4x4 _view, _projection;
    Rect _projected;            // the whole viewport the projection maps to, in pixels from the target's top-left corner
    float _time, _depthScale;
    bool _bottomUp;

    internal EffectPass(EffectChain chain) => _chain = chain;

    internal bool IsOpen => _picture is not null;

    /// <summary>Opens the pass for one camera's effects; <paramref name="drawn"/> is the camera as the picture was drawn
    /// with (its view tweened).</summary>
    internal void Open(Frame frame, ScenePicture picture, CameraEntity camera, Camera drawn)
    {
        (_frame, _picture, _camera) = (frame, picture, camera);
        _time = camera.World.Time;
        var r = picture.Visible;
        float w = picture.Width, h = picture.Height;
        _bottomUp = picture.Color.IsBottomUp;
        // rows counted from below when the picture is stored bottom-up, as vUv counts them
        var y = _bottomUp ? h - r.Y - r.Height : r.Y;
        _viewport = new Vector4(r.X / w, y / h, r.Width / w, r.Height / h);
        _area = new Vector4((r.X + 0.5f) / w, (y + 0.5f) / h, (r.X + r.Width - 0.5f) / w, (y + r.Height - 0.5f) / h);
        // the viewport and projection as Frame.DrawMesh makes them
        var vp = drawn.Viewport ?? new Rect(0, 0, picture.Width, picture.Height);
        float left = MathF.Round(vp.X), top = MathF.Round(vp.Y);
        _projected = new Rect(left, top, MathF.Round(vp.X + vp.Width) - left, MathF.Round(vp.Y + vp.Height) - top);
        _view = drawn.View;
        _projection = drawn.GetProjection(_projected.Width, _projected.Height);
        // world units per view unit along the view direction: the length of the camera's world Z axis
        _depthScale = Matrix4x4.Invert(_view, out var world) ? new Vector3(world.M31, world.M32, world.M33).Length() : 1;
        if (!float.IsFinite(_depthScale) || _depthScale <= 0) _depthScale = 1;
    }

    internal void Close() => (_frame, _picture, _camera) = (null, null, null);

    ScenePicture Live() => _picture ?? throw new InvalidOperationException(
        "An effect pass can be used only inside Effect.Apply, during the render that passed it.");

    /// <summary>The frame the camera is drawn with. Its target changes with every pass; leave its state to the passes.</summary>
    public Frame Frame { get { Live(); return _frame!; } }

    /// <summary>The camera whose picture this is.</summary>
    public CameraEntity Camera { get { Live(); return _camera!; } }

    /// <summary>The picture so far: the camera's whole target as a texture (stored bottom-up), which <see cref="Draw"/>
    /// and <see cref="DrawInto"/> bind as <c>uTexture0</c>. It is another texture after each <see cref="Draw"/>.
    /// Shaders read it with <c>picture(uv)</c>.</summary>
    public Texture Picture => Live().Color;

    /// <summary>The depth of the picture as a texture the picture's size, bound as <c>uTexture1</c> in every pass.
    /// Shaders read it with <c>sceneDepth(uv)</c>.</summary>
    public Texture Depth => Live().Depth;

    /// <summary>The camera's rectangle in the picture: the part of its viewport that is on the target, in pixels from
    /// the target's top-left corner. Only this is written, and only this is read.</summary>
    public Rect Area => Live().Visible;

    /// <summary>The world's clock in seconds (<see cref="World.Time"/>): what the shaders get as <c>uTime</c>.</summary>
    public float Time { get { Live(); return _time; } }

    /// <summary>The view matrix the picture was drawn with: world space to the camera's view space (left-handed, +z
    /// ahead), from the camera's transform as rendered, tweened by <see cref="World.Render"/>'s tween (not the current
    /// transform that <see cref="CameraEntity.Project"/> uses).</summary>
    public Matrix4x4 View { get { Live(); return _view; } }

    /// <summary>The projection the picture was drawn with: view space to OpenGL clip space for the camera's whole
    /// viewport (<see cref="Camera.GetProjection"/>).</summary>
    public Matrix4x4 Projection { get { Live(); return _projection; } }

    /// <summary>
    /// Where a world point is in the picture, as the camera drew it (render tween included): a place in the same
    /// <c>uv</c> space effect shaders use, so a shader can take it as it is (<c>picture(uv)</c>, distances in
    /// <c>uv</c>). Points off the camera's rectangle give places outside it, or outside 0..1.
    /// </summary>
    /// <param name="point">The point in world space.</param>
    /// <param name="inFront">Whether the point is in front of the camera (positive view-space z); when false the place
    /// returned means nothing.</param>
    public Vector2 Project(Vector3 point, out bool inFront)
    {
        Live();
        var v = Vector4.Transform(new Vector4(point, 1), _view);
        inFront = v.Z > 0;
        return Place(Vector4.Transform(v, _projection));
    }

    /// <summary>
    /// Where the point at infinity along a world direction is in the picture (the place a distant sun along
    /// <paramref name="direction"/> would be drawn), as <see cref="Project"/> gives it for a point: <c>(direction, 0)</c>
    /// through the same view, projection and mapping into shader <c>uv</c>. Only the view's rotation (and scale) acts on
    /// a direction, so the place does not depend on where the camera is.
    /// </summary>
    /// <param name="direction">The direction in world space (any length but zero).</param>
    /// <param name="inFront">Whether the direction points ahead of the camera (positive view-space z) and the camera has
    /// a perspective projection; when false the place returned means nothing (an orthographic camera draws no point at
    /// infinity).</param>
    public Vector2 ProjectDirection(Vector3 direction, out bool inFront)
    {
        Live();
        var v = Vector4.Transform(new Vector4(direction, 0), _view);
        var clip = Vector4.Transform(v, _projection);
        inFront = v.Z > 0 && clip.W > 1e-12f;
        return Place(clip);
    }

    /// <summary>A clip-space position as a place in shader <c>uv</c>.</summary>
    Vector2 Place(Vector4 clip)
    {
        var w = MathF.Abs(clip.W) < 1e-12f ? 1e-12f : clip.W;
        float nx = clip.X / w, ny = clip.Y / w;
        var x = _projected.X + (nx + 1) * 0.5f * _projected.Width;
        var top = _projected.Y + (1 - ny) * 0.5f * _projected.Height;   // pixels from the target's top
        var picture = _picture!;
        return new Vector2(x / picture.Width, _bottomUp ? 1 - top / picture.Height : top / picture.Height);
    }

    /// <summary>
    /// One pass over the picture: <paramref name="shader"/> is run for every pixel of <see cref="Area"/>, reading the
    /// picture so far, and what it returns is the picture from now on (<see cref="Picture"/> is the other texture
    /// afterwards). Set the shader's own uniforms before. <paramref name="extra"/> are the effect's own textures, at
    /// most six, which the shader reads as <c>uTexture2</c> onwards: scratch targets' textures (read with
    /// <c>scratch(uTexture2, uv)</c>) or any other (see <see cref="EffectShader"/> on row order). The picture's alpha is
    /// kept unless the shader's <see cref="EffectShader.KeepAlpha"/> is false.
    /// </summary>
    /// <returns>False when nothing was drawn because the shader does not compile on this graphics device (the world
    /// warns once, <see cref="World.Warning"/>); the picture is then as it was.</returns>
    /// <exception cref="ArgumentNullException">The shader or a texture is null.</exception>
    /// <exception cref="ArgumentException">More than six textures; among them the texture this pass writes (the picture
    /// before the last pass).</exception>
    /// <exception cref="ObjectDisposedException">A texture was disposed.</exception>
    /// <exception cref="InvalidOperationException">Called outside <see cref="Effect.Apply"/>.</exception>
    public bool Draw(EffectShader shader, params ReadOnlySpan<Texture> extra)
    {
        var picture = Live();
        ArgumentNullException.ThrowIfNull(shader);
        var written = picture.Next.Texture;
        foreach (var texture in extra)
            if (ReferenceEquals(texture, written))
                throw new ArgumentException("A pass cannot read the picture it writes: that texture was the picture before the last pass.", nameof(extra));
        if (Prepare(shader, new Vector4(0, 0, 1, 1), shader.KeepAlpha) is not { } program) return false;
        picture.Draw(_frame!, program, extra);
        return true;
    }

    /// <summary>
    /// One pass into a scratch target: <paramref name="shader"/> is run for every pixel of <paramref name="scratch"/>,
    /// which stands for the camera's rectangle of the picture (its corners are the rectangle's corners), with the same
    /// inputs as in <see cref="Draw"/>: <c>uv</c> is still a place in the picture, <c>picture(uv)</c> the picture so
    /// far, and <paramref name="extra"/> (<c>uTexture2</c> onwards, at most six) may hold other scratch targets'
    /// textures, but not the one written. The picture itself does not change. All four channels are written as
    /// <c>effect</c> returns them.
    /// </summary>
    /// <param name="scratch">A target from <see cref="Scratch"/> (or any plain colour target of the effect's own).</param>
    /// <param name="shader">The shader to run.</param>
    /// <param name="extra">The effect's own textures.</param>
    /// <returns>False when nothing was drawn because the shader does not compile on this graphics device.</returns>
    /// <exception cref="ArgumentNullException">The target, the shader or a texture is null.</exception>
    /// <exception cref="ArgumentException">More than six textures; the target's own texture among them; a target that
    /// is multisampled or has no colour texture.</exception>
    /// <exception cref="ObjectDisposedException">The target or a texture was disposed.</exception>
    /// <exception cref="InvalidOperationException">Called outside <see cref="Effect.Apply"/>.</exception>
    public bool DrawInto(RenderTarget scratch, EffectShader shader, params ReadOnlySpan<Texture> extra)
    {
        var picture = Live();
        ArgumentNullException.ThrowIfNull(scratch);
        ArgumentNullException.ThrowIfNull(shader);
        if (scratch.Samples > 1 || scratch.IsDepthOnly || scratch.Cube is not null)
            throw new ArgumentException("An effect pass draws into a plain colour target: take one from EffectPass.Scratch.", nameof(scratch));
        if (extra.Length > 6) throw new ArgumentException("An effect pass takes at most six textures of its own.", nameof(extra));
        var own = scratch.Texture;
        foreach (var texture in extra)
            if (ReferenceEquals(texture, own))
                throw new ArgumentException("A pass cannot read the scratch target it draws into: draw into the other one.", nameof(extra));
        if (Prepare(shader, _viewport, keepAlpha: false) is not { } program) return false;
        var frame = _frame!;
        var textures = _textures.AsSpan(0, 2 + extra.Length);
        textures[0] = picture.Color;
        textures[1] = picture.Depth;
        extra.CopyTo(textures[2..]);
        try
        {
            frame.SetTarget(scratch);
            frame.DrawFullScreen(program, textures, BlendMode.None, new Rect(0, 0, scratch.Width, scratch.Height));
        }
        finally
        {
            textures.Clear();   // an effect's own textures are not kept reachable
        }
        return true;
    }

    /// <summary>
    /// A colour target for the passes between reading the picture and writing it: <see cref="Area"/>'s size divided by
    /// <paramref name="divisor"/> (rounded up), 8-bit RGBA, no depth, sampled linearly and clamped at its edges. It
    /// stands for the camera's rectangle, so it holds nothing from outside it. The same target comes back for the same
    /// size, <paramref name="divisor"/> and <paramref name="index"/>, in this render and the next: its pixels are
    /// whatever was last drawn into it (by any effect), so write it before reading it, and do not keep it beyond
    /// <see cref="Effect.Apply"/>. The targets belong to the world's renderer, which keeps a bounded number of them
    /// (<see cref="World.ReleaseGraphics"/> frees them).
    /// </summary>
    /// <param name="divisor">1, 2, 4 or 8.</param>
    /// <param name="index">0 or 1: two targets of a size, to go back and forth between (a blur across, then down).</param>
    /// <exception cref="ArgumentOutOfRangeException">Another <paramref name="divisor"/> or <paramref name="index"/>.</exception>
    /// <exception cref="InvalidOperationException">Called outside <see cref="Effect.Apply"/>.</exception>
    public RenderTarget Scratch(int divisor, int index = 0)
    {
        var area = Live().Visible;
        if (divisor is not (1 or 2 or 4 or 8))
            throw new ArgumentOutOfRangeException(nameof(divisor), divisor, "A scratch target is the camera's rectangle divided by 1, 2, 4 or 8.");
        if (index is not (0 or 1))
            throw new ArgumentOutOfRangeException(nameof(index), index, "There are two scratch targets of each size: 0 and 1.");
        int width = Math.Max(1, ((int)area.Width + divisor - 1) / divisor), height = Math.Max(1, ((int)area.Height + divisor - 1) / divisor);
        return _chain.Scratch(width, height, divisor, index);
    }

    /// <summary>The program of <paramref name="shader"/> with the built-in inputs set, or null (with one warning) when
    /// it does not compile. <paramref name="map"/> takes the place written (vUv) to the place in the picture.</summary>
    Shader? Prepare(EffectShader shader, Vector4 map, bool keepAlpha)
    {
        ArgumentNullException.ThrowIfNull(shader);
        var (picture, camera) = (_picture!, _camera!);
        if (shader.Program() is not { } program)
        {
            if (shader.TakeWarning())
                camera.World.Warn("CameraEffectShader:" + shader.Failure,
                    "A camera effect is not drawn: its shader did not compile on this graphics device. " + shader.Failure);
            return null;
        }
        program.Set("uPictureSize", new Vector2(picture.Width, picture.Height));
        program.Set("uTime", _time);
        program.Set("uDepthRange", new Vector2(camera.Near, camera.Far));
        program.Set("uDepthScale", _depthScale);
        program.Set("uOrthographic", camera.Projection == CameraProjection.Orthographic ? 1f : 0f);
        program.Set("uViewport", _viewport);
        program.Set("uArea", _area);
        program.Set("uPassMap", map);
        program.Set("uKeepAlpha", keepAlpha ? 1f : 0f);
        return program;
    }
}

/// <summary>
/// Runs the camera effects of a camera pass on its scene picture (the renderer's after-pass hook,
/// <see cref="WorldRenderer.AfterPass"/>): the camera's enabled effects in the order of
/// <see cref="CameraEntity.Effects"/>. Owns the scratch targets effects draw into between passes.
/// </summary>
internal sealed class EffectChain
{
    /// <summary>How many scratch targets are kept: the eight one effect can ask for (four divisors, two of each), so
    /// none is dropped while an effect uses it. The one used longest ago goes first.</summary>
    internal const int MaxScratchTargets = 8;

    readonly List<(RenderTarget Target, int Divisor, int Index)> _scratch = [];   // last used first
    readonly EffectPass _pass;
    readonly Camera _drawn;

    /// <param name="drawn">The renderer's camera: during the after-pass hook, the view and projection the camera pass
    /// was drawn with.</param>
    public EffectChain(Camera drawn)
    {
        _drawn = drawn;
        _pass = new EffectPass(this);
    }

    /// <summary>How many scratch targets are kept now (for tests).</summary>
    internal int ScratchCount => _scratch.Count;

    /// <summary>The after-pass callback: <paramref name="camera"/>'s enabled effects, each on what the one before left
    /// in <paramref name="picture"/>. An effect removed, disposed or switched off by one before it does not run.</summary>
    public void Run(Frame frame, ScenePicture picture, CameraEntity camera)
    {
        if (camera.EffectList is not { } effects) return;
        // one pass object serves every render; a render started from inside an effect gets one of its own
        var pass = _pass.IsOpen ? new EffectPass(this) : _pass;
        pass.Open(frame, picture, camera, _drawn);
        // a snapshot: an effect that disposes or removes itself or one before it does not make the next one skip
        var count = effects.Count;
        var run = ArrayPool<Effect>.Shared.Rent(count);
        try
        {
            effects.CopyTo(run, 0);
            for (var i = 0; i < count; i++)
            {
                var effect = run[i];
                // one removed, disposed or switched off by an effect before it does not run
                if (effect.Enabled && !effect.IsDisposed && effects.Contains(effect)) effect.Run(pass);
            }
        }
        finally
        {
            pass.Close();
            ArrayPool<Effect>.Shared.Return(run, clearArray: true);
        }
    }

    /// <summary>The scratch target of this size for this divisor and index, made when first asked for.</summary>
    internal RenderTarget Scratch(int width, int height, int divisor, int index)
    {
        var kept = _scratch;
        for (var i = 0; i < kept.Count; i++)
        {
            var s = kept[i];
            if (s.Divisor != divisor || s.Index != index || s.Target.Width != width || s.Target.Height != height || s.Target.IsDisposed) continue;
            if (i > 0)
            {
                kept.RemoveAt(i);
                kept.Insert(0, s);
            }
            return s.Target;
        }
        while (kept.Count >= MaxScratchTargets)
        {
            var last = kept[^1].Target;
            kept.RemoveAt(kept.Count - 1);
            last.Dispose();
        }
        var made = RenderTarget.Create(width, height, depth: false);
        try
        {
            made.Texture.Filter = TextureFilter.Linear;   // read between its pixels when the picture is larger
            made.Texture.Wrap = TextureWrap.Clamp;
        }
        catch
        {
            made.Dispose();
            throw;
        }
        kept.Insert(0, (made, divisor, index));
        return made;
    }

    /// <summary>Frees the scratch targets; made again when needed.</summary>
    public void Release()
    {
        var all = _scratch.ToArray();
        _scratch.Clear();
        Cleanup.ForEach(all, s => s.Target.Dispose());
    }
}

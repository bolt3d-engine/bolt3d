namespace Bolt.Scene;

/// <summary>
/// A copy of what a camera has drawn so far, as textures: the colour of its target (8-bit RGBA) and, for camera effects,
/// its depth, both the target's size. The world's renderer owns it, makes it when a camera pass first needs one
/// (<see cref="CameraEntity.NeedsScenePicture"/>) and releases it with its other GPU objects.
/// </summary>
/// <remarks>
/// <para>Surfaces that show <see cref="World.SceneTexture"/> sample <see cref="Color"/> after <see cref="TakeColor"/>
/// while they are drawn into the camera's own target.</para>
/// <para>Camera effects work between <see cref="Begin"/> and <see cref="End"/>: <see cref="Begin"/> copies the target's
/// colour and depth in, each effect reads <see cref="Color"/> (and <see cref="Depth"/>) and writes the next picture into
/// <see cref="Next"/>, then calls <see cref="Swap"/> (<see cref="Draw"/> does the three), and <see cref="End"/> writes
/// the colour of <see cref="Visible"/>, alpha included, back to the target. The depth lives in a target of its own that
/// no effect draws into, so it can be sampled in every pass. All three textures are stored bottom-up
/// (<see cref="Texture.IsBottomUp"/>), as every render target's.</para>
/// </remarks>
internal sealed class ScenePicture : IDisposable
{
    readonly RenderTarget _first;    // colour
    readonly RenderTarget _second;   // colour: the other side of the swap
    readonly RenderTarget _depth;    // depth only: copied into, never drawn into
    readonly Texture[] _passTextures = new Texture[8];   // reused by Draw
    bool _swapped;
    bool _begun;
    RenderTarget? _destination;

    /// <summary>A picture for a target of <paramref name="width"/> x <paramref name="height"/> pixels.</summary>
    public ScenePicture(int width, int height)
    {
        RenderTarget? first = null, second = null, depth = null;
        try
        {
            first = RenderTarget.Create(width, height, depth: false);
            second = RenderTarget.Create(width, height, depth: false);
            depth = RenderTarget.CreateDepthOnly(width, height);
            foreach (var texture in (ReadOnlySpan<Texture>)[first.Texture, second.Texture])
            {
                texture.Filter = TextureFilter.Linear;   // looked up between pixels by a distorted surface or a blur
                texture.Wrap = TextureWrap.Clamp;
            }
        }
        catch
        {
            Cleanup.All(() => depth?.Dispose(), () => second?.Dispose(), () => first?.Dispose());
            throw;
        }
        (_first, _second, _depth) = (first, second, depth);
    }

    public int Width => _first.Width;

    public int Height => _first.Height;

    public bool IsDisposed => _first.IsDisposed;

    /// <summary>The picture so far: what <see cref="TakeColor"/> or <see cref="Begin"/> copied, or what the last effect
    /// wrote before its <see cref="Swap"/>.</summary>
    public Texture Color => (_swapped ? _second : _first).Texture;

    /// <summary>The depth <see cref="Begin"/> copied (cleared to the farthest value when the camera's target has no
    /// depth): 0 at the camera's near distance, 1 at its far distance, not linear in between for a perspective
    /// camera. It belongs to neither side of the swap, so every pass may sample it.</summary>
    public Texture Depth => _depth.DepthTexture;

    /// <summary>Where an effect writes the next picture: the colour texture that is not <see cref="Color"/>. After
    /// <see cref="Begin"/> both sides hold the camera's target, so outside <see cref="Visible"/> it always holds what
    /// the target held; inside <see cref="Visible"/> it holds an older pass until written.</summary>
    public RenderTarget Next => _swapped ? _first : _second;

    /// <summary>The part of the camera's viewport on its target, in pixels of the target: what <see cref="Draw"/>
    /// shades and <see cref="End"/> writes back. Set by <see cref="Begin"/>.</summary>
    public Rect Visible { get; private set; }

    /// <summary>What was written into <see cref="Next"/> becomes <see cref="Color"/>.</summary>
    public void Swap() => _swapped = !_swapped;

    /// <summary>Copies the whole colour of <paramref name="destination"/> (null: the window; a multisampled target is
    /// resolved) into <see cref="Color"/>. The frame's target and state are as they were.</summary>
    public void TakeColor(Frame frame, RenderTarget? destination)
    {
        _swapped = false;
        var all = new Rect(0, 0, Width, Height);
        frame.Blit(destination, all, _first, all);
    }

    /// <summary>
    /// Starts the camera effects of one camera pass drawn into <paramref name="destination"/> (null: the window): its
    /// whole colour (into both sides of the swap) and depth are copied in (a multisampled target is resolved), so the
    /// picture holds what the camera drew and, where it did not clear or outside its viewport, what was there before.
    /// Afterwards the frame's target is still <paramref name="destination"/> and its viewport is the whole target.
    /// </summary>
    /// <param name="frame">The frame the pass is drawn with; its target is <paramref name="destination"/>.</param>
    /// <param name="destination">The camera's target, of this picture's size.</param>
    /// <param name="visible">The part of the camera's viewport on the target.</param>
    public void Begin(Frame frame, RenderTarget? destination, Rect visible)
    {
        TakeColor(frame, destination);
        var all = new Rect(0, 0, Width, Height);
        frame.Blit(_first, all, _second, all);
        if (destination is null or { HasDepth: true })
        {
            frame.BlitDepth(destination, _depth);
        }
        else
        {
            frame.SetTarget(_depth);
            frame.ClearDepth();
            frame.SetTarget(destination);
        }
        frame.Viewport = null;
        (_destination, Visible, _begun) = (destination, visible, true);
    }

    /// <summary>
    /// One effect pass: <paramref name="shader"/> (whose vertex shader is <see cref="ShaderPrelude.FullScreenVertex"/>)
    /// reads <see cref="Color"/> as <c>uTexture0</c>, <see cref="Depth"/> as <c>uTexture1</c> and
    /// <paramref name="extra"/> as <c>uTexture2</c> onwards (at most six), sampling the first two at <c>vUv</c>, and
    /// writes <see cref="Next"/>, which then becomes <see cref="Color"/>. <c>vUv</c> and <c>vPicture</c> address the
    /// whole picture; only the pixels of <see cref="Visible"/> are written (all of it with <paramref name="whole"/>).
    /// Outside <see cref="Visible"/> the picture stays what the target held (other cameras' pixels, 2D drawing): a
    /// shader that looks up neighbours reads those across the viewport's edge unless it clamps its lookups to
    /// <see cref="Visible"/>. The frame's target is the one written afterwards: <see cref="End"/> puts the camera's
    /// target back.
    /// </summary>
    public void Draw(Frame frame, Shader shader, ReadOnlySpan<Texture> extra = default, bool whole = false)
    {
        if (extra.Length > 6) throw new ArgumentException("An effect pass takes at most six textures of its own.", nameof(extra));
        var textures = _passTextures.AsSpan(0, 2 + extra.Length);
        textures[0] = Color;
        textures[1] = Depth;
        extra.CopyTo(textures[2..]);
        try
        {
            frame.SetTarget(Next);
            frame.DrawFullScreen(shader, textures, BlendMode.None, whole ? new Rect(0, 0, Width, Height) : Visible);
        }
        finally
        {
            textures.Clear();   // an effect's own textures are not kept reachable
        }
        Swap();
    }

    /// <summary>Ends what <see cref="Begin"/> started: the colour of <see cref="Visible"/>, all four channels, is written
    /// from <see cref="Color"/> back to the camera's target (into every sample of a multisampled one), which is the
    /// frame's target again afterwards, with no viewport. Depth is not written back. Without a <see cref="Begin"/>
    /// nothing happens.</summary>
    public void End(Frame frame)
    {
        if (!_begun) return;
        _begun = false;
        var destination = _destination;
        _destination = null;
        var source = _swapped ? _second : _first;
        if (destination is { Samples: > 1 })
        {
            // drawn as a quad: a multisampled target cannot be the destination of a copy on OpenGL ES
            if (frame.Target != destination) frame.SetTarget(destination);
            var (scissor, blend) = (frame.Scissor, frame.Blend);
            frame.Viewport = null;
            frame.Scissor = null;
            frame.Blend = BlendMode.None;
            frame.DrawTexture(source.Texture, Visible, Visible);
            frame.Flush();
            (frame.Scissor, frame.Blend) = (scissor, blend);
            return;
        }
        frame.Blit(source, Visible, destination, Visible);   // sends what the frame still holds for either first
        if (frame.Target != destination) frame.SetTarget(destination);
        frame.Viewport = null;
    }

    public void Dispose()
    {
        Cleanup.All(_first.Dispose, _second.Dispose, _depth.Dispose);
    }
}

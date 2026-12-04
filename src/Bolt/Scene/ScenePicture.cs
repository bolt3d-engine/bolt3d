namespace Bolt.Scene;

/// <summary>
/// A copy of what a camera has drawn so far, as textures: the colour of its target (8-bit RGBA) and, for camera effects,
/// its depth, both the target's size. The world's renderer owns it, makes it when a camera pass first needs one
/// (<see cref="CameraEntity.NeedsScenePicture"/>), remakes it when the size changes and releases it with its other GPU
/// objects.
/// </summary>
/// <remarks>
/// <para>Surfaces that show <see cref="World.SceneTexture"/> sample <see cref="Color"/> after <see cref="TakeColor"/>
/// while they are drawn into the camera's own target.</para>
/// <para>Camera effects work between <see cref="Begin"/> and <see cref="End"/>: <see cref="Begin"/> copies the target's
/// colour and depth in, each effect reads <see cref="Color"/> (and <see cref="Depth"/>) and writes the next picture into
/// <see cref="Next"/>, then calls <see cref="Swap"/> (<see cref="Draw"/> does the three), and <see cref="End"/> writes
/// the colour of <see cref="Visible"/>, alpha included, back to the target. All three textures are stored bottom-up
/// (<see cref="Texture.IsBottomUp"/>), as every render target's.</para>
/// </remarks>
internal sealed class ScenePicture : IDisposable
{
    readonly RenderTarget _first;    // colour and the depth texture
    readonly RenderTarget _second;   // colour only: the other side of the swap
    readonly Texture[] _passTextures = new Texture[8];   // reused by Draw
    bool _swapped;
    bool _begun;
    RenderTarget? _destination;

    /// <summary>A picture for a target of <paramref name="width"/> x <paramref name="height"/> pixels.</summary>
    public ScenePicture(int width, int height)
    {
        var first = RenderTarget.Create(width, height, RenderTargetDepth.Texture);
        RenderTarget? second = null;
        try
        {
            second = RenderTarget.Create(width, height, depth: false);
            foreach (var texture in (ReadOnlySpan<Texture>)[first.Texture, second.Texture])
            {
                texture.Filter = TextureFilter.Linear;   // looked up between pixels by a distorted surface or a blur
                texture.Wrap = TextureWrap.Clamp;
            }
        }
        catch
        {
            second?.Dispose();
            first.Dispose();
            throw;
        }
        (_first, _second) = (first, second);
    }

    public int Width => _first.Width;

    public int Height => _first.Height;

    public bool IsDisposed => _first.IsDisposed;

    /// <summary>The picture so far: what <see cref="TakeColor"/> or <see cref="Begin"/> copied, or what the last effect
    /// wrote before its <see cref="Swap"/>.</summary>
    public Texture Color => (_swapped ? _second : _first).Texture;

    /// <summary>The depth <see cref="Begin"/> copied (cleared to the farthest value when the camera's target has no
    /// depth): 0 at the camera's near distance, 1 at its far distance, not linear in between for a perspective
    /// camera.</summary>
    public Texture Depth => _first.DepthTexture;

    /// <summary>Where an effect writes the next picture: the colour texture that is not <see cref="Color"/>. What it
    /// holds beforehand is undefined, so a pass that writes only a part of it leaves the rest undefined.</summary>
    public RenderTarget Next => _swapped ? _first : _second;

    /// <summary>The part of the camera's viewport on its target, in pixels of the target: what <see cref="End"/> writes
    /// back. Set by <see cref="Begin"/>.</summary>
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
    /// whole colour and depth are copied in (a multisampled target is resolved), so the picture holds what the camera
    /// drew and, where it did not clear, what was there before. The frame's target is still
    /// <paramref name="destination"/> afterwards.
    /// </summary>
    /// <param name="frame">The frame the pass is drawn with; its target is <paramref name="destination"/>.</param>
    /// <param name="destination">The camera's target, of this picture's size.</param>
    /// <param name="visible">The part of the camera's viewport on the target.</param>
    public void Begin(Frame frame, RenderTarget? destination, Rect visible)
    {
        TakeColor(frame, destination);
        if (destination is null or { HasDepth: true })
        {
            frame.BlitDepth(destination, _first);
        }
        else
        {
            frame.SetTarget(_first);
            frame.ClearDepth();
            frame.SetTarget(destination);
        }
        (_destination, Visible, _begun) = (destination, visible, true);
    }

    /// <summary>
    /// One effect pass over the whole picture: <paramref name="shader"/> (whose vertex shader is
    /// <see cref="ShaderPrelude.FullScreenVertex"/>) reads <see cref="Color"/> as <c>uTexture0</c>, <see cref="Depth"/>
    /// as <c>uTexture1</c> and <paramref name="extra"/> as <c>uTexture2</c> onwards (at most six), sampling the first two
    /// at <c>vUv</c>, and writes every pixel of <see cref="Next"/>, which then becomes <see cref="Color"/>. The whole
    /// picture is written, not only <see cref="Visible"/>, so that the next effect finds neighbours of the same kind
    /// beyond the viewport's edge; <see cref="End"/> writes back <see cref="Visible"/> only. The frame's target is
    /// <see cref="Next"/> (the new one) afterwards: <see cref="End"/> puts the camera's target back.
    /// </summary>
    public void Draw(Frame frame, Shader shader, ReadOnlySpan<Texture> extra = default)
    {
        if (extra.Length > 6) throw new ArgumentException("An effect pass takes at most six textures of its own.", nameof(extra));
        var textures = _passTextures.AsSpan(0, 2 + extra.Length);
        textures[0] = Color;
        textures[1] = Depth;
        extra.CopyTo(textures[2..]);
        try
        {
            frame.SetTarget(Next);
            frame.DrawFullScreen(shader, textures, BlendMode.None, new Rect(0, 0, Width, Height));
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
        Cleanup.All(_first.Dispose, _second.Dispose);
    }
}

// The renderer's side: which camera passes go through a scene picture, and what happens there.
internal sealed partial class WorldRenderer
{
    readonly List<Action<Frame, ScenePicture, CameraEntity>> _afterPass = [];
    ScenePicture? _picture;          // of World.Render's target
    ScenePicture? _texturePicture;   // of the texture or cube face CameraEntity.RenderTo or World.RenderCubeMap draws into

    /// <summary>
    /// What runs on the scene picture of a camera that has camera effects (<see cref="CameraEntity.EffectsForRender"/>
    /// not empty), after everything of its pass is drawn and <see cref="ScenePicture.Begin"/> copied it, and before
    /// <see cref="ScenePicture.End"/> writes the camera's visible rectangle back: each callback in the order added,
    /// with the frame (its target is the camera's target at first), the picture and the camera. A callback may leave
    /// the frame's target and viewport changed (<see cref="ScenePicture.End"/> puts the target back); scissor and blend
    /// are restored after the last one. Cameras without effects do not get here.
    /// </summary>
    internal IReadOnlyList<Action<Frame, ScenePicture, CameraEntity>> AfterPass => _afterPass;

    /// <summary>Adds a callback to <see cref="AfterPass"/>.</summary>
    internal void AddAfterPass(Action<Frame, ScenePicture, CameraEntity> callback)
    {
        ArgumentNullException.ThrowIfNull(callback);
        _afterPass.Add(callback);
    }

    /// <summary>The scene picture of <see cref="Render"/>'s target; null until a camera pass needs one, and after
    /// <see cref="Release"/> (for tests).</summary>
    internal ScenePicture? ScenePicture => _picture;

    /// <summary>The scene picture of the texture or cube face last drawn into by <see cref="RenderCamera"/> or
    /// <see cref="RenderCubeMap"/> with a pass that needed one; null otherwise (for tests).</summary>
    internal ScenePicture? TextureScenePicture => _texturePicture;

    /// <summary>
    /// The end of a camera pass that <see cref="CameraEntity.NeedsScenePicture"/>, after its other items were drawn
    /// into the frame's target. First the items that show the scene texture: the target's colour is copied into the
    /// picture once, the scene texture shows that copy while they are drawn into the target itself (so they get its
    /// depth and, in an antialiased render, its samples), and nothing of it afterwards. Then, for a camera with camera
    /// effects, <see cref="AfterPass"/> between <see cref="ScenePicture.Begin"/> and <see cref="ScenePicture.End"/>.
    /// </summary>
    void FinishThroughScenePicture(Frame frame, CameraPass pass, Rect visible)
    {
        var destination = frame.Target;
        ref var kept = ref _picture;
        if (_drawnInto is not null) kept = ref _texturePicture;
        if (kept is not { IsDisposed: false } picture || picture.Width != frame.Width || picture.Height != frame.Height)
        {
            kept?.Dispose();
            kept = null;
            kept = picture = new ScenePicture(frame.Width, frame.Height);
        }

        if (pass.SceneItems.Count > 0)
        {
            picture.TakeColor(frame, destination);
            var scene = _world.SceneTexture.Data;
            scene.ShowScene(picture.Color);
            try
            {
                DrawItems(frame, pass.SceneItems);
            }
            finally
            {
                scene.ShowScene(null);
            }
        }

        var cam = pass.Camera;
        if (_afterPass.Count == 0 || cam.EffectsForRender.Count == 0) return;
        var (scissor, blend) = (frame.Scissor, frame.Blend);
        picture.Begin(frame, destination, visible);
        try
        {
            foreach (var callback in _afterPass) callback(frame, picture, cam);
        }
        finally
        {
            picture.End(frame);
            frame.Scissor = scissor;
            frame.Blend = blend;
        }
    }

    /// <summary>Frees the scene pictures; made again when needed.</summary>
    void ReleaseScenePictures()
    {
        var (a, b) = (_picture, _texturePicture);
        (_picture, _texturePicture) = (null, null);
        Cleanup.All(() => a?.Dispose(), () => b?.Dispose());
    }
}

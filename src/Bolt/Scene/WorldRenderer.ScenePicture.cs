namespace Bolt.Scene;

/// <summary>Which camera passes go through a <see cref="ScenePicture"/>, and what happens there: the surfaces that
/// show <see cref="World.SceneTexture"/>, then the after-pass hook for cameras with camera effects.</summary>
internal sealed partial class WorldRenderer
{
    /// <summary>How many scene pictures are kept for the textures and cube faces drawn into; the one used longest ago
    /// goes first.</summary>
    internal const int MaxTextureScenePictures = 8;

    readonly List<Action<Frame, ScenePicture, CameraEntity>> _afterPass = [];
    ScenePicture? _picture;                               // of World.Render's target
    readonly List<ScenePicture> _texturePictures = [];    // of RenderTo's textures and cube faces: one per size, last used first
    bool _drawingCubeFaces;                               // RenderCubeMap: camera effects do not run
    readonly EffectChain _effects;                        // runs the cameras' effects; holds their scratch targets

    /// <summary>What runs the cameras' effects (for tests).</summary>
    internal EffectChain Effects => _effects;

    /// <summary>
    /// What runs on the scene picture of a camera that has an enabled camera effect
    /// (<see cref="CameraEntity.HasEnabledEffect"/>), in <see cref="Render"/> and <see cref="RenderCamera"/>, after everything of its pass is drawn and
    /// <see cref="ScenePicture.Begin"/> copied it, and before <see cref="ScenePicture.End"/> writes the camera's visible
    /// rectangle back: each callback in the order added, with the frame (its target is the camera's target, its
    /// viewport the whole of it), the picture and the camera. A callback may leave the frame's target and viewport
    /// changed (<see cref="ScenePicture.End"/> puts the target back); scissor and blend are restored after the last one.
    /// Cameras without effects do not get here, and neither do the faces of <see cref="RenderCubeMap"/> or the
    /// reflections of mirrors. The first callback is the renderer's own: the camera's effects (<see cref="EffectChain.Run"/>).
    /// </summary>
    internal IReadOnlyList<Action<Frame, ScenePicture, CameraEntity>> AfterPass => _afterPass;

    /// <summary>True while <see cref="AfterPass"/> runs (a camera's effects): the world cannot be rendered then, since
    /// the render in progress holds the renderer's camera, lights, shadow and mirror passes, casters and scene picture.</summary>
    internal bool RunningAfterPass { get; private set; }

    /// <summary>Throws when a render of the world is started from inside a camera effect (<see cref="RunningAfterPass"/>).</summary>
    internal void ThrowIfRunningAfterPass()
    {
        if (RunningAfterPass) throw new InvalidOperationException("The world cannot be rendered from inside a camera effect.");
    }

    /// <summary>Adds a callback to <see cref="AfterPass"/>.</summary>
    internal void AddAfterPass(Action<Frame, ScenePicture, CameraEntity> callback)
    {
        ArgumentNullException.ThrowIfNull(callback);
        _afterPass.Add(callback);
    }

    /// <summary>The scene picture of <see cref="Render"/>'s target, remade when the target's size changes; null until a
    /// camera pass needs one, and after <see cref="Release"/> (for tests).</summary>
    internal ScenePicture? ScenePicture => _picture;

    /// <summary>The scene pictures of the textures and cube faces drawn into by <see cref="RenderCamera"/> and
    /// <see cref="RenderCubeMap"/> with a pass that needed one: one per size, the last used first, at most
    /// <see cref="MaxTextureScenePictures"/> (for tests).</summary>
    internal IReadOnlyList<ScenePicture> TextureScenePictures => _texturePictures;

    /// <summary>
    /// The end of a camera pass that <see cref="CameraEntity.NeedsScenePicture"/>, after its other items were drawn
    /// into the frame's target. First the items that show the scene texture: the target's colour is copied into the
    /// picture once, the scene texture shows that copy while they are drawn into the target itself (so they get its
    /// depth and, in an antialiased render, its samples), and nothing of it afterwards. Then, for a camera with camera
    /// effects and not in a cube-map render, <see cref="AfterPass"/> between <see cref="ScenePicture.Begin"/> and
    /// <see cref="ScenePicture.End"/>.
    /// </summary>
    void FinishThroughScenePicture(Frame frame, CameraPass pass, Rect visible)
    {
        var cam = pass.Camera;
        var effects = !_drawingCubeFaces && _afterPass.Count > 0 && cam.HasEnabledEffect;
        if (pass.SceneItems.Count == 0 && !effects) return;
        var destination = frame.Target;
        var picture = _drawnInto is null ? DisplayPicture(frame.Width, frame.Height) : TexturePicture(frame.Width, frame.Height);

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

        if (!effects) return;
        var (scissor, blend) = (frame.Scissor, frame.Blend);
        picture.Begin(frame, destination, visible);
        try
        {
            RunningAfterPass = true;
            foreach (var callback in _afterPass) callback(frame, picture, cam);
        }
        finally
        {
            RunningAfterPass = false;
            picture.End(frame);
            frame.Scissor = scissor;
            frame.Blend = blend;
        }
    }

    ScenePicture DisplayPicture(int width, int height)
    {
        if (_picture is { IsDisposed: false } kept && kept.Width == width && kept.Height == height) return kept;
        _picture?.Dispose();
        _picture = null;
        return _picture = new ScenePicture(width, height);
    }

    /// <summary>The picture for a texture or cube face of this size: kept per size, so a program that renders into
    /// textures of several sizes each frame makes each once.</summary>
    ScenePicture TexturePicture(int width, int height)
    {
        var kept = _texturePictures;
        for (var i = 0; i < kept.Count; i++)
        {
            var p = kept[i];
            if (p.IsDisposed || p.Width != width || p.Height != height) continue;
            if (i > 0)
            {
                kept.RemoveAt(i);
                kept.Insert(0, p);
            }
            return p;
        }
        while (kept.Count >= MaxTextureScenePictures)
        {
            var last = kept[^1];
            kept.RemoveAt(kept.Count - 1);
            last.Dispose();
        }
        var made = new ScenePicture(width, height);
        kept.Insert(0, made);
        return made;
    }

    /// <summary>Frees the scene pictures and the effects' scratch targets; made again when needed.</summary>
    void ReleaseScenePictures()
    {
        var all = new List<ScenePicture>(_texturePictures);
        if (_picture is not null) all.Add(_picture);
        _picture = null;
        _texturePictures.Clear();
        Cleanup.All(() => Cleanup.ForEach(all, p => p.Dispose()), _effects.Release);
    }
}

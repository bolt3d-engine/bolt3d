namespace Bolt.Scene;

/// <summary>
/// Mirrors (<see cref="Mirror"/>): a camera's reflected pre-passes drawn into the world's mirror target at
/// <see cref="World.MirrorScale"/> of its viewport, then that picture drawn into the viewport after the camera's
/// clear, as the background of its own pass.
/// </summary>
internal sealed partial class WorldRenderer
{
    RenderTarget? _mirrorTarget;
    IReadOnlyList<PrePass> _prePasses = [];

    /// <summary>The target reflections are drawn into: one per world, sized for the largest viewport of the last
    /// render that had a mirror; null before, and after <see cref="ReleaseMirrorTarget"/> (for tests).</summary>
    internal RenderTarget? MirrorTarget => _mirrorTarget;

    /// <summary>Frees the mirror target (the last mirror freed, <see cref="Release"/>); made again when needed.</summary>
    internal void ReleaseMirrorTarget()
    {
        _mirrorTarget?.Dispose();
        _mirrorTarget = null;
    }

    /// <summary>Before the cameras: keeps the list's pre-passes and makes the mirror target (with depth) the size the
    /// largest scaled visible viewport with a pre-pass needs, remaking it when that size changed. Linear filtering
    /// when the reflection is smaller than the viewport, nearest at <see cref="World.MirrorScale"/> 1 (pixel for
    /// pixel).</summary>
    void PrepareMirrors(RenderList list, int width, int height)
    {
        _prePasses = list.PrePasses;
        if (_prePasses.Count == 0) return;
        var scale = _world.MirrorScale;
        int w = 0, h = 0;
        foreach (var pass in list.Cameras)
        {
            if (!HasPrePass(pass.Camera) || VisiblePart(pass.Camera, width, height) is not { } visible) continue;
            var (pw, ph) = ScaledSize(visible, scale);
            (w, h) = (Math.Max(w, pw), Math.Max(h, ph));
        }
        if (w == 0) return;
        if (_mirrorTarget is not { IsDisposed: false } target || target.Width != w || target.Height != h)
        {
            ReleaseMirrorTarget();
            _mirrorTarget = target = RenderTarget.Create(w, h, depth: true);
        }
        var filter = scale < 1 ? TextureFilter.Linear : TextureFilter.Nearest;
        if (target.Texture.Filter != filter) target.Texture.Filter = filter;
    }

    bool HasPrePass(CameraEntity camera)
    {
        foreach (var pre in _prePasses)
            if (pre.Camera == camera) return true;
        return false;
    }

    static (int Width, int Height) ScaledSize(Rect visible, float scale) =>
        (Math.Max(1, (int)MathF.Round(visible.Width * scale)), Math.Max(1, (int)MathF.Round(visible.Height * scale)));

    /// <summary>
    /// world.cpp <c>render(Camera*, Mirror*)</c> for each of the camera's pre-passes in order, into the mirror target:
    /// cleared once per camera (to the camera's clear colour when it clears colour, otherwise to transparent black),
    /// depth shared by the camera's mirror passes as in Blitz3D, the reflected camera's culling flipped
    /// (<see cref="Camera.Mirrored"/>; for a camera marked by <see cref="Entity.MirrorOf"/>, whose own culling is
    /// flipped, the plain culling) and its unblended draws opaque (<see cref="Camera.OpaqueAlpha"/>). The part of the
    /// target holding the picture of <paramref name="visible"/>, or null when nothing was drawn. The frame's target is put back and the camera prepared for its own pass.
    /// </summary>
    Rect? RenderReflections(Frame frame, CameraPass pass, Rect visible)
    {
        if (_prePasses.Count == 0 || _mirrorTarget is not { IsDisposed: false } target) return null;
        var scale = _world.MirrorScale;
        var (w, h) = ScaledSize(visible, scale);
        if (w > target.Width || h > target.Height) return null;
        var cam = pass.Camera;
        var back = frame.Target;
        var drawn = false;
        try
        {
            foreach (var pre in _prePasses)
            {
                if (pre.Camera != cam || !PrepareCamera(pre.Pass)) continue;
                if (!drawn)
                {
                    frame.SetTarget(target);
                    frame.Viewport = new Rect(0, 0, w, h);
                    frame.ClearColor(cam.ClearColorEnabled ? Truncated(cam.ClearRgb) : Color.Transparent);
                    frame.ClearDepth();
                    drawn = true;
                }
                // the whole viewport scaled, placed so that its visible part lands at the target's corner
                var vp = cam.Viewport;
                _camera.Viewport = new Rect((vp.X - visible.X) * scale, (vp.Y - visible.Y) * scale,
                    vp.Width * scale, vp.Height * scale);
                _camera.Mirrored = !cam.IsMirrored;   // a marked camera's reflection is a mirror image of a mirror image
                _camera.OpaqueAlpha = true;
                DrawItems(frame, pre.Pass);
            }
        }
        finally
        {
            _camera.OpaqueAlpha = false;
            if (drawn) frame.SetTarget(back);
            PrepareCamera(pass);
        }
        return drawn ? new Rect(0, 0, w, h) : null;
    }

    /// <summary>The reflection <paramref name="picture"/> (a part of the mirror target) stretched over the camera's
    /// <paramref name="visible"/> rectangle, after its clear: replacing what is there when the camera clears colour
    /// (the picture was cleared to its clear colour), otherwise blended by alpha, so pixels the reflection left
    /// transparent keep what the viewport held.</summary>
    /// <remarks>When the picture is only a corner of the target (a smaller camera than the largest), its right and
    /// bottom edges are taken half a texel in, so linear filtering does not mix in what another camera's reflection
    /// left beyond them; the left and top edges are the target's own, clamped.</remarks>
    void DrawReflection(Frame frame, CameraEntity cam, Rect picture, Rect visible)
    {
        frame.Viewport = null;
        frame.Scissor = null;
        frame.Blend = cam.ClearColorEnabled ? BlendMode.None : BlendMode.Alpha;
        var target = _mirrorTarget!;
        var source = picture with
        {
            Width = picture.Width < target.Width ? picture.Width - 0.5f : picture.Width,
            Height = picture.Height < target.Height ? picture.Height - 0.5f : picture.Height,
        };
        frame.DrawTexture(target.Texture, source, visible);
        frame.Flush();   // nothing of the mirror target stays queued after the render
    }
}

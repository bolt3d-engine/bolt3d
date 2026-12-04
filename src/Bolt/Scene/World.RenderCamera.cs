using Bolt.Scene.Geom;

namespace Bolt.Scene;

// CameraEntity.RenderTo: one camera drawn into a frame of a 2D texture.
public sealed partial class World
{
    /// <summary><see cref="CameraEntity.RenderTo"/>: the checks, then <paramref name="camera"/>'s pass drawn into frame
    /// <paramref name="textureFrame"/> of <paramref name="texture"/>. A camera that follows the target sees the texture as
    /// its target for the render and its viewport is put back afterwards.</summary>
    internal void RenderCamera(Frame frame, CameraEntity camera, WorldTexture texture, int textureFrame)
    {
        ArgumentNullException.ThrowIfNull(frame);
        ArgumentNullException.ThrowIfNull(texture);
        camera.ThrowIfFreed();
        _renderer?.ThrowIfRunningAfterPass();
        if (texture.IsSceneTexture)
            throw new ArgumentException("The scene texture cannot be drawn into: it shows the picture behind the surface being drawn.", nameof(texture));
        if (texture.IsCube)
            throw new ArgumentException("The texture is a cube map: draw into it with World.RenderCubeMap.", nameof(texture));
        if (textureFrame < 0 || textureFrame >= texture.FrameCount)
            throw new ArgumentOutOfRangeException(nameof(textureFrame), textureFrame,
                $"The texture has {texture.FrameCount} frame(s), so there is no frame {textureFrame}.");
        if (texture.GetFrame(textureFrame) is null)   // throws when the texture is gone
            throw new InvalidOperationException("The texture has no pixels on the GPU: it was made without a graphics device.");

        var follows = camera.FollowsTarget;
        var viewport = camera.Viewport;
        if (follows) camera.FollowTarget(texture.Width, texture.Height);
        try
        {
            var list = BuildRenderCameraList(camera);
            (_renderer ??= new WorldRenderer(this)).RenderCamera(frame, list, texture, textureFrame);
        }
        finally
        {
            if (follows) camera.FollowTarget((int)viewport.Width, (int)viewport.Height);
        }
    }

    /// <summary>What <see cref="CameraEntity.RenderTo"/> draws: <paramref name="camera"/>'s one pass from where it is, at
    /// the current state (tween 1), hidden or not, with the lights and without mirrors or the world's other cameras;
    /// empty when the camera does not draw (<see cref="CameraProjection.None"/> or an empty viewport).</summary>
    internal RenderList BuildRenderCameraList(CameraEntity camera)
    {
        ArgumentNullException.ThrowIfNull(camera);
        camera.ThrowIfFreed();
        if (camera.World != this) throw new ArgumentException("The camera belongs to another world.", nameof(camera));
        if (!camera.Draws) return new RenderList([], []);
        ReadOnlySpan<BTransform> view = [camera.WorldTform];
        return RenderListBuilder.BuildViews(this, camera, view, hide: null);
    }
}

public sealed partial class CameraEntity
{
    /// <summary>
    /// Draws what this camera sees into frame <paramref name="textureFrame"/> of <paramref name="texture"/>, now, with a
    /// depth buffer the texture's size (cleared first; one depth texture is shared by every frame of that size and kept
    /// by the world). The camera's viewport is used as set, in pixels of the texture and clipped to it; a camera that
    /// <see cref="FollowsTarget"/> uses the whole texture (its viewport is as it was afterwards). The camera's clearing,
    /// range, zoom, projection and fog apply; it draws whether hidden or not (hiding is the way to keep a helper camera
    /// out of <see cref="World.Render"/>), seeing the current state (no tweening), the world's lighting, ambient light,
    /// wireframe and draw order. Whatever shows that frame of the texture (an entity or surface whose combined brush has
    /// it in a layer) is left out: a draw cannot sample what it draws into. <see cref="Mirror"/>s are not drawn; surfaces
    /// that show the world's <see cref="World.SceneTexture"/> are, seeing what was drawn into the texture so far. Shadows
    /// are drawn as by <see cref="World.Render"/> (see <see cref="LightEntity.Shadows"/>): directional cascades fitted to
    /// this camera, spot and point maps made or reused for the frame. A camera
    /// that does not draw (<see cref="CameraProjection.None"/>, an empty viewport, or one wholly outside the texture)
    /// leaves the texture as it was.
    /// </summary>
    /// <remarks>
    /// <para>Call it, like <see cref="World.Render"/>, with a frame between <see cref="Frame"/>'s begin and end: the
    /// frame's target, viewport, scissor and blend are as they were afterwards, and <see cref="World.TrianglesRendered"/>
    /// still counts the last <see cref="World.Render"/>.</para>
    /// <para>The texture keeps its picture the right way up wherever it is drawn and in <see cref="WorldTexture.GetPixels"/>.
    /// A texture without an alpha channel (<see cref="WorldTexture.HasAlphaChannel"/>) stays opaque wherever the camera
    /// drew; one with an alpha channel keeps the alpha drawn (cleared to 1). The render target over the frame is made by
    /// the first call and kept with the texture; mipmaps are remade before the texture is next drawn.</para>
    /// </remarks>
    /// <param name="frame">The frame to draw with.</param>
    /// <param name="texture">A 2D texture made with a graphics device.</param>
    /// <param name="textureFrame">The frame of <paramref name="texture"/> to draw into.</param>
    /// <exception cref="ArgumentNullException"><paramref name="frame"/> or <paramref name="texture"/> is null.</exception>
    /// <exception cref="ArgumentException"><paramref name="texture"/> is a cube map (<see cref="WorldTexture.IsCube"/>) or a
    /// scene texture (<see cref="WorldTexture.IsSceneTexture"/>).</exception>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="texture"/> has no frame <paramref name="textureFrame"/>.</exception>
    /// <exception cref="ObjectDisposedException">The camera was freed, or the texture is gone (<see cref="WorldTexture.IsReleased"/>).</exception>
    /// <exception cref="InvalidOperationException"><paramref name="texture"/> was made without a graphics device, or this
    /// is called from inside a camera effect of the camera's world (<see cref="Effect"/>).</exception>
    public void RenderTo(Frame frame, WorldTexture texture, int textureFrame = 0) =>
        World.RenderCamera(frame, this, texture, textureFrame);
}

/// <summary>The depth textures render targets over texture frames draw with (<see cref="CameraEntity.RenderTo"/>): one per
/// size, shared by every frame of that size that has a target, made when the first of them is and disposed when the last
/// of them goes (or with the world's renderer).</summary>
internal sealed class SharedDepthTextures
{
    readonly Dictionary<(int Width, int Height), (Texture Texture, int Users)> _bySize = [];

    /// <summary>The depth texture of this size, one more user.</summary>
    public Texture Take(int width, int height)
    {
        var key = (width, height);
        if (_bySize.TryGetValue(key, out var e) && !e.Texture.IsDisposed)
        {
            _bySize[key] = (e.Texture, e.Users + 1);
            return e.Texture;
        }
        var made = Texture.Create(width, height, TextureFormat.Depth24);
        _bySize[key] = (made, 1);
        return made;
    }

    /// <summary>One user of <paramref name="depth"/> fewer; the last disposes it. A texture these no longer hold (released
    /// or replaced) is ignored.</summary>
    public void Give(Texture depth)
    {
        var key = (depth.Width, depth.Height);
        if (!_bySize.TryGetValue(key, out var e) || !ReferenceEquals(e.Texture, depth)) return;
        if (e.Users > 1)
        {
            _bySize[key] = (depth, e.Users - 1);
            return;
        }
        _bySize.Remove(key);
        depth.Dispose();
    }

    /// <summary>Disposes every depth texture; targets made over them are remade at their next use.</summary>
    public void Release()
    {
        var all = _bySize.Values.Select(e => e.Texture).ToList();
        _bySize.Clear();
        Cleanup.ForEach(all, t => t.Dispose());
    }

    /// <summary>How many depth textures are kept (for tests).</summary>
    internal int Count => _bySize.Count;
}

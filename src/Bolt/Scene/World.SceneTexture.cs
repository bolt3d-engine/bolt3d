namespace Bolt.Scene;

// World.SceneTexture: the texture that shows the picture behind the surface being drawn.
public sealed partial class World
{
    WorldTexture? _sceneTexture;

    /// <summary>
    /// The texture that holds the picture behind the surface being drawn: put it in a layer of a brush or an entity
    /// (with any blend, scale, position or rotation, as any texture) and that surface shows what its camera has drawn so
    /// far. Made on first use; the same texture every time, for the life of the world.
    /// </summary>
    /// <remarks>
    /// <para>Whatever shows it (an entity or surface whose combined brush has it in a layer) is drawn after everything
    /// else of its camera's pass, far to near by the entity's distance to the camera (entities at the same distance in
    /// creation order), using the depth buffer as it otherwise would (an opaque one tests and writes depth, a
    /// transparent one tests only, one with an <see cref="Entity.Order"/> does neither). Before the first of them the
    /// renderer copies the camera's target, the whole of it, and all of them sample that one copy: they do not see each
    /// other. A texture coordinate (u, v) addresses the target from its top-left corner (0, 0) to its bottom-right
    /// (1, 1), so a surface whose coordinates are its own place on the target shows exactly what is behind it. Outside
    /// 0..1 the edge pixels repeat. The picture's alpha is not used (the texture has no alpha channel).</para>
    /// <para>This works in <see cref="Render"/>, <see cref="CameraEntity.RenderTo"/> and
    /// <see cref="RenderCubeMap(Frame, WorldTexture, System.Numerics.Vector3, Entity?)"/>; such surfaces are left out of
    /// the reflections of <see cref="Mirror"/>s. A render in which nothing shows the texture is drawn exactly as if it
    /// did not exist.</para>
    /// <para>The world owns it: <see cref="WorldTexture.Free"/> on it does nothing (a handle made by
    /// <see cref="WorldTexture.Share"/> is freed as any other), its pixels cannot be read or set
    /// (<see cref="WorldTexture.GetPixels"/> and <see cref="WorldTexture.SetPixels"/> throw
    /// <see cref="InvalidOperationException"/>) and a camera cannot be drawn into it (<see cref="CameraEntity.RenderTo"/>
    /// throws <see cref="ArgumentException"/>). It has a picture only while the surfaces showing it are drawn:
    /// <see cref="WorldTexture.GetFrame"/> gives null at any other time. Its <see cref="WorldTexture.Width"/> and
    /// <see cref="WorldTexture.Height"/> are those of the target last drawn with it (1 x 1 before), which may be a
    /// texture or a cube face rather than the display.</para>
    /// </remarks>
    public WorldTexture SceneTexture => _sceneTexture ??= WorldTexture.CreateScene();

    /// <summary>The scene texture when something may show it (a brush layer or another handle holds it); null when it
    /// was never asked for or only the world holds it, so that building a render list need not look for it.</summary>
    internal TextureData? ShownSceneTexture => _sceneTexture is { Data: { ReferenceCount: > 1 } data } ? data : null;
}

public sealed partial class WorldTexture
{
    bool _ownedByWorld;

    /// <summary>Whether this is a world's <see cref="World.SceneTexture"/> (or a handle sharing it): it shows the
    /// picture behind the surface being drawn, and its pixels cannot be read, set or drawn into.</summary>
    public bool IsSceneTexture => Data.IsScene;

    /// <summary>A scene texture: one frame, 1 x 1 until the renderer first lends it a picture, colour without alpha.</summary>
    internal static WorldTexture CreateScene()
    {
        var frames = new TextureFrames(1, 1, new Texture?[1]) { Borrows = true };
        return new WorldTexture(new TextureData(1, 1, TextureFlags.Color, "", frames) { IsScene = true }) { _ownedByWorld = true };
    }

    void ThrowIfSceneTexture()
    {
        if (IsSceneTexture)
            throw new InvalidOperationException(
                "The scene texture's pixels cannot be read or set: it shows the picture behind the surface being drawn.");
    }
}

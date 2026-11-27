using Bolt.Scene;

namespace Bolt.Blitz;

/// <summary>The sprite, plane and mirror commands of bbblitz3d.cpp (bbCreateSprite … bbSpriteViewMode, bbCreatePlane,
/// bbCreateMirror). Thin: the
/// world layer's <see cref="Sprite"/> and <see cref="Bolt.Scene.Plane"/> draw themselves; <see cref="Blitz3DState"/>
/// resolves handles with Blitz3D's debug-mode messages ("Entity is not a sprite"), always on. Sprites and planes are
/// models: the entity brush commands (EntityColor, EntityAlpha, EntityTexture …) apply to them, the mesh commands do not
/// ("Entity is not a mesh").</summary>
[BlitzCommands]
public static class SpriteCommands
{
    static Blitz3DState S(BlitzRuntime runtime) => Blitz3DState.Of(runtime);

    /// <summary>CreateSprite: a white, full-bright 2x2 square facing the camera (view mode 1).</summary>
    [BlitzCommand] public static int CreateSprite(BlitzRuntime runtime, int parent = 0)
    {
        var state = S(runtime);
        var p = state.Parent(parent);
        return state.HandleOf(state.World.CreateSprite(p));
    }

    /// <summary>LoadSprite: a full-bright sprite with the image as its texture, loaded as LoadTexture loads it (texture
    /// filters, cache, path rules, power-of-two sizes in compatibility mode); the blend from the flags as written:
    /// masked (4) opaque with holes, else alpha (2) blended, else added. The sprite has the size of any sprite. 0 when
    /// the file is missing or cannot be read.</summary>
    [BlitzCommand] public static int LoadSprite(BlitzRuntime runtime, string file, int texture_flags = 1, int parent = 0)
    {
        var state = S(runtime);
        var p = state.Parent(parent);
        if (TextureCommands.Load(runtime, file, texture_flags, 0, 0, 0, 1) is not { } texture)
            return 0;
        try
        {
            return state.HandleOf(state.World.CreateSprite(texture, (TextureFlags)texture_flags, p));
        }
        finally
        {
            texture.Free();   // the sprite holds its own reference, as bbLoadSprite's local Texture goes out of scope
        }
    }

    /// <summary>RotateSprite: the roll about the line of sight, in degrees (not added to the previous one).</summary>
    [BlitzCommand] public static void RotateSprite(BlitzRuntime runtime, int sprite, float angle) =>
        S(runtime).Sprite(sprite).Rotation = angle;

    /// <summary>ScaleSprite: the half width and half height in the sprite's own units (1, 1 at first).</summary>
    [BlitzCommand] public static void ScaleSprite(BlitzRuntime runtime, int sprite, float x_scale, float y_scale)
    {
        var s = S(runtime).Sprite(sprite);
        s.ScaleX = x_scale;
        s.ScaleY = y_scale;
    }

    /// <summary>HandleSprite: the point of the square (-1..1 each way, 0,0 the centre) at the sprite's position.</summary>
    [BlitzCommand] public static void HandleSprite(BlitzRuntime runtime, int sprite, float x_handle, float y_handle)
    {
        var s = S(runtime).Sprite(sprite);
        s.HandleX = x_handle;
        s.HandleY = y_handle;
    }

    /// <summary>SpriteViewMode: 1 faces the camera, 2 fixed (the entity's own orientation), 3 upright, 4 upright turned by
    /// the camera's yaw; any other value is kept and drawn as fixed, as Blitz3D.</summary>
    [BlitzCommand] public static void SpriteViewMode(BlitzRuntime runtime, int sprite, int view_mode) =>
        S(runtime).Sprite(sprite).ViewMode = (SpriteViewMode)view_mode;

    // ----- planes -----

    /// <summary>CreatePlane: an endless flat plane at y = 0 facing up. Segments 1..20, else "Illegal number of segments"
    /// (Blitz3D's debug-mode check, after the parent's; always on in Bolt, where real Blitz3D's release build creates the
    /// plane anyway). The number is kept but does not change the drawing (one polygon).</summary>
    [BlitzCommand] public static int CreatePlane(BlitzRuntime runtime, int segments = 1, int parent = 0)
    {
        var state = S(runtime);
        var p = state.Parent(parent);
        if (segments is < 1 or > 20)
            throw new BlitzRuntimeException("Illegal number of segments");
        return state.HandleOf(state.World.CreatePlane(segments, p));
    }

    // ----- mirrors -----

    /// <summary>CreateMirror: a mirror in its own x-z plane (bbCreateMirror: debugParent, then a new mirror under the
    /// parent). Every camera sees the scene reflected in it, drawn behind its own picture at
    /// <see cref="World.MirrorScale"/> resolution. A mirror is neither a model nor a mesh.</summary>
    [BlitzCommand] public static int CreateMirror(BlitzRuntime runtime, int parent = 0)
    {
        var state = S(runtime);
        var p = state.Parent(parent);
        return state.HandleOf(state.World.CreateMirror(p));
    }
}

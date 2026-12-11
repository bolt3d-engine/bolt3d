using Bolt.Scene;

namespace Bolt.Blitz;

/// <summary>Bolt's own commands for placing entities and seeing from them, which Blitz3D does not have (Milestone 5,
/// the placement and instances track). Thin: the world layer does the work; <see cref="Blitz3DState"/> resolves handles
/// and checks the 3D mode.</summary>
[BlitzCommands(Extension = true)]
public static class PlacementCommands
{
    /// <summary>RenderCubeMap entity, texture: the world around the entity drawn into the six faces of frame 0 of a cube
    /// texture, now (<see cref="World.RenderCubeMap(Frame, WorldTexture, System.Numerics.Vector3, Entity?)"/>): each face
    /// is what a 90-degree square view from the entity's world position sees in that face's direction (the views of
    /// SetCubeFace's example), its rotation and scale not used. The entity, with its children, is left out of its own map,
    /// hidden or not; so is whatever shows the cube (a draw cannot sample the cube it draws into), and mirrors. A camera
    /// gives its range, fog and clear colour and mode; any other entity sees 1 to 1000 without fog, cleared to black.
    /// Pending 2D drawing is sent and drawing into texture buffers reaches the textures first (as RenderWorld); the world's
    /// clock is set from MilliSecs; afterwards the cube's buffer reads the picture in every face. Nothing on the display
    /// changes. Errors: "Entity does not exist", "Texture does not exist", "Texture is not a cube map".</summary>
    [BlitzCommand] public static void RenderCubeMap(BlitzRuntime runtime, int entity, int texture)
    {
        var state = Blitz3DState.Of(runtime);
        var world = state.World;
        var e = state.Entity(entity);
        var tex = state.Texture(texture);
        if (!tex.IsCube)
            throw new BlitzRuntimeException("Texture is not a cube map");
        var graphics = runtime.Graphics;
        graphics.FlushDrawing();             // pending 2D drawing into texture buffers must land before they are synced
        var buffers = TextureBuffers.Of(runtime);
        buffers.Sync();                      // drawing into texture buffers reaches the textures, under the render
        world.Time = World3DCommands.WorldSeconds(runtime);
        var position = e.GetPosition(global: true);
        if (e is CameraEntity camera)
            world.RenderCubeMap(graphics.OpenFrame(), tex, position, camera, hide: e);
        else
            world.RenderCubeMap(graphics.OpenFrame(), tex, position, hide: e);
        buffers.MarkRendered(tex, 0);
    }

    /// <summary>MirrorEntity entity, source, surface: places the entity at the mirror image of the source in the
    /// surface entity's plane (<see cref="Entity.MirrorOf"/>): its local XZ plane through its position, as for
    /// CreateMirror and CreatePlane. The entity's transform becomes a true mirror image, kept through the entity's own
    /// parent; it does not follow the source or the surface afterwards (call it again each frame). A camera placed so
    /// draws the scene the right way out (with reversed culling, as a mirror's pass): with CameraClipPlane on the same
    /// surface and RenderCamera into a texture shown on the surface, placed by screen position, it makes a flat mirror or
    /// water. Angles read back from the entity are whatever the mirrored matrix gives: for a source turned (pitch, yaw, 0)
    /// in a level surface, (-pitch, yaw, 0), with the Y scale negative. ScaleEntity on the entity ends the mirroring (it
    /// then draws as any camera). The source may be the entity itself (mirrored in place). When the surface, the source
    /// or an entity above the entity is scaled to 0 on an axis, or a position is not a number, there is no mirror image:
    /// the entity is left as it was and, in debug mode, "MirrorEntity produced NaN: …" is written to the debug log once.
    /// Errors: "Entity does not exist" (for each of the three, in that order), "MirrorEntity: an entity cannot be
    /// mirrored in itself" (the surface is the entity).</summary>
    [BlitzCommand] public static void MirrorEntity(BlitzRuntime runtime, int entity, int source, int surface)
    {
        var state = Blitz3DState.Of(runtime);
        var e = state.Entity(entity);
        var from = state.Entity(source);
        var plane = state.Entity(surface);
        if (plane == e)
            throw new BlitzRuntimeException(MirroredInItself);
        bool placed;
        try
        {
            placed = e.MirrorOf(from, plane);
        }
        catch (ArgumentException)            // the handles are resolved: only "in itself" is left, checked above
        {
            throw new BlitzRuntimeException(MirroredInItself);
        }
        catch (ObjectDisposedException)
        {
            throw new BlitzRuntimeException("Entity does not exist");
        }
        if (!placed)
            state.WarnOnce(nameof(MirrorEntity), $"{nameof(MirrorEntity)} produced NaN: the surface, the source or an " +
                "entity above the entity is scaled to 0 on an axis, or a position is not a number");
    }

    const string MirroredInItself = "MirrorEntity: an entity cannot be mirrored in itself";

    /// <summary>CopyEntityInstance(entity [, parent]): an instance of the entity and of its whole hierarchy, shown, under
    /// the parent, returned as CopyEntity returns a copy (<see cref="Entity.CopyInstance"/>). An instance is drawn
    /// together with the original and its other instances: those a camera sees cost one draw call per surface instead
    /// of one each, which makes hundreds of trees or stones cheap.
    /// <para>Each instance has its own position, rotation, scale, parent, name, shown or hidden state, EntityOrder,
    /// EntityAutoFade, and everything that is not drawing (EntityType, EntityRadius, EntityBox, EntityPickMode and the
    /// rest), which start as the original's. Shared by the original and all its instances are the mesh and its
    /// surfaces, the entity's colour, alpha, shininess, blend, EntityFX and textures (and so what the textures do), and
    /// whether it casts and receives shadows: EntityColor, EntityAlpha, EntityTexture, PaintEntity,
    /// EntityCastShadows, EntityReceiveShadows and the like on the original or on any instance change all of them, as
    /// do the surface and mesh commands on the shared mesh. Children are made instances too; their handles
    /// come from GetChild and FindChild as for a copy. EntityClass answers as for the original. Freeing the original
    /// leaves the instances as they are; what they share is released with the last of them. CopyEntity of an instance
    /// gives an ordinary copy (the same mesh; its colour, textures and shadow settings its own); CopyEntityInstance of
    /// an instance gives another instance of the same original.</para>
    /// <para>An instance that fades (EntityAutoFade) or has an EntityOrder is simply drawn by itself, in its place;
    /// instances drawn with blending (an alpha below 1, a blend mode, a transparent texture) are drawn one by one, as
    /// they must be sorted. Anything that is not a mesh (a pivot, camera, light, sprite, plane, terrain) gives what
    /// CopyEntity gives; so does an animated model (with bones, or MD2), each copy of which needs a pose of its own, and
    /// in debug mode the debug log says so once. The one visible difference from a scene built with CopyEntity: where
    /// two opaque surfaces of different entities are at exactly the same depth at a pixel, which of them shows may
    /// differ. Errors: "Entity does not exist", "Parent entity does not exist".</para></summary>
    [BlitzCommand] public static int CopyEntityInstance(BlitzRuntime runtime, int entity, int parent = 0)
    {
        var state = Blitz3DState.Of(runtime);
        var e = state.Entity(entity);
        var p = state.Parent(parent);
        return state.HandleOf(e.CopyInstance(p));
    }
}

using Bolt.Scene;

namespace Bolt.Blitz;

/// <summary>The pick commands of bbblitz3d.cpp: EntityPickMode, the picks (LinePick, EntityPick, CameraPick), the line of
/// sight (EntityVisible) and the Picked… values the last pick left.
///
/// Thin: the world layer's port of Blitz3D's picking does the work; <see cref="Blitz3DState"/> resolves handles with
/// Blitz3D's debug-mode messages, always on. The pick state is Blitz3D's (sticky): a pick sets the time to 1, a hit sets
/// position, normal, time and entity, only a polygon hit sets surface and triangle, a miss sets the entity to 0 and keeps
/// the rest. Entities and surfaces come back as the handles the program holds; one freed since the pick is 0 (real
/// Blitz3D returns the freed object's old handle).</summary>
[BlitzCommands]
public static class PickCommands
{
    static Blitz3DState S(BlitzRuntime runtime) => Blitz3DState.Of(runtime);

    /// <summary>EntityPickMode: 0 none, 1 sphere (EntityRadius), 2 polygons, 3 box (EntityBox); any other value is kept
    /// and never hits. The obscurer flag decides whether the entity blocks EntityVisible.</summary>
    [BlitzCommand] public static void EntityPickMode(BlitzRuntime runtime, int entity, int pick_geometry, int obscurer = 1) =>
        S(runtime).Entity(entity).SetPickMode(pick_geometry, obscurer != 0);

    /// <summary>LinePick: the nearest entity hit by a sphere of the radius (0, a ray) swept from x,y,z along dx,dy,dz,
    /// or 0.</summary>
    [BlitzCommand] public static int LinePick(BlitzRuntime runtime, float x, float y, float z, float dx, float dy, float dz, float radius = 0)
    {
        var state = S(runtime);
        return Hit(state, state.World.LinePick(new(x, y, z), new(dx, dy, dz), radius));
    }

    /// <summary>EntityPick: a ray from the entity along its +Z axis, range times that axis's length.</summary>
    [BlitzCommand] public static int EntityPick(BlitzRuntime runtime, int entity, float range)
    {
        var state = S(runtime);
        return Hit(state, state.Entity(entity).Pick(range));
    }

    /// <summary>CameraPick: a ray through the viewport point, in pixels from the viewport's top left corner (Blitz3D does
    /// not subtract the viewport's position).</summary>
    [BlitzCommand] public static int CameraPick(BlitzRuntime runtime, int camera, float viewport_x, float viewport_y)
    {
        var state = S(runtime);
        return Hit(state, state.Camera(camera).Pick(viewport_x, viewport_y));
    }

    static int Hit(Blitz3DState state, PickResult? result) => result is { } r ? Handle(state, r.Entity) : 0;

    /// <summary>EntityVisible: 1 when no obscuring entity with a pick mode, other than the two, lies on the line from the
    /// source's position to the destination's; the Picked… values are not changed.</summary>
    [BlitzCommand] public static int EntityVisible(BlitzRuntime runtime, int src_entity, int dest_entity)
    {
        var state = S(runtime);
        var source = state.Entity(src_entity);
        return state.Entity(dest_entity).IsVisibleFrom(source) ? 1 : 0;
    }

    // ----- the last pick -----

    [BlitzCommand] public static float PickedX(BlitzRuntime runtime) => S(runtime).LastPick.Position.X;
    [BlitzCommand] public static float PickedY(BlitzRuntime runtime) => S(runtime).LastPick.Position.Y;
    [BlitzCommand] public static float PickedZ(BlitzRuntime runtime) => S(runtime).LastPick.Position.Z;
    [BlitzCommand] public static float PickedNX(BlitzRuntime runtime) => S(runtime).LastPick.Normal.X;
    [BlitzCommand] public static float PickedNY(BlitzRuntime runtime) => S(runtime).LastPick.Normal.Y;
    [BlitzCommand] public static float PickedNZ(BlitzRuntime runtime) => S(runtime).LastPick.Normal.Z;
    [BlitzCommand] public static float PickedTime(BlitzRuntime runtime) => S(runtime).LastPick.Time;

    [BlitzCommand] public static int PickedEntity(BlitzRuntime runtime)
    {
        var state = S(runtime);
        return Handle(state, state.LastPick.Entity);
    }

    [BlitzCommand] public static int PickedSurface(BlitzRuntime runtime)
    {
        var state = S(runtime);
        var surface = state.LastPick.Surface;
        return surface is null || surface.IsFreed ? 0 : state.HandleOf(surface);
    }

    [BlitzCommand] public static int PickedTriangle(BlitzRuntime runtime) => S(runtime).LastPick.Triangle;

    static int Handle(Blitz3DState state, Entity? entity) => entity is null || entity.IsFreed ? 0 : state.HandleOf(entity);
}

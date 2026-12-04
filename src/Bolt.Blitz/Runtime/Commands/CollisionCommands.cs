using Bolt.Scene;

namespace Bolt.Blitz;

/// <summary>The collision commands of bbblitz3d.cpp: the rules (Collisions, ClearCollisions), an entity's collision
/// settings (EntityType, GetEntityType, EntityRadius, EntityBox, ResetEntity) and the records of its last update
/// (EntityCollided, CountCollisions and the Collision… commands). UpdateWorld runs the collisions
/// (<see cref="World3DCommands"/>).
///
/// Thin: the world layer's port of Blitz3D's collide loop does the work; <see cref="Blitz3DState"/> resolves handles with
/// Blitz3D's debug-mode messages, always on. Entities and surfaces come back as the handles the program holds. A record
/// keeps an entity freed after the update: real Blitz3D returns its old handle (a dangling pointer), Bolt returns 0, and
/// 0 for the surface of a freed mesh.</summary>
[BlitzCommands]
public static class CollisionCommands
{
    static Blitz3DState S(BlitzRuntime runtime) => Blitz3DState.Of(runtime);

    // ----- rules -----

    /// <summary>Collisions: a rule for sources of one type against destinations of another, from the next UpdateWorld;
    /// a pair that already has a rule keeps the first. A type outside 0..999 is "Collisions type must be in the range
    /// 0...999" (Bolt's text: Blitz3D has no check and writes outside its table). Method and response are not checked:
    /// any other method never hits and any other response slides, as in Blitz3D.</summary>
    [BlitzCommand] public static void Collisions(BlitzRuntime runtime, int source_type, int destination_type, int method, int response)
    {
        var world = S(runtime).World;
        if (!IsType(source_type) || !IsType(destination_type))
            throw new BlitzRuntimeException("Collisions type must be in the range 0...999");
        world.Collisions(source_type, destination_type, method, response);
    }

    [BlitzCommand] public static void ClearCollisions(BlitzRuntime runtime) => S(runtime).World.ClearCollisions();

    static bool IsType(int type) => type >= 0 && type <= World.MaxCollisionType;

    // ----- settings -----

    /// <summary>EntityType: the collision type, 0..999 (else "EntityType ID must be in the range 0...999", after the
    /// entity check), with the entity reset; recursive sets the children too.</summary>
    [BlitzCommand] public static void EntityType(BlitzRuntime runtime, int entity, int collision_type, int recursive = 0)
    {
        var e = S(runtime).Entity(entity);
        if (!IsType(collision_type))
            throw new BlitzRuntimeException("EntityType ID must be in the range 0...999");
        e.SetCollisionType(collision_type, recursive != 0);
    }

    [BlitzCommand] public static int GetEntityType(BlitzRuntime runtime, int entity) => S(runtime).Entity(entity).CollisionType;

    /// <summary>EntityRadius: y radius 0 (the default) is the x radius.</summary>
    [BlitzCommand] public static void EntityRadius(BlitzRuntime runtime, int entity, float x_radius, float y_radius = 0) =>
        S(runtime).Entity(entity).SetRadius(x_radius, y_radius);

    [BlitzCommand] public static void EntityBox(BlitzRuntime runtime, int entity, float x, float y, float z, float width, float height, float depth) =>
        S(runtime).Entity(entity).SetBox(x, y, z, width, height, depth);

    [BlitzCommand] public static void ResetEntity(BlitzRuntime runtime, int entity) => S(runtime).Entity(entity).Reset();

    // ----- records -----

    /// <summary>EntityCollided: the first entity of the given type in the entity's records, or 0 (freed entities are
    /// skipped).</summary>
    [BlitzCommand] public static int EntityCollided(BlitzRuntime runtime, int entity, int type)
    {
        var state = S(runtime);
        return state.HandleOf(state.Entity(entity).Collided(type));
    }

    [BlitzCommand] public static int CountCollisions(BlitzRuntime runtime, int entity) => S(runtime).Entity(entity).Collisions.Count;

    [BlitzCommand] public static float CollisionX(BlitzRuntime runtime, int entity, int collision_index) =>
        Record(runtime, entity, collision_index).Position.X;

    [BlitzCommand] public static float CollisionY(BlitzRuntime runtime, int entity, int collision_index) =>
        Record(runtime, entity, collision_index).Position.Y;

    [BlitzCommand] public static float CollisionZ(BlitzRuntime runtime, int entity, int collision_index) =>
        Record(runtime, entity, collision_index).Position.Z;

    [BlitzCommand] public static float CollisionNX(BlitzRuntime runtime, int entity, int collision_index) =>
        Record(runtime, entity, collision_index).Normal.X;

    [BlitzCommand] public static float CollisionNY(BlitzRuntime runtime, int entity, int collision_index) =>
        Record(runtime, entity, collision_index).Normal.Y;

    [BlitzCommand] public static float CollisionNZ(BlitzRuntime runtime, int entity, int collision_index) =>
        Record(runtime, entity, collision_index).Normal.Z;

    [BlitzCommand] public static float CollisionTime(BlitzRuntime runtime, int entity, int collision_index) =>
        Record(runtime, entity, collision_index).Time;

    /// <summary>CollisionForce (Bolt's own): how hard a physics contact pushed in the last update; 0 for a collision of
    /// Blitz's own collide step. Reads the record only, so it never loads the physics.</summary>
    [BlitzCommand] public static float CollisionForce(BlitzRuntime runtime, int entity, int collision_index) =>
        Record(runtime, entity, collision_index).Force;

    /// <summary>CollisionEntity: the other entity's handle; 0 when it was freed since (real Blitz3D returns the freed
    /// entity's old handle).</summary>
    [BlitzCommand] public static int CollisionEntity(BlitzRuntime runtime, int entity, int collision_index) =>
        S(runtime).HandleOfLive(Record(runtime, entity, collision_index).Entity);

    /// <summary>CollisionSurface: the surface hit by the polygon method, else 0; 0 when its mesh was freed since.</summary>
    [BlitzCommand] public static int CollisionSurface(BlitzRuntime runtime, int entity, int collision_index) =>
        S(runtime).HandleOfLive(Record(runtime, entity, collision_index).Surface);

    /// <summary>CollisionTriangle: the triangle hit by the polygon method; 65535 for the sphere and box methods.</summary>
    [BlitzCommand] public static int CollisionTriangle(BlitzRuntime runtime, int entity, int collision_index) =>
        Record(runtime, entity, collision_index).Triangle;

    /// <summary>debugColl: the entity, then the index from 1 to CountCollisions ("Collision index out of range").</summary>
    static CollisionInfo Record(BlitzRuntime runtime, int entity, int index)
    {
        var collisions = S(runtime).Entity(entity).Collisions;
        if (index < 1 || index > collisions.Count)
            throw new BlitzRuntimeException("Collision index out of range");
        return collisions[index - 1];
    }
}

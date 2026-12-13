using System.Numerics;
using System.Runtime.CompilerServices;
using Bolt.Scene;

namespace Bolt.Blitz;

/// <summary>The physics commands (Bolt's own; real Blitz3D has none): rigid bodies for entities (EntityBody,
/// FreeEntityBody), the world's gravity and rate (WorldGravity, PhysicsRate), pushes, forces and twists (PushEntity,
/// ForceEntity, TwistEntity), velocity and spin (EntityVelocity, EntityVelocityX/Y/Z, EntitySpin), the surface
/// (EntityFriction, EntityBounce) and sleeping (EntityAsleep, WakeEntity). Contacts are read with the collision commands
/// (<see cref="CollisionCommands.CollisionForce"/> among them). A program's own function of the same name replaces any of
/// them, as for any Blitz3D command.
///
/// Every command needs the 3D mode first, then resolves its entity through <see cref="Blitz3DState"/> and checks its
/// arguments with its own messages ("&lt;Command&gt;: ..."), so no exception of the physics library reaches a program.
///
/// A program that runs none of these never loads Bolt.Physics or Bepu: no type of theirs appears in this class, which
/// the command registry reflects over, nor in any field, signature or static constructor of a class every program
/// touches. They are named only inside <see cref="PhysicsBridge"/>, whose methods are not inlined and are compiled the
/// first time a physics command reaches the physics. The first physics command of a run sets the run's flag that lets
/// <see cref="Blitz3DState"/> dispose the world's physics when it frees the world.</summary>
[BlitzCommands]
public static class PhysicsCommands
{
    /// <summary>The run's physics state: whether a physics command has reached the physics in this run.</summary>
    sealed class RunState
    {
        internal bool Used;
    }

    /// <summary>The run's 3D state and world ("3D Graphics mode not set" first), with the run marked as using
    /// physics.</summary>
    internal static (Blitz3DState State, World World) Open(BlitzRuntime runtime)
    {
        var state = Blitz3DState.Of(runtime);
        var world = state.World;
        runtime.State<RunState>().Used = true;
        return (state, world);
    }

    /// <summary>Called where <see cref="Blitz3DState"/> frees <paramref name="world"/> (Graphics3D again, Graphics,
    /// EndGraphics, the end of the run): disposes the world's physics and forgets the run's joint handles
    /// (<see cref="JointCommands.Forget"/>) if a physics command ran in this run; otherwise touches nothing of the
    /// physics.</summary>
    internal static void Closing(BlitzRuntime runtime, World world)
    {
        if (!runtime.State<RunState>().Used)
            return;
        try
        {
            PhysicsBridge.Dispose(world);
        }
        finally
        {
            JointCommands.Forget(runtime);
        }
    }

    // ----- bodies and the world -----

    /// <summary>EntityBody: gives the entity a body sized from the entity itself (replacing the one it had); mass 0 is
    /// static. Shape: 0 chosen for you, 1 sphere, 2 polygons, 3 box, 4 capsule, 5 hull. A body the physics refuses
    /// gives "EntityBody: " and the reason (see <see cref="PhysicsBridge.SetBody"/>).</summary>
    [BlitzCommand] public static void EntityBody(BlitzRuntime runtime, int entity, float mass, int shape = 0)
    {
        var (state, world) = Open(runtime);
        var e = state.Entity(entity);
        Finite(nameof(EntityBody), mass);
        if (mass < 0)
            throw new BlitzRuntimeException("EntityBody: mass must be 0 or more");
        if (shape is < 0 or > 5)
            throw new BlitzRuntimeException("EntityBody: shape must be 0 to 5");
        PhysicsBridge.SetBody(world, e, mass, shape);
    }

    /// <summary>FreeEntityBody: removes the body; the entity stays where it is. Does nothing when it has none.</summary>
    [BlitzCommand] public static void FreeEntityBody(BlitzRuntime runtime, int entity)
    {
        var (state, world) = Open(runtime);
        PhysicsBridge.RemoveBody(world, state.Entity(entity));
    }

    /// <summary>WorldGravity: gravity for all bodies, in units per second squared. None until called.</summary>
    [BlitzCommand] public static void WorldGravity(BlitzRuntime runtime, float x, float y, float z)
    {
        var (_, world) = Open(runtime);
        Finite(nameof(WorldGravity), x, y, z);
        PhysicsBridge.Gravity(world, new Vector3(x, y, z));
    }

    /// <summary>PhysicsRate: how many UpdateWorld time units make one second of physics. Default 60.</summary>
    [BlitzCommand] public static void PhysicsRate(BlitzRuntime runtime, float updates_per_second)
    {
        var (_, world) = Open(runtime);
        Finite(nameof(PhysicsRate), updates_per_second);
        if (updates_per_second <= 0)
            throw new BlitzRuntimeException("PhysicsRate: the rate must be more than 0");
        PhysicsBridge.Rate(world, updates_per_second);
    }

    // ----- moving bodies -----

    /// <summary>PushEntity: an impulse, once; with px, py, pz it hits at that world point (and so also turns the
    /// body).</summary>
    [BlitzCommand] public static void PushEntity(BlitzRuntime runtime, int entity, float x, float y, float z,
        float px = float.NaN, float py = float.NaN, float pz = float.NaN)
    {
        var (state, world) = Open(runtime);
        var e = state.Entity(entity);
        Finite(nameof(PushEntity), x, y, z);
        var point = Point(nameof(PushEntity), px, py, pz);
        PhysicsBridge.Push(world, e, nameof(PushEntity), new Vector3(x, y, z), point);
    }

    /// <summary>ForceEntity: a force for the next update only; with px, py, pz it acts at that world point.</summary>
    [BlitzCommand] public static void ForceEntity(BlitzRuntime runtime, int entity, float x, float y, float z,
        float px = float.NaN, float py = float.NaN, float pz = float.NaN)
    {
        var (state, world) = Open(runtime);
        var e = state.Entity(entity);
        Finite(nameof(ForceEntity), x, y, z);
        var point = Point(nameof(ForceEntity), px, py, pz);
        PhysicsBridge.Force(world, e, nameof(ForceEntity), new Vector3(x, y, z), point);
    }

    /// <summary>TwistEntity: a turning impulse; x, y, z turn the body as pitch, yaw and roll spin do.</summary>
    [BlitzCommand] public static void TwistEntity(BlitzRuntime runtime, int entity, float x, float y, float z)
    {
        var (state, world) = Open(runtime);
        var e = state.Entity(entity);
        Finite(nameof(TwistEntity), x, y, z);
        PhysicsBridge.Twist(world, e, nameof(TwistEntity), new Vector3(x, y, z));
    }

    /// <summary>EntityVelocity: sets the velocity, in units per second.</summary>
    [BlitzCommand] public static void EntityVelocity(BlitzRuntime runtime, int entity, float x, float y, float z)
    {
        var (state, world) = Open(runtime);
        var e = state.Entity(entity);
        Finite(nameof(EntityVelocity), x, y, z);
        PhysicsBridge.SetVelocity(world, e, nameof(EntityVelocity), new Vector3(x, y, z));
    }

    /// <summary>EntityVelocityX: the velocity's x (0 for a static body).</summary>
    [BlitzCommand] public static float EntityVelocityX(BlitzRuntime runtime, int entity) =>
        Velocity(runtime, entity, nameof(EntityVelocityX)).X;

    /// <summary>EntityVelocityY: the velocity's y (0 for a static body).</summary>
    [BlitzCommand] public static float EntityVelocityY(BlitzRuntime runtime, int entity) =>
        Velocity(runtime, entity, nameof(EntityVelocityY)).Y;

    /// <summary>EntityVelocityZ: the velocity's z (0 for a static body).</summary>
    [BlitzCommand] public static float EntityVelocityZ(BlitzRuntime runtime, int entity) =>
        Velocity(runtime, entity, nameof(EntityVelocityZ)).Z;

    static Vector3 Velocity(BlitzRuntime runtime, int entity, string command)
    {
        var (state, world) = Open(runtime);
        return PhysicsBridge.Velocity(world, state.Entity(entity), command);
    }

    /// <summary>EntitySpin: sets the turning speed, pitch, yaw and roll in degrees per second.</summary>
    [BlitzCommand] public static void EntitySpin(BlitzRuntime runtime, int entity, float pitch, float yaw, float roll)
    {
        var (state, world) = Open(runtime);
        var e = state.Entity(entity);
        Finite(nameof(EntitySpin), pitch, yaw, roll);
        PhysicsBridge.Spin(world, e, nameof(EntitySpin), new Vector3(pitch, yaw, roll));
    }

    // ----- surface and sleep -----

    /// <summary>EntityFriction: 0 = ice, 1 = rubber (more is allowed). Default 0.5.</summary>
    [BlitzCommand] public static void EntityFriction(BlitzRuntime runtime, int entity, float friction)
    {
        var (state, world) = Open(runtime);
        var e = state.Entity(entity);
        Finite(nameof(EntityFriction), friction);
        if (friction < 0)
            throw new BlitzRuntimeException("EntityFriction: friction must be 0 or more");
        PhysicsBridge.Friction(world, e, nameof(EntityFriction), friction);
    }

    /// <summary>EntityBounce: 0 = none, 1 = keeps bouncing. Default 0.</summary>
    [BlitzCommand] public static void EntityBounce(BlitzRuntime runtime, int entity, float bounce)
    {
        var (state, world) = Open(runtime);
        var e = state.Entity(entity);
        Finite(nameof(EntityBounce), bounce);
        if (bounce is < 0 or > 1)
            throw new BlitzRuntimeException("EntityBounce: bounce must be between 0 and 1");
        PhysicsBridge.Bounce(world, e, nameof(EntityBounce), bounce);
    }

    /// <summary>EntityAsleep: 1 when the body is at rest and not being simulated (never for a static body).</summary>
    [BlitzCommand] public static int EntityAsleep(BlitzRuntime runtime, int entity)
    {
        var (state, world) = Open(runtime);
        return PhysicsBridge.Asleep(world, state.Entity(entity), nameof(EntityAsleep)) ? 1 : 0;
    }

    /// <summary>WakeEntity: wakes the body (nothing for a static body).</summary>
    [BlitzCommand] public static void WakeEntity(BlitzRuntime runtime, int entity)
    {
        var (state, world) = Open(runtime);
        PhysicsBridge.Wake(world, state.Entity(entity), nameof(WakeEntity));
    }

    // ----- argument checks -----

    internal static void Finite(string command, float a, float b = 0, float c = 0)
    {
        if (!float.IsFinite(a) || !float.IsFinite(b) || !float.IsFinite(c))
            throw new BlitzRuntimeException($"{command}: every number must be finite");
    }

    /// <summary>The optional world point: none when px, py, pz were all left out (their NaN defaults). The arguments
    /// given are those up to the last one that is not NaN; each must be finite, and there must be all three.</summary>
    static Vector3? Point(string command, float px, float py, float pz)
    {
        var given = !float.IsNaN(pz) ? 3 : !float.IsNaN(py) ? 2 : !float.IsNaN(px) ? 1 : 0;
        if (given == 0)
            return null;
        if (!float.IsFinite(px) || (given >= 2 && !float.IsFinite(py)) || (given == 3 && !float.IsFinite(pz)))
            throw new BlitzRuntimeException($"{command}: every number must be finite");
        if (given < 3)
            throw new BlitzRuntimeException($"{command}: give all of px, py, pz or none");
        return new Vector3(px, py, pz);
    }
}

/// <summary>The only code of Bolt.Blitz that names a type of Bolt.Physics. Each method is compiled (and so loads the
/// physics assemblies) the first time a physics command calls it, and is never inlined into its caller, whose own
/// compilation would otherwise load them. Arguments arrive checked; what is left to check needs the physics: whether
/// the entity has a body, whether it is static, its size, its parents' bodies.</summary>
internal static class PhysicsBridge
{
    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static void Dispose(World world) => Bolt.Physics.PhysicsWorld.Find(world)?.Dispose();

    /// <summary>Gives the body, checking in order: a parent with a dynamic body, the physics' refusal of the shape
    /// (<see cref="Bolt.Physics.BodyRefusal"/>), no size, and mass 0 for an entity joined to a static body or the world.
    /// Every <see cref="Bolt.Physics.BodyRefusedException"/>, those found while the shape is built included (a static
    /// mesh whose triangles all have no area, a hull of a flat mesh), becomes "EntityBody: " and its reason.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static void SetBody(World world, Entity entity, float mass, int shape)
    {
        var physics = Bolt.Physics.PhysicsWorld.For(world);
        var kind = (Bolt.Physics.BodyShape)shape;
        for (var p = entity.Parent; p is not null; p = p.Parent)
            if (physics.BodyOf(p) is { IsStatic: false })
                throw new BlitzRuntimeException("EntityBody: a parent of this entity already has a body");
        try
        {
            if (Bolt.Physics.ShapeBuilder.Refusal(entity, kind, mass) is { } refusal)
                throw new Bolt.Physics.BodyRefusedException(refusal);
            if (Bolt.Physics.ShapeBuilder.TryMeasure(entity, kind, mass) is null)
                throw new BlitzRuntimeException("EntityBody: the entity has no size");
            if (mass == 0 && physics.JoinedToStatic(entity))
                throw new Bolt.Physics.BodyRefusedException(Bolt.Physics.BodyRefusal.JointToStatic);
            physics.SetBody(entity, mass, kind);
        }
        catch (Bolt.Physics.BodyRefusedException e)
        {
            throw new BlitzRuntimeException("EntityBody: " + e.Message);
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static void RemoveBody(World world, Entity entity) => Bolt.Physics.PhysicsWorld.Find(world)?.RemoveBody(entity);

    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static void Gravity(World world, Vector3 gravity) => Bolt.Physics.PhysicsWorld.For(world).Gravity = gravity;

    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static void Rate(World world, float rate) => Bolt.Physics.PhysicsWorld.For(world).Rate = rate;

    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static void Push(World world, Entity entity, string command, Vector3 impulse, Vector3? point) =>
        Dynamic(world, entity, command).Push(impulse, point);

    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static void Force(World world, Entity entity, string command, Vector3 force, Vector3? point) =>
        Dynamic(world, entity, command).Force(force, point);

    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static void Twist(World world, Entity entity, string command, Vector3 impulse) =>
        Dynamic(world, entity, command).Twist(impulse);

    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static void SetVelocity(World world, Entity entity, string command, Vector3 velocity) =>
        Dynamic(world, entity, command).Velocity = velocity;

    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static Vector3 Velocity(World world, Entity entity, string command) => Body(world, entity, command).Velocity;

    /// <summary>The entity's body as the scene dump shows it: its mass, velocity and whether it sleeps; null when it has
    /// none (or the world has no physics).</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static (float Mass, Vector3 Velocity, bool Asleep)? BodyInfo(World world, Entity entity) =>
        Bolt.Physics.PhysicsWorld.Find(world)?.BodyOf(entity) is { } body
            ? (body.Mass, body.IsStatic ? Vector3.Zero : body.Velocity, !body.IsStatic && body.Asleep)
            : null;

    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static void Spin(World world, Entity entity, string command, Vector3 spin) =>
        Dynamic(world, entity, command).Spin = spin;

    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static void Friction(World world, Entity entity, string command, float friction) =>
        Body(world, entity, command).Friction = friction;

    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static void Bounce(World world, Entity entity, string command, float bounce) =>
        Body(world, entity, command).Bounce = bounce;

    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static bool Asleep(World world, Entity entity, string command) => Body(world, entity, command).Asleep;

    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static void Wake(World world, Entity entity, string command) => Body(world, entity, command).Wake();

    /// <summary>The entity's body, or "&lt;Command&gt;: this entity has no body; call EntityBody first".</summary>
    static Bolt.Physics.EntityBody Body(World world, Entity entity, string command) =>
        Bolt.Physics.PhysicsWorld.Find(world)?.BodyOf(entity)
        ?? throw new BlitzRuntimeException($"{command}: this entity has no body; call EntityBody first");

    /// <summary>The entity's body when it can be moved: "&lt;Command&gt;: a static body (mass 0) cannot be moved this
    /// way" for a static one.</summary>
    static Bolt.Physics.EntityBody Dynamic(World world, Entity entity, string command)
    {
        var body = Body(world, entity, command);
        return body.IsStatic
            ? throw new BlitzRuntimeException($"{command}: a static body (mass 0) cannot be moved this way")
            : body;
    }
}

using System.Numerics;
using System.Runtime.CompilerServices;
using Bolt.Scene;

namespace Bolt.Blitz;

/// <summary>The joint commands (Bolt's own; real Blitz3D has none): joints between the bodies of two entities, or of one
/// and the world (entity2 0), made by CreateBallJoint, CreateHingeJoint, CreateFixedJoint and CreateSpringJoint, a
/// hinge's limits (JointLimits) and FreeJoint. A joint is an integer handle of the run's <see cref="HandleTable"/>, which
/// holds a <see cref="JointHandle"/>; Graphics3D, Graphics, EndGraphics and the end of the run forget every one
/// (<see cref="Forget"/>, from <see cref="PhysicsCommands.Closing"/>).
///
/// Every command needs the 3D mode first (<see cref="PhysicsCommands.Open"/>), then resolves its entities through
/// <see cref="Blitz3DState"/> and checks its numbers with its own messages ("&lt;Command&gt;: ..."); what needs the
/// physics (the bodies) is checked in <see cref="JointBridge"/>, so no exception of the physics library reaches a program.
/// As for <see cref="PhysicsCommands"/>, no type of Bolt.Physics appears in this class: a program that runs none of
/// these never loads the physics.</summary>
[BlitzCommands]
public static class JointCommands
{
    /// <summary>The run's joint handles, forgotten with the 3D world.</summary>
    sealed class RunState
    {
        internal readonly HashSet<int> Handles = [];
    }

    /// <summary>CreateBallJoint: joins two bodies (entity2 0: the world) at a world point, at most 100000 from the
    /// centre of each body; they turn freely about it.</summary>
    [BlitzCommand] public static int CreateBallJoint(BlitzRuntime runtime, int entity1, int entity2, float x, float y, float z)
    {
        var (world, e1, e2) = Entities(runtime, entity1, entity2);
        PhysicsCommands.Finite(nameof(CreateBallJoint), x, y, z);
        return Add(runtime, JointBridge.Ball(world, e1, e2, nameof(CreateBallJoint), new Vector3(x, y, z)));
    }

    /// <summary>CreateHingeJoint: joins two bodies (entity2 0: the world) at a world point, at most 100000 from the
    /// centre of each body, turning only about the world axis ax, ay, az; its angle is right-handed about the axis as
    /// given.</summary>
    [BlitzCommand] public static int CreateHingeJoint(BlitzRuntime runtime, int entity1, int entity2, float x, float y, float z,
        float ax, float ay, float az)
    {
        var (world, e1, e2) = Entities(runtime, entity1, entity2);
        PhysicsCommands.Finite(nameof(CreateHingeJoint), x, y, z);
        PhysicsCommands.Finite(nameof(CreateHingeJoint), ax, ay, az);
        // too long to measure (its length overflows) is refused too: it could not be made a direction
        var length = new Vector3(ax, ay, az).Length();
        if (!float.IsFinite(length) || !(length >= 1e-6f))
            throw new BlitzRuntimeException("CreateHingeJoint: the axis must not be 0,0,0");
        return Add(runtime, JointBridge.Hinge(world, e1, e2, nameof(CreateHingeJoint), new Vector3(x, y, z), new Vector3(ax, ay, az)));
    }

    /// <summary>CreateFixedJoint: welds two bodies (entity2 0: the world) as they stand.</summary>
    [BlitzCommand] public static int CreateFixedJoint(BlitzRuntime runtime, int entity1, int entity2)
    {
        var (world, e1, e2) = Entities(runtime, entity1, entity2);
        return Add(runtime, JointBridge.Fixed(world, e1, e2, nameof(CreateFixedJoint)));
    }

    /// <summary>CreateSpringJoint: holds the centres of two bodies (entity2 0: the world's 0,0,0) length apart (at most
    /// 100000) on a spring of frequency swings per second (below 0.001 treated as 0.001, above 120 as 120) and damping
    /// (1: no overshoot).</summary>
    [BlitzCommand] public static int CreateSpringJoint(BlitzRuntime runtime, int entity1, int entity2, float length, float frequency,
        float damping)
    {
        var (world, e1, e2) = Entities(runtime, entity1, entity2);
        PhysicsCommands.Finite(nameof(CreateSpringJoint), length, frequency, damping);
        if (length < 0)
            throw new BlitzRuntimeException("CreateSpringJoint: length must be 0 or more");
        if (length > 100000)
            throw new BlitzRuntimeException("CreateSpringJoint: length must be 100000 or less");
        if (frequency <= 0)
            throw new BlitzRuntimeException("CreateSpringJoint: frequency must be more than 0");
        if (damping < 0)
            throw new BlitzRuntimeException("CreateSpringJoint: damping must be 0 or more");
        return Add(runtime, JointBridge.Spring(world, e1, e2, nameof(CreateSpringJoint), length, frequency, damping));
    }

    /// <summary>JointLimits: limits a hinge's turn to min .. max degrees (each -180 to 180), counted from where it was
    /// made; again, replaces them.</summary>
    [BlitzCommand] public static void JointLimits(BlitzRuntime runtime, int joint, float min, float max)
    {
        PhysicsCommands.Open(runtime);
        var handle = Handle(runtime, joint);
        PhysicsCommands.Finite(nameof(JointLimits), min, max);
        JointBridge.Limits(handle.Joint, min, max);
    }

    /// <summary>FreeJoint: removes the joint (nothing more when it went with one of its bodies) and forgets the
    /// handle.</summary>
    [BlitzCommand] public static void FreeJoint(BlitzRuntime runtime, int joint)
    {
        var (_, world) = PhysicsCommands.Open(runtime);
        var handle = Handle(runtime, joint);
        JointBridge.Free(world, handle.Joint);
        runtime.Handles.Remove(joint);
        runtime.State<RunState>().Handles.Remove(joint);
    }

    /// <summary>Called by <see cref="PhysicsCommands.Closing"/> when the 3D world is freed: forgets every joint handle of
    /// the run, so using one again is "Joint does not exist".</summary>
    internal static void Forget(BlitzRuntime runtime)
    {
        var handles = runtime.State<RunState>().Handles;
        foreach (var handle in handles)
            runtime.Handles.Remove(handle);
        handles.Clear();
    }

    /// <summary>The 3D mode, then entity1, then entity2 (none for 0, the world).</summary>
    static (World World, Entity Entity1, Entity? Entity2) Entities(BlitzRuntime runtime, int entity1, int entity2)
    {
        var (state, world) = PhysicsCommands.Open(runtime);
        var e1 = state.Entity(entity1);
        var e2 = entity2 == 0 ? null : state.Entity(entity2);
        return (world, e1, e2);
    }

    static int Add(BlitzRuntime runtime, object joint)
    {
        var handle = runtime.Handles.Add(new JointHandle { Joint = joint });
        runtime.State<RunState>().Handles.Add(handle);
        return handle;
    }

    static JointHandle Handle(BlitzRuntime runtime, int joint) =>
        runtime.Handles.Get<JointHandle>(joint, "Joint does not exist");
}

/// <summary>What the run's <see cref="HandleTable"/> holds for a joint: the physics' joint, typed as object so that
/// no type of Bolt.Physics appears outside <see cref="JointBridge"/>.</summary>
internal sealed class JointHandle
{
    internal object Joint = null!;
}

/// <summary>The only code of the joint commands that names a type of Bolt.Physics, as <see cref="PhysicsBridge"/> is for
/// the other physics commands: its methods are not inlined, and compiled the first time a joint command reaches the
/// physics. Arguments arrive checked; what is left needs the physics, in order: the same entity twice, entity1 without a
/// body, entity2 without a body, both static (mass 0; the world counts as static), and for a ball joint or hinge a
/// point farther than 100000 from the centre of either body.</summary>
internal static class JointBridge
{
    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static object Ball(World world, Entity entity1, Entity? entity2, string command, Vector3 point) =>
        Reaching(Physics(world, entity1, entity2, command), entity1, entity2, command, point).CreateBallJoint(entity1, entity2, point);

    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static object Hinge(World world, Entity entity1, Entity? entity2, string command, Vector3 point, Vector3 axis) =>
        Reaching(Physics(world, entity1, entity2, command), entity1, entity2, command, point)
            .CreateHingeJoint(entity1, entity2, point, axis);

    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static object Fixed(World world, Entity entity1, Entity? entity2, string command) =>
        Physics(world, entity1, entity2, command).CreateFixedJoint(entity1, entity2);

    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static object Spring(World world, Entity entity1, Entity? entity2, string command, float length, float frequency,
        float damping) =>
        Physics(world, entity1, entity2, command).CreateSpringJoint(entity1, entity2, length, frequency, damping);

    /// <summary>JointLimits' checks after the handle and the finite check, in the library's order: not a hinge, removed,
    /// outside -180 .. 180, min above max.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static void Limits(object handle, float min, float max)
    {
        var joint = (Bolt.Physics.Joint)handle;
        if (joint.Kind != Bolt.Physics.JointKind.Hinge)
            throw new BlitzRuntimeException("JointLimits: only a hinge joint has limits");
        if (joint.Removed)
            throw new BlitzRuntimeException("JointLimits: the joint was removed with one of its bodies");
        if (min is < -180 or > 180 || max is < -180 or > 180)
            throw new BlitzRuntimeException("JointLimits: min and max must be between -180 and 180");
        if (min > max)
            throw new BlitzRuntimeException("JointLimits: min must not be above max");
        joint.SetLimits(min, max);
    }

    /// <summary>Frees the joint; nothing for one removed with one of its bodies.</summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    internal static void Free(World world, object handle)
    {
        var joint = (Bolt.Physics.Joint)handle;
        if (!joint.Removed)
            Bolt.Physics.PhysicsWorld.Find(world)?.FreeJoint(joint);
    }

    /// <summary><paramref name="physics"/>, after checking that <paramref name="point"/> is no farther than 100000 from
    /// the centre of either entity's body (for the world, entity1's only).</summary>
    static Bolt.Physics.PhysicsWorld Reaching(Bolt.Physics.PhysicsWorld physics, Entity entity1, Entity? entity2, string command,
        Vector3 point)
    {
        var body2 = entity2 is null ? null : physics.BodyOf(entity2);
        if (Bolt.Physics.PhysicsWorld.OutOfReach(physics.BodyOf(entity1)!, body2, point))
            throw new BlitzRuntimeException($"{command}: the point is too far from the entity");
        return physics;
    }

    /// <summary>The physics of the world, after the checks that need it (see the class).</summary>
    static Bolt.Physics.PhysicsWorld Physics(World world, Entity entity1, Entity? entity2, string command)
    {
        if (entity1 == entity2)
            throw new BlitzRuntimeException($"{command}: an entity cannot be joined to itself");
        var physics = Bolt.Physics.PhysicsWorld.Find(world);
        var body1 = physics?.BodyOf(entity1);
        var body2 = entity2 is null ? null : physics?.BodyOf(entity2);
        if (physics is null || body1 is null || (entity2 is not null && body2 is null))
            throw new BlitzRuntimeException($"{command}: this entity has no body; call EntityBody first");
        if (body1.IsStatic && (body2 is null || body2.IsStatic))
            throw new BlitzRuntimeException($"{command}: two static bodies (mass 0) cannot be joined; the world (0) counts as static");
        return physics;
    }
}

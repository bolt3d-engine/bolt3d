using System.Numerics;
using BepuPhysics;
using BepuPhysics.Collidables;
using BepuPhysics.Constraints;
using Bolt.Scene;

namespace Bolt.Physics;

/// <summary>What a <see cref="Joint"/> holds.</summary>
public enum JointKind
{
    /// <summary>A point of each body held together; they turn freely about it.</summary>
    Ball,

    /// <summary>A hinge about an axis.</summary>
    Hinge,

    /// <summary>The two bodies held as they stood when joined, as if one.</summary>
    Fixed,

    /// <summary>A spring between a point of each body.</summary>
    Spring,
}

/// <summary>A joint between the bodies of two entities, or between one and the world, made by
/// <see cref="PhysicsWorld.CreateBallJoint"/> or <see cref="PhysicsWorld.CreateFixedJoint"/>. Its points are kept in
/// each entity's own space, so they follow a rescale; while either body is out of the simulation (hidden, without size
/// or with a transform that is not finite) the joint holds nothing, and it holds again when both are back.</summary>
public sealed class Joint
{
    internal Joint(JointKind kind, EntityBody body1, EntityBody? body2)
    {
        Kind = kind;
        Entity1 = body1.Entity;
        Entity2 = body2?.Entity;
        Body1 = body1;
        Body2 = body2;
    }

    /// <summary>What the joint holds.</summary>
    public JointKind Kind { get; }

    /// <summary>The first entity joined.</summary>
    public Entity Entity1 { get; }

    /// <summary>The second entity joined; null when the first is joined to the world.</summary>
    public Entity? Entity2 { get; }

    /// <summary>Whether the joint is gone: freed by <see cref="PhysicsWorld.FreeJoint"/>, a body of it freed or
    /// removed, or the physics disposed. A removed joint holds nothing again.</summary>
    public bool Removed { get; internal set; }

    /// <summary>Whether its constraints are in the solver now: both bodies are in the simulation.</summary>
    internal bool Connected { get; set; }

    /// <summary>The body of <see cref="Entity1"/>, followed through <see cref="PhysicsWorld.SetBody"/> again.</summary>
    internal EntityBody Body1 { get; set; }

    /// <summary>The body of <see cref="Entity2"/>, followed as <see cref="Body1"/> is; null for the world.</summary>
    internal EntityBody? Body2 { get; set; }

    /// <summary>The body on the other side of the joint from <paramref name="body"/>: null for the world, and for a
    /// body that is not a side of it.</summary>
    internal EntityBody? Other(EntityBody body) => body == Body1 ? Body2 : body == Body2 ? Body1 : null;

    /// <summary>The world point a ball joint was made at, until <see cref="Resolved"/>.</summary>
    internal Vector3 Point { get; init; }

    /// <summary>Whether <see cref="Anchor1"/>, <see cref="Anchor2"/> and <see cref="Turn"/> are known: from the
    /// entities' transforms at creation, or (when one could not be inverted then, as for an entity of no size) at the
    /// first connection.</summary>
    internal bool Resolved { get; set; }

    /// <summary>Ball: the point in <see cref="Entity1"/>'s own space.</summary>
    internal Vector3 Anchor1 { get; set; }

    /// <summary>Ball: the point in <see cref="Entity2"/>'s own space (the world point for the world). Fixed: the centre
    /// of <see cref="Entity1"/>'s body in <see cref="Entity2"/>'s own space (in the world for the world).</summary>
    internal Vector3 Anchor2 { get; set; }

    /// <summary>Fixed: the rotation of <see cref="Entity1"/> relative to <see cref="Entity2"/> (to the world for the
    /// world) when joined.</summary>
    internal Quaternion Turn { get; set; }

    /// <summary>The joint's constraint in the solver while <see cref="Connected"/>.</summary>
    internal ConstraintHandle Handle { get; set; }
}

/// <summary>The joints of one <see cref="PhysicsWorld"/>, and the shapeless kinematic Bepu body at the world's origin
/// that stands for the world. Bepu side A of each constraint is <see cref="Joint.Body2"/> (or the world body), side B
/// <see cref="Joint.Body1"/>.</summary>
internal sealed class JointSet(PhysicsWorld owner)
{
    /// <summary>The fewest solver substeps per fixed step while the world has a joint (<see cref="PhysicsWorld"/>
    /// keeps Part 1's count when its own settings ask for more, and when no joint exists).</summary>
    internal const int Substeps = 4;

    /// <summary>The spring frequency of every joint constraint (and limit): <c>SpringSettings(Stiffness, 1)</c>, 30 Hz
    /// per substep, so that each period spans at least two substeps (Bepu's guidance). Stiffer than that, a ball joint
    /// to the world carrying a part welded on at 10 times its mass diverged to NaN within 90 steps (240 Hz at 1
    /// substep), and at 100 times it diverged even at 16 or 32 velocity iterations. At 4 substeps and 120 Hz the same
    /// chain holds within 0.019 and 0.64 degrees, a 4-unit bar spun at 360 degrees per second keeps its point within
    /// 0.0002; 8 substeps and 240 Hz hold tighter at a further cost (measured, Task 4).</summary>
    internal const float Stiffness = 30 * Substeps;

    readonly List<Joint> _joints = [];
    BodyHandle? _worldBody;

    /// <summary>The joints not removed.</summary>
    internal int Count => _joints.Count;

    /// <summary>Adds a joint whose bodies have been checked, makes its static sides kinematic (as a moved static),
    /// stores its points from the entities' transforms now, and connects it if both bodies are in the
    /// simulation.</summary>
    internal Joint Add(JointKind kind, EntityBody body1, EntityBody? body2, Vector3 point)
    {
        var simulation = owner.Simulation!;
        if (body2 is null)
            _worldBody ??= simulation.Bodies.Add(BodyDescription.CreateKinematic(RigidPose.Identity,
                default(CollidableDescription), new BodyActivityDescription(owner.SleepThreshold)));
        var joint = new Joint(kind, body1, body2) { Point = point };
        Resolve(joint);
        owner.MakeKinematic(body1);
        if (body2 is not null) owner.MakeKinematic(body2);
        _joints.Add(joint);
        body1.Joints.Add(joint);
        body2?.Joints.Add(joint);
        ConnectWaiting();
        return joint;
    }

    /// <summary>Frees <paramref name="joint"/>: its constraint leaves the solver, it leaves both bodies' lists and is
    /// <see cref="Joint.Removed"/>.</summary>
    internal void Free(Joint joint)
    {
        Detach(joint);
        joint.Body1.Joints.Remove(joint);
        joint.Body2?.Joints.Remove(joint);
        _joints.Remove(joint);
    }

    /// <summary>Whether <paramref name="joint"/> is one of these joints, not removed.</summary>
    internal bool Holds(Joint joint) => !joint.Removed && _joints.Contains(joint);

    /// <summary>The connected joints of <paramref name="body"/> leave the solver (both sides woken first, so a body
    /// let go falls); they connect again in <see cref="ConnectWaiting"/>.</summary>
    internal void Disconnect(EntityBody body)
    {
        foreach (var joint in body.Joints) Disconnect(joint);
    }

    /// <summary>Every joint not removed and not connected whose bodies are both in the simulation: its constraint is
    /// added, from its stored points and the bodies' current transforms and shapes.</summary>
    internal void ConnectWaiting()
    {
        foreach (var joint in _joints)
            if (!joint.Connected && !joint.Body1.Out && joint.Body2 is not { Out: true }) Connect(joint);
    }

    /// <summary><paramref name="body"/> is going: its joints are disconnected and <see cref="Joint.Removed"/>, and
    /// leave the other side's list.</summary>
    internal void Remove(EntityBody body)
    {
        foreach (var joint in body.Joints)
        {
            Detach(joint);
            joint.Other(body)?.Joints.Remove(joint);
            _joints.Remove(joint);
        }
        body.Joints.Clear();
    }

    /// <summary>The entity's body was replaced: the joints of <paramref name="from"/> (disconnected when it was
    /// taken out) now join <paramref name="to"/>, made kinematic if static.</summary>
    internal void Move(EntityBody from, EntityBody to)
    {
        if (from.Joints.Count == 0) return;
        foreach (var joint in from.Joints)
        {
            if (joint.Body1 == from) joint.Body1 = to;
            else joint.Body2 = to;
            to.Joints.Add(joint);
        }
        from.Joints.Clear();
        owner.MakeKinematic(to);
    }

    /// <summary>The physics is disposed: every joint is <see cref="Joint.Removed"/>; their constraints and the world
    /// body go with the simulation.</summary>
    internal void Clear()
    {
        foreach (var joint in _joints)
        {
            (joint.Removed, joint.Connected) = (true, false);
            joint.Body1.Joints.Clear();
            joint.Body2?.Joints.Clear();
        }
        _joints.Clear();
        _worldBody = null;
    }

    /// <summary>Disconnects <paramref name="joint"/> and marks it removed.</summary>
    void Detach(Joint joint)
    {
        Disconnect(joint);
        joint.Removed = true;
    }

    void Disconnect(Joint joint)
    {
        if (!joint.Connected) return;
        var simulation = owner.Simulation!;
        Wake(simulation, joint);
        simulation.Solver.Remove(joint.Handle);
        joint.Connected = false;
    }

    /// <summary>Wakes both sides of <paramref name="joint"/>, which are in the simulation.</summary>
    void Wake(Simulation simulation, Joint joint)
    {
        simulation.Awakener.AwakenBody(joint.Body1.Body);
        simulation.Awakener.AwakenBody(joint.Body2?.Body ?? _worldBody!.Value);
    }

    void Connect(Joint joint)
    {
        if (!joint.Resolved) Resolve(joint);
        if (!joint.Resolved) return;
        var (body1, body2) = (joint.Body1, joint.Body2);
        var spring = new SpringSettings(Stiffness, 1);
        var simulation = owner.Simulation!;
        var a = body2?.Body ?? _worldBody!.Value;
        if (joint.Kind == JointKind.Ball)
        {
            var (offsetA, offsetB) = (Offset(body2, joint.Anchor2), Offset(body1, joint.Anchor1));
            if (!Finite(offsetA) || !Finite(offsetB)) return;
            Wake(simulation, joint);
            joint.Handle = simulation.Solver.Add(a, body1.Body, new BallSocket
            {
                LocalOffsetA = offsetA, LocalOffsetB = offsetB, SpringSettings = spring,
            });
        }
        else
        {
            var offset = Offset(body2, joint.Anchor2);
            if (!Finite(offset)) return;
            Wake(simulation, joint);
            joint.Handle = simulation.Solver.Add(a, body1.Body,
                new Weld { LocalOffset = offset, LocalOrientation = joint.Turn, SpringSettings = spring });
        }
        joint.Connected = true;
    }

    /// <summary>Stores the joint's points from the entities' transforms now: a ball joint's point in each entity's
    /// space, a fixed joint's first centre in the second entity's space and their relative rotation. Left unresolved
    /// while a transform cannot be inverted or gives a value that is not finite.</summary>
    static void Resolve(Joint joint)
    {
        var (m1, q1, w1) = Frame(joint.Body1);
        var (m2, q2, _) = Frame(joint.Body2);
        if (!Matrix4x4.Invert(m1, out var inverse1) || !Matrix4x4.Invert(m2, out var inverse2)) return;
        if (joint.Kind == JointKind.Ball)
        {
            (joint.Anchor1, joint.Anchor2) = (Vector3.Transform(joint.Point, inverse1), Vector3.Transform(joint.Point, inverse2));
            joint.Resolved = Finite(joint.Anchor1) && Finite(joint.Anchor2);
        }
        else
        {
            (joint.Anchor2, joint.Turn) = (Vector3.Transform(w1, inverse2), Quaternion.Conjugate(q2) * q1);
            joint.Resolved = Finite(joint.Anchor2) && float.IsFinite(joint.Turn.X) && float.IsFinite(joint.Turn.Y)
                             && float.IsFinite(joint.Turn.Z) && float.IsFinite(joint.Turn.W);
        }
    }

    /// <summary>The world matrix, rotation and body centre in the world of a side; identity and the origin for the
    /// world.</summary>
    static (Matrix4x4 M, Quaternion Q, Vector3 W) Frame(EntityBody? body)
    {
        if (body is null) return (Matrix4x4.Identity, Quaternion.Identity, Vector3.Zero);
        var pose = BodySync.PoseOf(body.Entity, body.Centre);
        return (body.Entity.WorldMatrix, pose.Orientation, pose.Position);
    }

    /// <summary>The offset from a side's body centre, in the body's local space, of <paramref name="stored"/> (a point
    /// in the side's entity space; a world point for the world), from the entity's transform now.</summary>
    static Vector3 Offset(EntityBody? body, Vector3 stored)
    {
        if (body is null) return stored;
        var (m, q, w) = Frame(body);
        return Vector3.Transform(Vector3.Transform(stored, m) - w, Quaternion.Conjugate(q));
    }

    static bool Finite(Vector3 v) => float.IsFinite(v.X) && float.IsFinite(v.Y) && float.IsFinite(v.Z);
}

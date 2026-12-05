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
/// <see cref="PhysicsWorld.CreateBallJoint"/>, <see cref="PhysicsWorld.CreateHingeJoint"/>,
/// <see cref="PhysicsWorld.CreateFixedJoint"/> or <see cref="PhysicsWorld.CreateSpringJoint"/>. Its points are kept in
/// each entity's own space, so they follow a rescale; while either body is out of the simulation (hidden, without size
/// or with a transform that is not finite) the joint holds nothing, and it holds again when both are back.</summary>
public sealed class Joint
{
    readonly JointSet _set;

    internal Joint(JointSet set, JointKind kind, EntityBody body1, EntityBody? body2)
    {
        _set = set;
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

    /// <summary>A hinge's limits in degrees, counted from where the joint was made (see <see cref="SetLimits"/>); null
    /// until set, and for every other joint.</summary>
    public (float Min, float Max)? Limits { get; private set; }

    /// <summary>Limits a hinge's turn to <paramref name="minDegrees"/> .. <paramref name="maxDegrees"/>, counted from
    /// where the joint was made, right-handed about its axis as given (the turn of <see cref="Entity1"/> relative to
    /// <see cref="Entity2"/> or the world), so a body made outside them is pushed inside. Set again, they replace the
    /// limits it had. On a joint waiting for a body to return they are kept and hold when it connects.</summary>
    /// <exception cref="InvalidOperationException">The joint is not a hinge, or was removed.</exception>
    /// <exception cref="ArgumentOutOfRangeException">An angle is not finite or outside -180 .. 180, or
    /// <paramref name="minDegrees"/> is above <paramref name="maxDegrees"/>.</exception>
    public void SetLimits(float minDegrees, float maxDegrees)
    {
        if (Kind != JointKind.Hinge) throw new InvalidOperationException("only a hinge joint has limits");
        if (Removed) throw new InvalidOperationException("the joint was removed with one of its bodies");
        if (!float.IsFinite(minDegrees) || minDegrees < -180 || minDegrees > 180)
            throw new ArgumentOutOfRangeException(nameof(minDegrees), "The angle must be finite and from -180 to 180.");
        if (!float.IsFinite(maxDegrees) || maxDegrees < -180 || maxDegrees > 180)
            throw new ArgumentOutOfRangeException(nameof(maxDegrees), "The angle must be finite and from -180 to 180.");
        if (minDegrees > maxDegrees)
            throw new ArgumentOutOfRangeException(nameof(minDegrees), "The least angle must not be above the greatest.");
        Limits = (minDegrees, maxDegrees);
        _set.ApplyLimits(this);
    }

    /// <summary>A hinge's turn in degrees (-180 .. 180) since the joint was made: <see cref="Entity1"/>'s relative to
    /// <see cref="Entity2"/> (or the world), right-handed about the axis as given, measured as Bepu's twist limit
    /// measures it, from the entities' current poses. 0 for other joints and before the joint's frames are
    /// known.</summary>
    internal float Angle => Kind == JointKind.Hinge && Resolved ? JointSet.TwistDegrees(this) : 0;

    /// <summary>Whether its constraints are in the solver now: both bodies are in the simulation.</summary>
    internal bool Connected { get; set; }

    /// <summary>The body of <see cref="Entity1"/>, followed through <see cref="PhysicsWorld.SetBody"/> again.</summary>
    internal EntityBody Body1 { get; set; }

    /// <summary>The body of <see cref="Entity2"/>, followed as <see cref="Body1"/> is; null for the world.</summary>
    internal EntityBody? Body2 { get; set; }

    /// <summary>The body on the other side of the joint from <paramref name="body"/>: null for the world, and for a
    /// body that is not a side of it.</summary>
    internal EntityBody? Other(EntityBody body) => body == Body1 ? Body2 : body == Body2 ? Body1 : null;

    /// <summary>The world point a ball joint or hinge was made at, until <see cref="Resolved"/>.</summary>
    internal Vector3 Point { get; init; }

    /// <summary>A hinge's unit axis in the world as given, until <see cref="Resolved"/>.</summary>
    internal Vector3 Axis { get; init; }

    /// <summary>A spring's rest length, between the bodies' centres (the world's origin for the world).</summary>
    internal float Length { get; init; }

    /// <summary>A spring's frequency in oscillations per second, as given.</summary>
    internal float Frequency { get; init; }

    /// <summary>A spring's damping ratio.</summary>
    internal float Damping { get; init; }

    /// <summary>Whether <see cref="Anchor1"/>, <see cref="Anchor2"/>, <see cref="Turn"/> and a hinge's axes and bases
    /// are known: from the entities' transforms at creation, or (when one could not be inverted then, as for an entity
    /// of no size) at the first connection.</summary>
    internal bool Resolved { get; set; }

    /// <summary>Ball and hinge: the point in <see cref="Entity1"/>'s own space. Fixed: <see cref="Entity1"/>'s origin
    /// (0,0,0).</summary>
    internal Vector3 Anchor1 { get; set; }

    /// <summary>Ball and hinge: the point in <see cref="Entity2"/>'s own space (the world point for the world). Fixed:
    /// <see cref="Entity1"/>'s origin in <see cref="Entity2"/>'s own space when joined (in the world for the world).
    /// With <see cref="Turn"/> it is the relative pose of the two entities, which does not depend on either body's
    /// centre: a body whose centre changes (another shape, a rebuild) is welded where its entity was.</summary>
    internal Vector3 Anchor2 { get; set; }

    /// <summary>Fixed: the rotation of <see cref="Entity1"/> relative to <see cref="Entity2"/> (to the world for the
    /// world) when joined.</summary>
    internal Quaternion Turn { get; set; }

    /// <summary>Hinge: the axis in the rotation frame of <see cref="Entity1"/>'s body when joined.</summary>
    internal Vector3 Axis1 { get; set; }

    /// <summary>Hinge: the axis in the rotation frame of <see cref="Entity2"/>'s body when joined (the world axis for
    /// the world).</summary>
    internal Vector3 Axis2 { get; set; }

    /// <summary>Hinge: the twist basis of <see cref="Entity1"/>'s side, <c>Conjugate(Q) * Z(axis)</c>, where Q was the
    /// body's rotation when joined and Z(axis) turns +Z onto the axis.</summary>
    internal Quaternion Basis1 { get; set; }

    /// <summary>Hinge: the twist basis of <see cref="Entity2"/>'s side (<c>Z(axis)</c> for the world).</summary>
    internal Quaternion Basis2 { get; set; }

    /// <summary>The joint's constraint in the solver while <see cref="Connected"/>.</summary>
    internal ConstraintHandle Handle { get; set; }

    /// <summary>A hinge's twist limit in the solver while <see cref="Connected"/> with <see cref="Limits"/>
    /// set.</summary>
    internal ConstraintHandle? LimitHandle { get; set; }
}

/// <summary>The joints of one <see cref="PhysicsWorld"/>, and the shapeless kinematic Bepu body at the world's origin
/// that stands for the world. Bepu side A of each constraint is <see cref="Joint.Body2"/> (or the world body), side B
/// <see cref="Joint.Body1"/>.</summary>
internal sealed class JointSet(PhysicsWorld owner)
{
    /// <summary>The fewest solver substeps per fixed step while the world has a joint (<see cref="PhysicsWorld"/>
    /// keeps Part 1's count when its own settings ask for more, and when no joint exists).</summary>
    internal const int Substeps = 4;

    /// <summary>The spring frequency of every ball, hinge and fixed joint and of a hinge's limits:
    /// <c>SpringSettings(Stiffness, 1)</c>, 30 Hz per substep, so that each period spans at least two substeps (Bepu's
    /// guidance); a spring joint is handed to the solver at most at this frequency. Stiffer than that, a ball joint
    /// to the world carrying a part welded on at 10 times its mass diverged to NaN within 90 steps (240 Hz at 1
    /// substep), and at 100 times it diverged even at 16 or 32 velocity iterations. At 4 substeps and 120 Hz the same
    /// chain holds within 0.018 and 0.64 degrees, a 4-unit bar spun at 360 degrees per second keeps its point within
    /// 0.0002; 8 substeps and 240 Hz hold tighter at a further cost (measured, Task 4).</summary>
    internal const float Stiffness = 30 * Substeps;

    /// <summary>The least frequency a spring joint is handed to the solver at: a spring asked for less is given this.
    /// At 1e-20 and below a body became NaN at the first step (1e-15 was still finite).</summary>
    internal const float MinSpringFrequency = 0.001f;

    /// <summary>The farthest a ball joint's or hinge's point may be from the centre of either body it joins, and the
    /// longest a spring joint may be: a ball joint 300000 from a unit cube went NaN within 120 updates (100000 held),
    /// and a spring of length 1e30 flung its body to 1e32.</summary>
    internal const float MaxReach = 100000;

    readonly List<Joint> _joints = [];
    BodyHandle? _worldBody;

    /// <summary>The joints not removed.</summary>
    internal int Count => _joints.Count;

    /// <summary>Adds a new joint of this set between bodies that have been checked, makes its static sides kinematic
    /// (as a moved static), stores its points from the entities' transforms now, and connects it if both bodies are in
    /// the simulation.</summary>
    internal Joint Add(Joint joint)
    {
        var (body1, body2) = (joint.Body1, joint.Body2);
        var simulation = owner.Simulation!;
        if (body2 is null)
            _worldBody ??= simulation.Bodies.Add(BodyDescription.CreateKinematic(RigidPose.Identity,
                default(CollidableDescription), new BodyActivityDescription(owner.SleepThreshold)));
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
        if (joint.LimitHandle is { } limit) simulation.Solver.Remove(limit);
        simulation.Solver.Remove(joint.Handle);
        (joint.LimitHandle, joint.Connected) = (null, false);
    }

    /// <summary>A hinge's <see cref="Joint.Limits"/> were set: a connected hinge's twist limit is replaced, or added
    /// when it had none; a waiting one gets it when it connects.</summary>
    internal void ApplyLimits(Joint joint)
    {
        if (!joint.Connected) return;
        var simulation = owner.Simulation!;
        var limit = TwistLimit(joint);
        Wake(simulation, joint);
        if (joint.LimitHandle is { } handle) simulation.Solver.ApplyDescription(handle, limit);
        else joint.LimitHandle = simulation.Solver.Add(joint.Body2?.Body ?? _worldBody!.Value, joint.Body1.Body, limit);
    }

    /// <summary>The twist limit of a hinge with <see cref="Joint.Limits"/>, between its stored bases.</summary>
    static TwistLimit TwistLimit(Joint joint) => new()
    {
        LocalBasisA = joint.Basis2, LocalBasisB = joint.Basis1,
        MinimumAngle = joint.Limits!.Value.Min * (MathF.PI / 180), MaximumAngle = joint.Limits.Value.Max * (MathF.PI / 180),
        SpringSettings = new SpringSettings(Stiffness, 1),
    };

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
        if (joint.Kind is JointKind.Ball or JointKind.Hinge)
        {
            var (offsetA, offsetB) = (Offset(body2, joint.Anchor2), Offset(body1, joint.Anchor1));
            if (!Finite(offsetA) || !Finite(offsetB)) return;
            Wake(simulation, joint);
            joint.Handle = joint.Kind == JointKind.Ball
                ? simulation.Solver.Add(a, body1.Body, new BallSocket
                {
                    LocalOffsetA = offsetA, LocalOffsetB = offsetB, SpringSettings = spring,
                })
                : simulation.Solver.Add(a, body1.Body, new Hinge
                {
                    LocalOffsetA = offsetA, LocalHingeAxisA = joint.Axis2,
                    LocalOffsetB = offsetB, LocalHingeAxisB = joint.Axis1, SpringSettings = spring,
                });
            if (joint.Limits is not null) joint.LimitHandle = simulation.Solver.Add(a, body1.Body, TwistLimit(joint));
        }
        else if (joint.Kind == JointKind.Spring)
        {
            // centre to centre; the world body stands at the origin
            Wake(simulation, joint);
            joint.Handle = simulation.Solver.Add(a, body1.Body, new DistanceServo(Vector3.Zero, Vector3.Zero,
                joint.Length, new SpringSettings(Math.Clamp(joint.Frequency, MinSpringFrequency, Stiffness), joint.Damping),
                ServoSettings.Default));
        }
        else
        {
            // body 1's centre in body 2's local space (the world's for the world), from the entities' stored relative
            // pose and both bodies' current centres
            var offset = Offset(body2, joint.Anchor2) - Vector3.Transform(Offset(body1, joint.Anchor1), joint.Turn);
            if (!Finite(offset)) return;
            Wake(simulation, joint);
            joint.Handle = simulation.Solver.Add(a, body1.Body,
                new Weld { LocalOffset = offset, LocalOrientation = joint.Turn, SpringSettings = spring });
        }
        joint.Connected = true;
    }

    /// <summary>Stores the joint's points from the entities' transforms now: a ball joint's or hinge's point in each
    /// entity's space, a hinge's axis in each body's rotation frame and its twist bases, a fixed joint's first
    /// entity's origin in the second entity's space and their relative rotation (a spring stores nothing). Left
    /// unresolved while a transform cannot be inverted or gives a value that is not finite.</summary>
    static void Resolve(Joint joint)
    {
        if (joint.Kind == JointKind.Spring)
        {
            joint.Resolved = true;
            return;
        }
        var (m1, q1, _) = Frame(joint.Body1);
        var (m2, q2, _) = Frame(joint.Body2);
        if (!Matrix4x4.Invert(m1, out var inverse1) || !Matrix4x4.Invert(m2, out var inverse2)) return;
        if (joint.Kind is JointKind.Ball or JointKind.Hinge)
        {
            (joint.Anchor1, joint.Anchor2) = (Vector3.Transform(joint.Point, inverse1), Vector3.Transform(joint.Point, inverse2));
            joint.Resolved = Finite(joint.Anchor1) && Finite(joint.Anchor2);
            if (joint.Kind == JointKind.Ball) return;
            var (c1, c2, z) = (Quaternion.Conjugate(q1), Quaternion.Conjugate(q2), OntoZ(joint.Axis));
            (joint.Axis1, joint.Axis2) = (Vector3.Transform(joint.Axis, c1), Vector3.Transform(joint.Axis, c2));
            (joint.Basis1, joint.Basis2) = (c1 * z, c2 * z);
            joint.Resolved &= Finite(joint.Axis1) && Finite(joint.Axis2) && Finite(joint.Basis1) && Finite(joint.Basis2);
        }
        else
        {
            (joint.Anchor1, joint.Anchor2) = (Vector3.Zero, Vector3.Transform(m1.Translation, inverse2));
            joint.Turn = Quaternion.Conjugate(q2) * q1;
            joint.Resolved = Finite(joint.Anchor2) && Finite(joint.Turn);
        }
    }

    /// <summary>The rotation that turns +Z onto the unit vector <paramref name="axis"/> by the shortest way: the identity
    /// for +Z, a half turn about X for -Z.</summary>
    static Quaternion OntoZ(Vector3 axis)
    {
        var dot = axis.Z;
        if (dot < -0.9999999f) return new Quaternion(1, 0, 0, 0);
        var cross = Vector3.Cross(Vector3.UnitZ, axis);
        return Quaternion.Normalize(new Quaternion(cross, 1 + dot));
    }

    /// <summary>The rotation that turns the unit vector <paramref name="from"/> onto the unit vector
    /// <paramref name="to"/> by the shortest way (a half turn about some perpendicular when they are opposite).</summary>
    static Quaternion Between(Vector3 from, Vector3 to)
    {
        var dot = Vector3.Dot(from, to);
        if (dot < -0.9999999f)
        {
            var perpendicular = Vector3.Cross(MathF.Abs(from.X) < 0.9f ? Vector3.UnitX : Vector3.UnitY, from);
            return new Quaternion(Vector3.Normalize(perpendicular), 0);
        }
        return Quaternion.Normalize(new Quaternion(Vector3.Cross(from, to), 1 + dot));
    }

    /// <summary>A resolved hinge's twist in degrees from the entities' current poses, as Bepu's twist limit measures
    /// it: side B's basis is turned so that its Z meets side A's, and its X is measured against A's X (0 degrees) and Y
    /// (90 degrees). Side A is <see cref="Joint.Entity2"/> or the world, side B <see cref="Joint.Entity1"/>.</summary>
    internal static float TwistDegrees(Joint joint)
    {
        var basisA = Frame(joint.Body2).Q * joint.Basis2;
        var basisB = Frame(joint.Body1).Q * joint.Basis1;
        var zA = Vector3.Transform(Vector3.UnitZ, basisA);
        var zB = Vector3.Transform(Vector3.UnitZ, basisB);
        var x = Vector3.Transform(Vector3.UnitX, Between(zB, zA) * basisB);
        var angle = MathF.Atan2(Vector3.Dot(x, Vector3.Transform(Vector3.UnitY, basisA)),
            Vector3.Dot(x, Vector3.Transform(Vector3.UnitX, basisA)));
        return angle * (180 / MathF.PI);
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

    static bool Finite(Quaternion q) => float.IsFinite(q.X) && float.IsFinite(q.Y) && float.IsFinite(q.Z) && float.IsFinite(q.W);
}

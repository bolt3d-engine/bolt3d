using System.Numerics;
using BepuPhysics;
using BepuPhysics.Collidables;
using Bolt.Scene;

namespace Bolt.Physics;

/// <summary>The shape of a body, as <see cref="PhysicsWorld.SetBody"/> takes it.</summary>
public enum BodyShape
{
    /// <summary>A sphere for a model made by <see cref="World.CreateSphere"/>; a box for one made by
    /// <see cref="World.CreateCube"/> whose vertices and triangles were not edited since; for any other static mesh
    /// model with triangles, its own triangles (<see cref="Polygons"/>); for a terrain, its grid (<see cref="Polygons"/>,
    /// static only); otherwise a box.</summary>
    Auto = 0,

    /// <summary>A sphere around the largest extent.</summary>
    Sphere = 1,

    /// <summary>The model's own triangles, solid on the side Blitz draws each one; static only (mass 0). The vertex
    /// positions are those stored in the surfaces when the shape is built (a skinned or animated model gives its bind
    /// pose); later mesh edits are taken when the shape is next rebuilt. For a terrain, every cell of its grid as two
    /// triangles (those Bolt draws), solid from above in its own space, rebuilt at the next update after a height
    /// changes.</summary>
    Polygons = 2,

    /// <summary>A box of the entity's extents.</summary>
    Box = 3,

    /// <summary>A capsule standing along the entity's Y axis.</summary>
    Capsule = 4,

    /// <summary>The convex hull of the model's vertices, used by a triangle or not, at any mass: of at most
    /// <see cref="ShapeBuilder.MaxHullPoints"/> of them, each a corner of the full hull, chosen the same way every run.
    /// Its centre is the hull's centre of mass. The vertex positions are those stored when the shape is built, as for
    /// <see cref="Polygons"/>. For a terrain, the hull of its grid points, the shape a moving terrain can have.</summary>
    Hull = 5,
}

/// <summary>The rigid body of one entity in a <see cref="PhysicsWorld"/>, made by <see cref="PhysicsWorld.SetBody"/>.
/// Its size follows the entity's world scale: the shape is rebuilt at the next update after the scale changes.</summary>
public sealed class EntityBody
{
    internal EntityBody(PhysicsWorld owner, Entity entity, float mass, BodyShape requested, Vector3 centre)
    {
        _owner = owner;
        Entity = entity;
        Mass = mass;
        Requested = requested;
        Centre = centre;
    }

    readonly PhysicsWorld _owner;
    float _friction = 0.5f;
    float _bounce;

    /// <summary>The physics the body belongs to.</summary>
    internal PhysicsWorld Owner => _owner;

    /// <summary>The joints of the body not removed, as either side.</summary>
    internal List<Joint> Joints { get; } = [];

    /// <summary>The entity the body moves.</summary>
    public Entity Entity { get; }

    /// <summary>The mass; 0 for a static body.</summary>
    public float Mass { get; }

    /// <summary>Whether the body never moves (mass 0).</summary>
    public bool IsStatic => Mass == 0;

    /// <summary>The shape actually used, never <see cref="BodyShape.Auto"/>.</summary>
    public BodyShape Shape { get; internal set; }

    /// <summary>The size in the world used: a box's extents; a sphere's diameter on every axis; a capsule's diameter,
    /// total height and diameter; for polygons and hulls, the extents of the mesh's box (0 on an axis where it is
    /// flat).</summary>
    public Vector3 Size { get; internal set; }

    /// <summary>The shape asked for, measured again when the scale changes.</summary>
    internal BodyShape Requested { get; }

    /// <summary>The centre of the shape in the entity's own space (before its scale), which need not be its
    /// origin; set again when the shape is rebuilt.</summary>
    internal Vector3 Centre { get; set; }

    /// <summary>The shape in the simulation's shape set.</summary>
    internal TypedIndex ShapeIndex { get; set; }

    /// <summary>The number of triangles in the Bepu mesh of a <see cref="BodyShape.Polygons"/> body (0 for other
    /// shapes).</summary>
    internal int TriangleCount { get; set; }

    /// <summary>The number of points given to Bepu for the hull of a <see cref="BodyShape.Hull"/> body, at most
    /// <see cref="ShapeBuilder.MaxHullPoints"/> (0 for other shapes).</summary>
    internal int HullPointCount { get; set; }

    /// <summary>The version of the source the shape was built from: a terrain's height changes at the build (0 for
    /// other shapes).</summary>
    internal int SourceVersion { get; set; }

    /// <summary>The shape's inertia at <see cref="Mass"/> (default for a static body), for putting the body back.</summary>
    internal BodyInertia Inertia { get; set; }

    /// <summary>The entity's world scale the shape was built for.</summary>
    internal Vector3 Scale { get; set; }

    /// <summary>The last world scale the shape could not be rebuilt for, with <see cref="FailedVersion"/> the key of
    /// the failure: while the entity keeps that scale and the source that version the body stays out and the rebuild is
    /// not tried again. Null when none failed since the body was last rebuilt or put back in.</summary>
    internal Vector3? FailedScale { get; set; }

    /// <summary>The version of the source (<see cref="ShapeBuilder.SourceVersionOf"/>) at the rebuild that failed at
    /// <see cref="FailedScale"/>: a terrain whose heights change again is tried again at the same scale.</summary>
    internal int FailedVersion { get; set; }

    /// <summary>How many times rebuilding the shape for a new scale has failed, for tests.</summary>
    internal int FailedRebuilds { get; set; }

    /// <summary>The entity's world matrix as physics last wrote it (dynamic) or saw it (static); a different one at
    /// the next update means the program moved, turned or scaled the entity.</summary>
    internal Matrix4x4 Seen { get; set; }

    /// <summary>Out of the simulation while the entity or an ancestor is hidden, while the entity has no size (scaled
    /// to 0 on an axis), or while its world transform is not finite: no Bepu body or static exists.</summary>
    internal bool Out { get; set; }

    /// <summary>A static body that has moved at least once: it is a Bepu kinematic body (<see cref="Body"/>), not a
    /// Bepu static.</summary>
    internal bool Kinematic { get; set; }

    /// <summary>Where a moving static is to be at the end of this update; it moves there at a velocity set for this
    /// update only.</summary>
    internal RigidPose? Target { get; set; }

    /// <summary>The Bepu body of a dynamic body, or of a static one that has moved (<see cref="Kinematic"/>).</summary>
    internal BodyHandle Body { get; set; }

    /// <summary>The Bepu static of a static body.</summary>
    internal StaticHandle Static { get; set; }

    /// <summary>The entity's number of ancestors at the last write-back, which goes parents first.</summary>
    internal int Depth { get; set; }

    /// <summary>The force and the torque about the centre of mass that <see cref="Force"/> has collected for the next
    /// update.</summary>
    internal Vector3 PendingForce { get; set; }

    /// <inheritdoc cref="PendingForce"/>
    internal Vector3 PendingTorque { get; set; }

    /// <summary>How much the surface grips: 0 slides freely, 1 grips firmly (more is allowed). Where two bodies
    /// touch, the friction used is the geometric mean of the two. Default 0.5; also set on a static body.</summary>
    /// <exception cref="ArgumentOutOfRangeException">Negative or not finite.</exception>
    public float Friction
    {
        get => _friction;
        set
        {
            if (!float.IsFinite(value) || value < 0)
                throw new ArgumentOutOfRangeException(nameof(value), "Friction must be finite and 0 or more.");
            _friction = value;
        }
    }

    /// <summary>How much of its closing speed a contact gives back: 0 does not bounce, 1 bounces fully. Where two
    /// bodies touch, the larger of the two is used; a contact closing slower than 1 unit per second (gravity / 9.81
    /// under gravity stronger than 9.81) never bounces, so that things come to rest. Default 0; also set on a static body. Kept
    /// while the body is out of the simulation.</summary>
    /// <exception cref="ArgumentOutOfRangeException">Below 0, above 1, or not finite.</exception>
    public float Bounce
    {
        get => _bounce;
        set
        {
            if (!(value >= 0 && value <= 1))
                throw new ArgumentOutOfRangeException(nameof(value), "Bounce must be between 0 and 1.");
            _bounce = value;
        }
    }

    /// <summary>The linear velocity of the centre of mass, in units per second. Setting it wakes the body. Zero for a
    /// static body and for one out of the simulation (hidden, without size, or with a transform that is not finite),
    /// where setting it does nothing lasting: a body that returns starts at rest.</summary>
    /// <exception cref="InvalidOperationException">Set on a static body.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Set to a value that is not finite.</exception>
    public Vector3 Velocity
    {
        get => _owner.Reference(this) is { } body ? body.Velocity.Linear : Vector3.Zero;
        set
        {
            RequireDynamic("a static body cannot be given velocity");
            RequireFinite(value);
            if (_owner.Reference(this) is not { } body) return;
            body.Awake = true;
            body.Velocity.Linear = value;
        }
    }

    /// <summary>The angular velocity as (pitch, yaw, roll) in degrees per second: the entity turns as
    /// <c>TurnEntity</c> with these values (times the time) would turn it, about the world's axes. Setting it wakes
    /// the body. Zero for a static body and one out of the simulation. Rules as for <see cref="Velocity"/>.</summary>
    /// <exception cref="InvalidOperationException">Set on a static body.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Set to a value that is not finite.</exception>
    public Vector3 Spin
    {
        get => _owner.Reference(this) is { } body ? FromAngular(body.Velocity.Angular) : Vector3.Zero;
        set
        {
            RequireDynamic("a static body cannot be given velocity");
            RequireFinite(value);
            if (_owner.Reference(this) is not { } body) return;
            body.Awake = true;
            body.Velocity.Angular = ToAngular(value);
        }
    }

    /// <summary>Whether the body has fallen asleep: it rests and costs no step time until something touches it or the
    /// program moves, pushes or wakes it. False for a static body and for one out of the simulation.</summary>
    public bool Asleep => _owner.IsAsleep(this);

    /// <summary>Wakes the body (and what it rests on or against). Does nothing for a static body or one out of the
    /// simulation.</summary>
    public void Wake()
    {
        if (!IsStatic && _owner.Reference(this) is { } body) body.Awake = true;
    }

    /// <summary>Changes the velocity at once by <paramref name="impulse"/> divided by the mass, and wakes the body.
    /// With <paramref name="worldPoint"/> (a world position) the impulse acts there, off the centre of mass, and so
    /// also turns the body; without it, it acts at the centre of mass.</summary>
    /// <exception cref="InvalidOperationException">The body is static.</exception>
    /// <exception cref="ArgumentOutOfRangeException">A component is not finite.</exception>
    public void Push(Vector3 impulse, Vector3? worldPoint = null)
    {
        RequireDynamic("a static body cannot be pushed");
        RequireFinite(impulse);
        if (worldPoint is { } given) RequireFinite(given);
        if (_owner.Reference(this) is not { } body) return;
        body.Awake = true;
        body.ApplyImpulse(impulse, LeverArm(worldPoint, body));
    }

    /// <summary>A force that acts during the next update only, for the time the update simulates: each of its steps gets
    /// the impulse force x the step's time, so it gives force x (elapsed / Rate) in all unless the update reaches its
    /// limit of 10 steps, which simulates less (as gravity does). Calls before the same update add up; the sum is dropped
    /// after the update, whether or not it stepped. With <paramref name="worldPoint"/> it acts there, off the centre
    /// of mass, and so also turns the body. Wakes the body.</summary>
    /// <exception cref="InvalidOperationException">The body is static.</exception>
    /// <exception cref="ArgumentOutOfRangeException">A component is not finite.</exception>
    public void Force(Vector3 force, Vector3? worldPoint = null)
    {
        RequireDynamic("a static body cannot be pushed");
        RequireFinite(force);
        if (worldPoint is { } given) RequireFinite(given);
        if (_owner.Reference(this) is not { } body) return;
        body.Awake = true;
        PendingForce += force;
        PendingTorque += Vector3.Cross(LeverArm(worldPoint, body), force);
    }

    /// <summary>Changes the spin at once by an angular impulse: its components turn the body the way the matching
    /// components of <see cref="Spin"/> do (pitch, yaw, roll), the spin changing by the impulse divided by the
    /// body's inertia. Wakes the body.</summary>
    /// <exception cref="InvalidOperationException">The body is static.</exception>
    /// <exception cref="ArgumentOutOfRangeException">A component is not finite.</exception>
    public void Twist(Vector3 impulse)
    {
        RequireDynamic("a static body cannot be pushed");
        RequireFinite(impulse);
        if (_owner.Reference(this) is not { } body) return;
        body.Awake = true;
        body.ApplyAngularImpulse(new Vector3(impulse.X, -impulse.Y, impulse.Z));
    }

    /// <summary>The lever arm of a world point from the centre of mass (zero when there is none).</summary>
    static Vector3 LeverArm(Vector3? worldPoint, BepuPhysics.BodyReference body) =>
        worldPoint is { } p ? p - body.Pose.Position : Vector3.Zero;

    /// <summary>The world angular velocity (radians per second) for a (pitch, yaw, roll) spin in degrees per second.
    /// Bolt's rotations are the conjugates of <see cref="System.Numerics.Quaternion"/>'s, so yaw turns about -Y;
    /// pitch and roll about +X and +Z.</summary>
    internal static Vector3 ToAngular(Vector3 spin) => new Vector3(spin.X, -spin.Y, spin.Z) * (MathF.PI / 180);

    /// <summary>The (pitch, yaw, roll) spin in degrees per second of a world angular velocity.</summary>
    internal static Vector3 FromAngular(Vector3 angular) => new Vector3(angular.X, -angular.Y, angular.Z) * (180 / MathF.PI);

    void RequireDynamic(string message)
    {
        if (IsStatic) throw new InvalidOperationException(message);
    }

    static void RequireFinite(Vector3 v, [System.Runtime.CompilerServices.CallerArgumentExpression(nameof(v))] string? name = null)
    {
        if (!float.IsFinite(v.X) || !float.IsFinite(v.Y) || !float.IsFinite(v.Z))
            throw new ArgumentOutOfRangeException(name, "Every component must be finite.");
    }
}

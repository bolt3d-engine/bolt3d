using System.Numerics;
using System.Runtime.CompilerServices;
using BepuPhysics;
using BepuUtilities.Memory;
using Bolt.Scene;
using BepuMesh = BepuPhysics.Collidables.Mesh;

namespace Bolt.Physics;

/// <summary>
/// The rigid-body physics of one <see cref="World"/>. It steps on <see cref="World.Updated"/>, in fixed steps and
/// without reading a clock, so the same program gives the same numbers every run.
/// </summary>
public sealed class PhysicsWorld : IDisposable
{
    static readonly ConditionalWeakTable<World, PhysicsWorld> Worlds = new();

    readonly World _world;
    readonly Dictionary<Entity, EntityBody> _bodies = [];
    readonly StepState _state = new();
    readonly JointSet _joints;
    Vector3 _gravity;
    float _rate = 60;
    bool _disposed;

    // made with the first body; one thread, no dispatcher, so every run gives the same numbers
    BufferPool? _pool;
    Simulation? _simulation;
    Contacts? _contacts;
    float _smallestDynamicSize;
    float _appliedSleepThreshold = -1;
    Vector3 _appliedGravity;
    readonly List<EntityBody> _writeOrder = [];   // the dynamic bodies, parents before children
    bool _writeOrderStale = true;

    PhysicsWorld(World world)
    {
        _world = world;
        _joints = new JointSet(this);
        world.Updated += OnUpdated;
        world.EntityFreeing += OnEntityFreeing;
    }

    /// <summary>The physics of <paramref name="world"/>, made and attached on the first call.</summary>
    public static PhysicsWorld For(World world)
    {
        ArgumentNullException.ThrowIfNull(world);
        if (Worlds.TryGetValue(world, out var existing)) return existing;
        var made = new PhysicsWorld(world);
        Worlds.Add(world, made);
        return made;
    }

    /// <summary>The physics of <paramref name="world"/>, or null if never made or disposed.</summary>
    public static PhysicsWorld? Find(World world)
    {
        ArgumentNullException.ThrowIfNull(world);
        return Worlds.TryGetValue(world, out var found) ? found : null;
    }

    /// <summary>Gravity, in world units per second squared. Zero until set.</summary>
    /// <exception cref="ArgumentOutOfRangeException">A component is not finite.</exception>
    public Vector3 Gravity
    {
        get => _gravity;
        set
        {
            if (!float.IsFinite(value.X) || !float.IsFinite(value.Y) || !float.IsFinite(value.Z))
                throw new ArgumentOutOfRangeException(nameof(value), "Gravity must be finite.");
            _gravity = value;
        }
    }

    /// <summary>How many <c>UpdateWorld</c> time units make one second of simulated time. Default 60.</summary>
    /// <exception cref="ArgumentOutOfRangeException">Not finite, or zero or less.</exception>
    public float Rate
    {
        get => _rate;
        set
        {
            if (!float.IsFinite(value) || value <= 0)
                throw new ArgumentOutOfRangeException(nameof(value), "Rate must be finite and greater than zero.");
            _rate = value;
        }
    }

    /// <summary>The number of bodies in the simulation.</summary>
    public int BodyCount => _bodies.Count;

    /// <summary>The total number of fixed steps taken so far.</summary>
    public int StepsTaken { get; private set; }

    /// <summary>
    /// Gives <paramref name="entity"/> a body, replacing the one it had (whose friction and bounce it keeps, and whose
    /// velocity and spin it keeps when both are dynamic). Its size comes from the entity's own geometry
    /// (see <see cref="BodyShape"/>) times its world scale, its pose from the entity's world transform; a body of mass
    /// 0 is static and moves only where the program puts it. After every <see cref="World.Update"/> the entity of a
    /// dynamic body is moved to its body's pose. What the program does to the entity between updates is taken at the
    /// start of the next one: moving or turning it teleports a dynamic body (velocity kept) and moves a static one with
    /// the velocity of the move (or, faster than 100000 units per second, puts it there without pushing), scaling it
    /// rebuilds the shape (mass and velocity kept), and hiding it (or an ancestor), scaling it to no size or giving it a
    /// transform that is not finite takes the body out until that is undone, when it returns at rest where the entity
    /// is. A dynamic body never collides with the bodies of its entity's descendants. A terrain's grid body is rebuilt
    /// at the next update after its heights change. The joints of the body replaced are kept and join the new one (a
    /// static one as a kinematic body). A refused body changes nothing: the entity keeps the body it had.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="mass"/> is negative or not finite.</exception>
    /// <exception cref="ArgumentException"><paramref name="entity"/> belongs to another world.</exception>
    /// <exception cref="BodyRefusedException">Polygons, or a terrain's grid, with a mass above 0
    /// (<see cref="BodyRefusal.MustBeStatic"/>); a terrain larger than 1024 x 1024, whatever the shape
    /// (<see cref="BodyRefusal.TerrainTooLarge"/>); polygons of an entity without a mesh with triangles of some area
    /// (<see cref="BodyRefusal.NoMesh"/>); a hull of an entity
    /// without a mesh with vertices (<see cref="BodyRefusal.NoMesh"/>) or of one whose points have no volume
    /// (<see cref="BodyRefusal.FlatHull"/>); mass 0 for an entity with a joint to a static body or the world
    /// (<see cref="BodyRefusal.JointToStatic"/>).</exception>
    /// <exception cref="InvalidOperationException">The entity has no size, or a parent of it has a dynamic body.</exception>
    public EntityBody SetBody(Entity entity, float mass, BodyShape shape = BodyShape.Auto)
    {
        ArgumentNullException.ThrowIfNull(entity);
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (entity.World != _world) throw new ArgumentException("The entity belongs to another world.", nameof(entity));
        if (!float.IsFinite(mass) || mass < 0)
            throw new ArgumentOutOfRangeException(nameof(mass), "Mass must be finite and 0 or more.");
        for (var p = entity.Parent; p is not null; p = p.Parent)
            if (_bodies.TryGetValue(p, out var held) && !held.IsStatic)
                throw new InvalidOperationException("a parent of this entity already has a body");
        if (mass == 0 && JoinedToStatic(entity)) throw new BodyRefusedException(BodyRefusal.JointToStatic);
        if (ShapeBuilder.Refusal(entity, shape, mass) is { } refusal) throw new BodyRefusedException(refusal);
        var measured = ShapeBuilder.TryMeasure(entity, shape, mass) ?? throw new InvalidOperationException("the entity has no size");

        _pool ??= new BufferPool();
        if (_simulation is null)
        {
            _simulation = Simulation.Create(_pool, new NarrowPhaseCallbacks(_state), new PoseIntegratorCallbacks(_state),
                new SolveDescription(8, 1));
            _state.Bounce = new BounceWorld(_simulation, _state, workers: 1);   // stepped without a thread dispatcher
            _contacts = new Contacts(_simulation, _state);
        }
        // the new shape first: a refusal while building it leaves the old body as it was
        var built = ShapeBuilder.Build(_simulation, _pool, entity, measured, mass);
        if (measured.Shape is BodyShape.Polygons or BodyShape.Hull) ShapesBuilt++;

        // a replacement keeps the surface, and the motion when the old and the new body are both dynamic
        var old = _bodies.GetValueOrDefault(entity);
        var motion = old is not null && mass > 0 && Reference(old) is { } moving ? moving.Velocity : (BodyVelocity?)null;
        Remove(entity, keepJoints: true);
        var body = new EntityBody(this, entity, mass, shape, built.Centre)
        {
            ShapeIndex = built.Shape,
            Inertia = built.Inertia,
            TriangleCount = measured.Shape == BodyShape.Polygons ? built.Count : 0,
            HullPointCount = measured.Shape == BodyShape.Hull ? built.Count : 0,
            SourceVersion = built.Version,
            Shape = measured.Shape,
            Size = measured.Size,
            Scale = entity.GetScale(true),
            Seen = entity.WorldMatrix,
        };
        _bodies.Add(entity, body);
        BodiesChanged();
        // an entity whose transform is not finite gets its body out of the simulation, until it can be placed
        if (BodySync.Placeable(body.Seen, body.Centre)) BodySync.Add(_simulation, body, Settings().SleepThreshold);
        else body.Out = true;
        if (!body.IsStatic) entity.PhysicsDriven = true;
        if (old is not null)
        {
            (body.Friction, body.Bounce) = (old.Friction, old.Bounce);
            if (motion is { } kept && Reference(body) is { } reference) reference.Velocity = kept;
            _joints.Move(old, body);
        }
        _joints.ConnectWaiting();
        return body;
    }

    /// <summary>Removes <paramref name="entity"/>'s body; the entity stays where it is and is no longer moved by
    /// physics. A hidden entity (which has no turn in <see cref="World.Update"/> to clear its list) also loses the
    /// collision records its body's contacts gave it. Its joints are removed (<see cref="Joint.Removed"/>). False when
    /// it had none.</summary>
    public bool RemoveBody(Entity entity)
    {
        ArgumentNullException.ThrowIfNull(entity);
        return Remove(entity, keepJoints: false);
    }

    /// <summary>Removes <paramref name="entity"/>'s body, as <see cref="RemoveBody"/> does; with
    /// <paramref name="keepJoints"/> (the body is being replaced) its joints are only disconnected, to follow the new
    /// body.</summary>
    bool Remove(Entity entity, bool keepJoints)
    {
        if (!_bodies.Remove(entity, out var body)) return false;
        var simulation = _simulation!;
        if (keepJoints) _joints.Disconnect(body);
        else _joints.Remove(body);
        Disown(body);
        if (!body.Out)
        {
            BodySync.TakeOut(simulation, body);
            if (!entity.IsFreed && !entity.IsVisible) _contacts!.Forget(entity);
        }
        if (!body.IsStatic) entity.PhysicsDriven = false;
        simulation.Shapes.RemoveAndDispose(body.ShapeIndex, _pool!);   // a mesh's buffers go back to the pool
        BodiesChanged();
        if (_bodies.Count == 0) _contacts!.Clear();   // no update reports again until a body is made
        return true;
    }

    /// <summary>Takes <paramref name="body"/> out of both owner tables of <see cref="StepState"/> (a moved static has
    /// been in each), so they do not keep a removed body and its entity alive.</summary>
    void Disown(EntityBody body)
    {
        if (body.IsStatic) DisownStatic(body);
        Clear(_state.BodyOwner, body.Body.Value, body);
    }

    /// <summary>Takes a static body out of the Bepu statics' owner table: when it is removed, and when it is moved for
    /// the first time and so becomes a Bepu kinematic body, whose own entry is in the bodies' table.</summary>
    void DisownStatic(EntityBody body) => Clear(_state.StaticOwner, body.Static.Value, body);

    static void Clear(EntityBody?[] table, int handle, EntityBody body)
    {
        if ((uint)handle < (uint)table.Length && table[handle] == body) table[handle] = null;
    }

    /// <summary>Makes a static <paramref name="body"/> that gets a joint a kinematic body, as a moved static is, and
    /// takes it out of the statics' owner table; one out of the simulation is only marked and returns as one. It stays
    /// kinematic after the joint goes. Nothing for a dynamic body or one already kinematic.</summary>
    internal void MakeKinematic(EntityBody body)
    {
        if (!body.IsStatic || body.Kinematic) return;
        if (body.Out) body.Kinematic = true;
        else BodySync.MakeKinematic(_simulation!, body, SleepThreshold);
        DisownStatic(body);
    }

    /// <summary>The joints of this physics.</summary>
    internal JointSet JointSet => _joints;

    /// <summary>The simulation, made with the first body; null before it and after disposal.</summary>
    internal Simulation? Simulation => _simulation;

    /// <summary>The sleep threshold for the current gravity and smallest dynamic body.</summary>
    internal float SleepThreshold => Settings().SleepThreshold;

    /// <summary>Joins the bodies of <paramref name="entity1"/> and <paramref name="entity2"/> (null: the world) at the
    /// world point <paramref name="point"/>: each body keeps that point of itself on the other's, turning freely about
    /// it. The point is kept in each entity's own space, so it follows a rescale. A static body joined becomes a moving
    /// static (a kinematic body) at once; two joined bodies never collide with each other.</summary>
    /// <exception cref="ArgumentException">An entity belongs to another world.</exception>
    /// <exception cref="InvalidOperationException">An entity has no body, the two entities are the same, or both bodies
    /// are static (the world is static).</exception>
    /// <exception cref="ArgumentOutOfRangeException">A component of <paramref name="point"/> is not finite, or the
    /// point is farther than 100000 from the centre of either body (for the world, of <paramref name="entity1"/>'s
    /// only).</exception>
    public Joint CreateBallJoint(Entity entity1, Entity? entity2, Vector3 point)
    {
        var (body1, body2) = JointBodies(entity1, entity2);
        if (!float.IsFinite(point.X) || !float.IsFinite(point.Y) || !float.IsFinite(point.Z))
            throw new ArgumentOutOfRangeException(nameof(point), "Every component must be finite.");
        if (OutOfReach(body1, body2, point))
            throw new ArgumentOutOfRangeException(nameof(point), "The point must be within 100000 of each body's centre.");
        return _joints.Add(new Joint(_joints, JointKind.Ball, body1, body2) { Point = point });
    }

    /// <summary>Hinges the bodies of <paramref name="entity1"/> and <paramref name="entity2"/> (null: the world) at the
    /// world point <paramref name="point"/> on the world direction <paramref name="axis"/>: each keeps that point and
    /// that direction of itself on the other's, turning only about it. Its turn is <paramref name="entity1"/>'s relative
    /// to the other, right-handed about the axis as given, from where it was made (see <see cref="Joint.SetLimits"/>).
    /// Other rules as for <see cref="CreateBallJoint"/>.</summary>
    /// <exception cref="ArgumentException">An entity belongs to another world.</exception>
    /// <exception cref="InvalidOperationException">An entity has no body, the two entities are the same, or both bodies
    /// are static (the world is static).</exception>
    /// <exception cref="ArgumentOutOfRangeException">A component of <paramref name="point"/> or
    /// <paramref name="axis"/> is not finite, the axis is shorter than 0.000001 or so long that its length is not a
    /// finite float (it could not be made a unit direction), or the point is farther than 100000 from the centre of
    /// either body (for the world, of <paramref name="entity1"/>'s only).</exception>
    public Joint CreateHingeJoint(Entity entity1, Entity? entity2, Vector3 point, Vector3 axis)
    {
        var (body1, body2) = JointBodies(entity1, entity2);
        if (!float.IsFinite(point.X) || !float.IsFinite(point.Y) || !float.IsFinite(point.Z))
            throw new ArgumentOutOfRangeException(nameof(point), "Every component must be finite.");
        var length = axis.Length();
        if (!float.IsFinite(length) || !(length >= 1e-6f))
            throw new ArgumentOutOfRangeException(nameof(axis), "The axis must be finite and from 0.000001 long to a length a float can hold.");
        if (OutOfReach(body1, body2, point))
            throw new ArgumentOutOfRangeException(nameof(point), "The point must be within 100000 of each body's centre.");
        return _joints.Add(new Joint(_joints, JointKind.Hinge, body1, body2)
        {
            Point = point, Axis = Vector3.Normalize(axis),
        });
    }

    /// <summary>Holds the body of <paramref name="entity1"/> to that of <paramref name="entity2"/> (null: the world) as
    /// they stand now, as if one body: the two entities keep their relative pose, also when a body's centre changes
    /// (<see cref="SetBody"/> again with another shape, or a rebuild). Rules as for
    /// <see cref="CreateBallJoint"/>.</summary>
    /// <exception cref="ArgumentException">An entity belongs to another world.</exception>
    /// <exception cref="InvalidOperationException">An entity has no body, the two entities are the same, or both bodies
    /// are static (the world is static).</exception>
    public Joint CreateFixedJoint(Entity entity1, Entity? entity2)
    {
        var (body1, body2) = JointBodies(entity1, entity2);
        return _joints.Add(new Joint(_joints, JointKind.Fixed, body1, body2));
    }

    /// <summary>Joins the centres of the bodies of <paramref name="entity1"/> and <paramref name="entity2"/> (null: the
    /// world's origin, the point 0,0,0) by a spring of rest <paramref name="length"/> that swings
    /// <paramref name="frequency"/> times a second whatever the masses, with the damping ratio
    /// <paramref name="damping"/> (0 none, 1 just no overshoot). The solver is given a frequency between 0.001 and 120
    /// whatever is asked: no joint spring is stiffer than half the rate of the solver's substeps, and while a joint
    /// exists there are at least 4 substeps to each step of 1/60 s or less (240 or more a second); a spring much softer
    /// than 0.001 made its body NaN. Other rules as for <see cref="CreateBallJoint"/>.</summary>
    /// <exception cref="ArgumentException">An entity belongs to another world.</exception>
    /// <exception cref="InvalidOperationException">An entity has no body, the two entities are the same, or both bodies
    /// are static (the world is static).</exception>
    /// <exception cref="ArgumentOutOfRangeException">An argument is not finite, <paramref name="length"/> or
    /// <paramref name="damping"/> is below 0, <paramref name="length"/> is above 100000, or
    /// <paramref name="frequency"/> is not above 0.</exception>
    public Joint CreateSpringJoint(Entity entity1, Entity? entity2, float length, float frequency, float damping)
    {
        var (body1, body2) = JointBodies(entity1, entity2);
        if (!float.IsFinite(length) || length < 0)
            throw new ArgumentOutOfRangeException(nameof(length), "The length must be finite and 0 or more.");
        if (length > JointSet.MaxReach)
            throw new ArgumentOutOfRangeException(nameof(length), "The length must be 100000 or less.");
        if (!float.IsFinite(frequency) || frequency <= 0)
            throw new ArgumentOutOfRangeException(nameof(frequency), "The frequency must be finite and above 0.");
        if (!float.IsFinite(damping) || damping < 0)
            throw new ArgumentOutOfRangeException(nameof(damping), "The damping must be finite and 0 or more.");
        return _joints.Add(new Joint(_joints, JointKind.Spring, body1, body2)
        {
            Length = length, Frequency = frequency, Damping = damping,
        });
    }

    /// <summary>Whether <paramref name="point"/> (a world point) is farther than <see cref="JointSet.MaxReach"/> from
    /// the centre of <paramref name="body1"/> or of <paramref name="body2"/> now (null: the world, which is not
    /// measured). A body whose centre is not finite (out of the simulation for it) is not measured either.</summary>
    internal static bool OutOfReach(EntityBody body1, EntityBody? body2, Vector3 point) =>
        Vector3.Distance(BodySync.PoseOf(body1.Entity, body1.Centre).Position, point) > JointSet.MaxReach
        || body2 is not null && Vector3.Distance(BodySync.PoseOf(body2.Entity, body2.Centre).Position, point) > JointSet.MaxReach;

    /// <summary>The bodies of the entities of a joint to be made, checked in order: each entity of this world, each with
    /// a body, not the same, not both static.</summary>
    (EntityBody Body1, EntityBody? Body2) JointBodies(Entity entity1, Entity? entity2)
    {
        ArgumentNullException.ThrowIfNull(entity1);
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (entity1.World != _world) throw new ArgumentException("The entity belongs to another world.", nameof(entity1));
        if (entity2 is not null && entity2.World != _world)
            throw new ArgumentException("The entity belongs to another world.", nameof(entity2));
        var body1 = _bodies.GetValueOrDefault(entity1) ?? throw new InvalidOperationException("this entity has no body");
        var body2 = entity2 is null ? null
            : _bodies.GetValueOrDefault(entity2) ?? throw new InvalidOperationException("this entity has no body");
        if (entity1 == entity2) throw new InvalidOperationException("an entity cannot be joined to itself");
        if (body1.IsStatic && (body2 is null || body2.IsStatic))
            throw new InvalidOperationException("two static bodies cannot be joined");
        return (body1, body2);
    }

    /// <summary>Frees <paramref name="joint"/>: its bodies are let go (and woken). Nothing for a joint already
    /// removed.</summary>
    /// <exception cref="ArgumentException">The joint belongs to another physics world.</exception>
    public void FreeJoint(Joint joint)
    {
        ArgumentNullException.ThrowIfNull(joint);
        if (joint.Removed) return;
        if (!_joints.Holds(joint)) throw new ArgumentException("The joint belongs to another world.", nameof(joint));
        _joints.Free(joint);
    }

    /// <summary>The number of joints not removed.</summary>
    public int JointCount => _joints.Count;

    /// <summary>Whether <paramref name="entity"/>'s body has a joint whose other side is static (mass 0) or the
    /// world.</summary>
    internal bool JoinedToStatic(Entity entity)
    {
        if (_bodies.GetValueOrDefault(entity) is not { } body) return false;
        foreach (var joint in body.Joints)
            if (joint.Other(body) is not { } other || other.IsStatic) return true;
        return false;
    }

    /// <summary>The bytes the simulation's buffer pool has taken from the system (0 before the first body), for
    /// tests: removed shapes give their buffers back to the pool, so replacing a body does not grow it.</summary>
    internal ulong PoolBytes => _pool is null ? 0 : (ulong)_pool.GetTotalAllocatedByteCount();

    /// <summary>How many hull or mesh shapes have been built, for tests (each is costly to build).</summary>
    internal int ShapesBuilt { get; private set; }

    /// <summary>The triangles of a <see cref="BodyShape.Polygons"/> body's Bepu mesh (a terrain's grid included),
    /// corners in Bepu's order, placed in the world by the body's pose (where its entity is, for a body out of the
    /// simulation); empty for other shapes. For tests.</summary>
    internal IReadOnlyList<(Vector3 A, Vector3 B, Vector3 C)> WorldTriangles(EntityBody body)
    {
        if (body.Shape != BodyShape.Polygons || _simulation is not { } simulation) return [];
        var pose = body.Out ? BodySync.PoseOf(body.Entity, body.Centre)
            : body.IsStatic && !body.Kinematic ? simulation.Statics[body.Static].Pose
            : simulation.Bodies[body.Body].Pose;
        ref var mesh = ref simulation.Shapes.GetShape<BepuMesh>(body.ShapeIndex.Index);
        var triangles = new List<(Vector3, Vector3, Vector3)>(mesh.Triangles.Length);
        for (var i = 0; i < mesh.Triangles.Length; i++)
        {
            var t = mesh.Triangles[i];
            triangles.Add((Place(t.A, pose, mesh.Scale), Place(t.B, pose, mesh.Scale), Place(t.C, pose, mesh.Scale)));
        }
        return triangles;

        static Vector3 Place(Vector3 corner, in RigidPose pose, Vector3 scale) =>
            pose.Position + Vector3.Transform(corner * scale, pose.Orientation);
    }

    /// <summary>What the callbacks read during a step, owner tables included.</summary>
    internal StepState State => _state;

    /// <summary>The body of <paramref name="entity"/>, or null when it has none.</summary>
    public EntityBody? BodyOf(Entity entity)
    {
        ArgumentNullException.ThrowIfNull(entity);
        return _bodies.GetValueOrDefault(entity);
    }

    /// <summary>Whether a dynamic body has fallen asleep (Bepu's sleeping: it rests and costs no step time until
    /// something touches it). False for a static body and one out of the simulation (hidden, without size, or
    /// with a transform that is not finite).</summary>
    internal bool IsAsleep(EntityBody body) => Reference(body) is { Awake: false };

    /// <summary>The Bepu body of a dynamic body that is in the simulation; null for a static body (even a moved one,
    /// which is a kinematic body inside), one out of the simulation, one removed, or after disposal.</summary>
    internal BodyReference? Reference(EntityBody body) =>
        _simulation is { } simulation && !body.IsStatic && !body.Out && _bodies.GetValueOrDefault(body.Entity) == body
            ? simulation.Bodies[body.Body]
            : null;

    /// <summary>The centre of a dynamic body in the world, as the simulation has it.</summary>
    internal Vector3 BodyPosition(EntityBody body) => _simulation!.Bodies[body.Body].Pose.Position;

    /// <summary>The linear velocity of a dynamic body, as the simulation has it.</summary>
    internal Vector3 BodyVelocity(EntityBody body) => _simulation!.Bodies[body.Body].Velocity.Linear;

    /// <summary>The bounces given in the last fixed step, pair by pair; cleared when the next step starts.</summary>
    internal IReadOnlyList<BounceWorld.Impulse> BounceImpulses => _state.Bounce?.Impulses ?? [];

    /// <summary>How many closing pairs with a bounce the narrow phase has noted, over every step so far.</summary>
    internal int BouncePairsNoted => _state.Bounce?.PairsNoted ?? 0;

    /// <summary>Detaches from the world and frees the simulation; <see cref="Find"/> then returns null. The entities
    /// of dynamic bodies are no longer moved by physics, and every joint is removed.</summary>
    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _world.Updated -= OnUpdated;
        _world.EntityFreeing -= OnEntityFreeing;
        if (Worlds.TryGetValue(_world, out var current) && ReferenceEquals(current, this))
            Worlds.Remove(_world);
        foreach (var body in _bodies.Values)
            if (!body.IsStatic) body.Entity.PhysicsDriven = false;
        _joints.Clear();
        _bodies.Clear();
        _writeOrder.Clear();
        _simulation?.Dispose();
        ((IDisposable?)_pool)?.Dispose();
        _simulation = null;
        _contacts = null;
        _state.BodyOwner = _state.StaticOwner = [];
        _state.Bounce = null;
        _pool = null;
    }

    void OnEntityFreeing(Entity entity) => RemoveBody(entity);

    void OnUpdated(float elapsed)
    {
        if (BodyCount == 0) return;
        var (n, dt) = (0, 0f);
        if (float.IsFinite(elapsed) && elapsed > 0)
        {
            var t = elapsed / _rate;
            n = Math.Max(1, Math.Min(10, (int)MathF.Ceiling(t * 60 - 0.0001f)));
            dt = Math.Min(t / n, 1f / 60);
        }
        var simulation = _simulation!;
        var threshold = Settings().SleepThreshold;
        var resized = false;
        foreach (var body in _bodies.Values)
        {
            var (wasIn, wasKinematic) = (!body.Out, body.Kinematic);
            var rebuilt = BodySync.Prepare(simulation, _pool!, body, n * dt, threshold);
            if (rebuilt && body.Shape is BodyShape.Polygons or BodyShape.Hull) ShapesBuilt++;
            resized |= rebuilt;
            if (body.Kinematic && !wasKinematic) DisownStatic(body);   // moved for the first time: no longer a Bepu static
            // hidden: no turn in Update clears the records its contacts gave it, so they go with the body
            if (wasIn && body.Out && !body.Entity.IsVisible) _contacts!.Forget(body.Entity);
        }
        if (resized) BodiesChanged();
        // joints whose bodies returned, or were rescaled or rebuilt, hold again from their stored points
        _joints.ConnectWaiting();
        // a force acts for the time simulated, which the 10-step cap may make shorter than elapsed / Rate
        for (var i = 0; i < n; i++)
        {
            foreach (var body in _bodies.Values) ApplyForce(body, dt);
            Step(dt);
        }
        // the contacts of the last step, before anything clears its impulses and bounces
        if (n > 0) _contacts!.Report(dt, simulation.Solver.SubstepCount, BounceImpulses);
        foreach (var body in _bodies.Values)
        {
            BodySync.FinishMove(simulation, body);
            body.PendingForce = body.PendingTorque = default;
        }
        WriteBack();
    }

    /// <summary>Gives a body the impulse of its collected force over <paramref name="seconds"/>.</summary>
    void ApplyForce(EntityBody body, float seconds)
    {
        if (body.PendingForce == default && body.PendingTorque == default) return;
        if (Reference(body) is not { } reference) return;
        reference.Awake = true;
        reference.ApplyLinearImpulse(body.PendingForce * seconds);
        reference.ApplyAngularImpulse(body.PendingTorque * seconds);
    }

    static readonly Comparison<EntityBody> ByDepth = (a, b) => a.Depth.CompareTo(b.Depth);

    /// <summary>Moves the entity of every dynamic body to its body's pose, parents before children: a child placed
    /// first would be carried off its body when its parent moves after it. Then remembers each entity's world matrix,
    /// so that a different one at the next update is known to be the program's doing.</summary>
    void WriteBack()
    {
        if (_writeOrderStale)
        {
            _writeOrder.Clear();
            foreach (var body in _bodies.Values)
                if (!body.IsStatic) _writeOrder.Add(body);
            _writeOrderStale = false;
        }
        // depths are measured every update, as entities may be re-parented at any time; sorted only when out of order
        var ordered = true;
        var previous = 0;
        foreach (var body in _writeOrder)
        {
            var depth = 0;
            for (var p = body.Entity.Parent; p is not null; p = p.Parent) depth++;
            body.Depth = depth;
            ordered &= depth >= previous;
            previous = depth;
        }
        if (!ordered) _writeOrder.Sort(ByDepth);
        foreach (var body in _writeOrder)
        {
            if (body.Out) continue;
            BodySync.MoveEntity(body.Entity, _simulation!.Bodies[body.Body].Pose, body.Centre);
            body.Entity.PhysicsDriven = true;
        }
        foreach (var body in _writeOrder)
            if (!body.Out) body.Seen = body.Entity.WorldMatrix;
    }

    /// <summary>Takes one fixed step of <paramref name="seconds"/>, first applying the settings that follow the
    /// current gravity and smallest dynamic body and every body's friction and bounce; after the solve, gives the
    /// bounces (skipped entirely while no body in the simulation has a bounce above 0).</summary>
    internal void Step(float seconds)
    {
        var simulation = _simulation!;
        var settings = Settings();
        _state.Gravity = _gravity;
        _state.MaxRecoveryVelocity = settings.MaxRecoveryVelocity;
        _state.ContactHz = settings.ContactHz;
        _state.MeshContactHz = MathF.Max(MeshContactHz, settings.ContactHz);
        // a joint's spring needs at least 2 substeps per period: while one exists, at least JointSet.Substeps
        simulation.Solver.SubstepCount = _joints.Count > 0 ? Math.Max(settings.Substeps, JointSet.Substeps) : settings.Substeps;
        var bounce = _state.Bounce!;
        bounce.Begin();
        var bounceOn = false;
        foreach (var body in _bodies.Values)
        {
            if (body.Out) continue;
            if (!body.IsStatic) bounce.Track(body.Body);
            if (body.IsStatic && !body.Kinematic)
            {
                StepState.SetEntry(ref _state.StaticFriction, body.Static.Value, body.Friction);
                StepState.SetEntry(ref _state.StaticBounce, body.Static.Value, body.Bounce);
                StepState.SetEntry(ref _state.StaticOwner, body.Static.Value, body);
            }
            else
            {
                StepState.SetEntry(ref _state.BodyFriction, body.Body.Value, body.Friction);
                StepState.SetEntry(ref _state.BodyBounce, body.Body.Value, body.Bounce);
                StepState.SetEntry(ref _state.BodyOwner, body.Body.Value, body);
            }
            bounceOn |= body.Bounce > 0;
        }
        _state.BounceOn = bounceOn;
        if (settings.SleepThreshold != _appliedSleepThreshold || _gravity != _appliedGravity)
        {
            // A body asleep under the old gravity would otherwise hang in the air under the new one.
            var wake = _gravity != _appliedGravity;
            foreach (var body in _bodies.Values)
            {
                if (body.IsStatic || body.Out) continue;
                var reference = simulation.Bodies[body.Body];
                reference.Activity.SleepThreshold = settings.SleepThreshold;
                if (wake) reference.Awake = true;
            }
            (_appliedSleepThreshold, _appliedGravity) = (settings.SleepThreshold, _gravity);
        }
        if (bounceOn) bounce.MeasureBefore();
        simulation.Timestep(seconds);
        if (bounceOn) bounce.Finish(seconds, settings.BounceThreshold, _gravity);
        else bounce.Skip();
        StepsTaken++;
    }

    /// <summary>The least contact spring frequency of a pair with a polygon side (see
    /// <see cref="StepState.MeshContactHz"/>); a pair whose own settings are stiffer keeps them.</summary>
    internal const float MeshContactHz = 60;

    PhysicsSettings Settings() => PhysicsSettings.For(_gravity.Length(), _smallestDynamicSize);

    /// <summary>After a body is added or removed: the smallest dynamic size again, and the sleep threshold to be
    /// given to every body at the next step.</summary>
    void BodiesChanged()
    {
        var smallest = 0f;
        foreach (var body in _bodies.Values)
        {
            if (body.IsStatic) continue;
            var size = MathF.Min(body.Size.X, MathF.Min(body.Size.Y, body.Size.Z));
            if (smallest == 0 || size < smallest) smallest = size;
        }
        _smallestDynamicSize = smallest;
        _appliedSleepThreshold = -1;
        _writeOrderStale = true;
    }
}

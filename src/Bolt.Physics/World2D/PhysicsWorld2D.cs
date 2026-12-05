using nkast.Aether.Physics2D.Collision;
using nkast.Aether.Physics2D.Dynamics;
using nkast.Aether.Physics2D.Dynamics.Joints;
using AVector2 = nkast.Aether.Physics2D.Common.Vector2;
using AetherJoint = nkast.Aether.Physics2D.Dynamics.Joints.Joint;   // Bolt.Physics.Joint is the 3D joint
using Vector2 = System.Numerics.Vector2;

namespace Bolt.Physics;

/// <summary>
/// Rigid-body physics in 2D, on Aether.Physics2D. Everything the caller sees is in pixels, pixels per second and
/// degrees clockwise on screen (y down); <see cref="PixelsPerUnit"/> pixels make one of Aether's units. It steps only
/// in <see cref="Update"/>, in fixed steps and without reading a clock, so the same program gives the same numbers
/// every run.
/// </summary>
public sealed class PhysicsWorld2D : IDisposable
{
    World? _world;
    readonly List<Body2D> _bodies = [];
    readonly QueryReportFixtureDelegate _wake;
    readonly RayCastReportFixtureDelegate _pick;
    Body2D? _picked;
    AVector2 _pickPoint;
    float _pickFraction;
    readonly List<(Body Native, AVector2 Position, float Rotation)> _placed = [];
    float _ppu = 32;
    Vector2 _gravity;

    /// <summary>A world with no gravity and no bodies, at 32 pixels per unit.</summary>
    public PhysicsWorld2D()
    {
        _world = new World(AVector2.Zero);
        Hidden = _world.CreateBody(AVector2.Zero, 0, BodyType.Static);
        _wake = WakeDynamic;
        _pick = PickHit;
    }

    /// <summary>The bodies given a force (<see cref="Body2D.Force"/>) since the last update.</summary>
    internal List<Body2D> Forced { get; } = [];

    /// <summary>A static body with no fixture, at the origin: what a joint to "the world" is made to.</summary>
    internal Body Hidden { get; }

    /// <summary>How many pixels make one of Aether's units. Default 32. It can change only while the world has no
    /// bodies.</summary>
    /// <exception cref="ArgumentOutOfRangeException">Not finite, zero or less, or so small that the gravity in units
    /// is not finite.</exception>
    /// <exception cref="InvalidOperationException">Bodies exist.</exception>
    public float PixelsPerUnit
    {
        get => _ppu;
        set
        {
            if (!float.IsFinite(value) || value <= 0)
                throw new ArgumentOutOfRangeException(nameof(value), "PixelsPerUnit must be finite and greater than zero.");
            var world = Live;
            if (BodyCount > 0) throw new InvalidOperationException("bodies exist");
            var gravity = Units2D.ToUnits(_gravity, value);
            if (!Units2D.IsFinite(gravity))
                throw new ArgumentOutOfRangeException(nameof(value),
                    "PixelsPerUnit is so small that the gravity, in units per second squared, is not finite.");
            world.Gravity = gravity;
            _ppu = value;
        }
    }

    /// <summary>Gravity, in pixels per second squared (y down). Zero until set. A different value wakes every dynamic
    /// body, so a body that fell asleep under the old gravity does not hang in the air under the new one; the same
    /// value wakes nothing.</summary>
    /// <exception cref="ArgumentOutOfRangeException">A component is not finite (in pixels or in units).</exception>
    public Vector2 Gravity
    {
        get => _gravity;
        set
        {
            var units = Units2D.CheckedUnits(value, _ppu, nameof(Gravity));
            Live.Gravity = units;
            if (value == _gravity) return;
            _gravity = value;
            foreach (var body in _bodies)
                if (!body.IsStatic) body.Native.Awake = true;
        }
    }

    /// <summary>The fastest a body moves, in pixels per second: Aether moves a body at most 2 units a step, at 60
    /// steps a second.</summary>
    public float TopSpeed => Units2D.TopSpeed(_ppu);

    /// <summary>The bodies made and not removed.</summary>
    public int BodyCount => _bodies.Count;

    /// <summary>The total number of fixed steps taken so far.</summary>
    public int StepsTaken { get; private set; }

    /// <summary>Whether <see cref="Dispose"/> has been called.</summary>
    public bool IsDisposed => _world is null;

    World Live => _world ?? throw new ObjectDisposedException(nameof(PhysicsWorld2D));

    /// <summary>A box of <paramref name="width"/> by <paramref name="height"/> pixels at (0, 0), angle 0, whose origin
    /// is the point <paramref name="origin"/> of the box measured from its top-left corner. Mass 0 makes it
    /// static.</summary>
    /// <exception cref="ArgumentOutOfRangeException">A size is not finite, zero or less, or above 1e15 units, the mass
    /// is not finite or negative, or <paramref name="origin"/> is not finite.</exception>
    public Body2D CreateBox(float width, float height, float mass, Vector2 origin)
    {
        var world = Live;
        var w = Size(width, nameof(width));
        var h = Size(height, nameof(height));
        CheckMass(mass);
        Units2D.CheckedUnits(origin, _ppu, nameof(origin));
        var offset = Units2D.CheckedUnits(new Vector2(width / 2 - origin.X, height / 2 - origin.Y), _ppu, nameof(origin));
        var density = Density(mass, w * h);
        var native = world.CreateBody(AVector2.Zero, 0, mass > 0 ? BodyType.Dynamic : BodyType.Static);
        native.CreateRectangle(w, h, density, offset);
        return Add(native, mass);
    }

    /// <summary>A circle of <paramref name="radius"/> pixels at (0, 0), angle 0, whose centre is
    /// <paramref name="centre"/> from the body's origin. Mass 0 makes it static.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The radius is not finite, zero or less, or above 1e15 units, the
    /// mass is not finite or negative, or <paramref name="centre"/> is not finite.</exception>
    public Body2D CreateCircle(float radius, float mass, Vector2 centre)
    {
        var world = Live;
        var r = Size(radius, nameof(radius));
        CheckMass(mass);
        var offset = Units2D.CheckedUnits(centre, _ppu, nameof(centre));
        var density = Density(mass, MathF.PI * r * r);
        var native = world.CreateBody(AVector2.Zero, 0, mass > 0 ? BodyType.Dynamic : BodyType.Static);
        native.CreateCircle(r, density, offset);
        return Add(native, mass);
    }

    /// <summary>A static line from <paramref name="from"/> to <paramref name="to"/>, in pixels; its origin is the
    /// midpoint, its angle 0.</summary>
    /// <exception cref="ArgumentOutOfRangeException">A component is not finite.</exception>
    /// <exception cref="ArgumentException">The two ends are the same point.</exception>
    public Body2D CreateLine(Vector2 from, Vector2 to)
    {
        var world = Live;
        Units2D.CheckedUnits(from, _ppu, nameof(from));
        Units2D.CheckedUnits(to, _ppu, nameof(to));
        if (from == to) throw new ArgumentException("the two ends must not be the same point", nameof(to));
        var mid = from / 2 + to / 2;
        var position = Units2D.CheckedUnits(mid, _ppu, nameof(from));
        var a = Units2D.CheckedUnits(from - mid, _ppu, nameof(from));
        var b = Units2D.CheckedUnits(to - mid, _ppu, nameof(to));
        var native = world.CreateBody(position, 0, BodyType.Static);
        native.CreateEdge(a, b);
        return Add(native, 0);
    }

    /// <summary>Removes <paramref name="body"/> from the world; what touched it wakes. Returns the joints removed
    /// with it, each now <see cref="BodyJoint2D.IsRemoved"/> and gone from the other body's
    /// <see cref="Body2D.Joints"/>.</summary>
    /// <exception cref="ArgumentException">The body belongs to another world or was removed.</exception>
    public IReadOnlyList<BodyJoint2D> RemoveBody(Body2D body)
    {
        ArgumentNullException.ThrowIfNull(body);
        var world = Live;
        if (body.World != this || body.IsRemoved)
            throw new ArgumentException("The body belongs to another world or was removed.", nameof(body));
        var joints = body.JointList.ToArray();
        world.Remove(body.Native);   // removes the body's Aether joints too
        _bodies.Remove(body);
        Forced.Remove(body);
        foreach (var record in body.Contacts) record.Other.Untouched(body);   // records are symmetric
        foreach (var joint in joints) Forget(joint);
        Forget(body);
        return joints;
    }

    /// <summary>Pins <paramref name="body1"/> to <paramref name="body2"/>, or to the world when it is null, at
    /// <paramref name="point"/> in pixels: the two turn freely about that point (see <see cref="BodyJoint2D.SetLimits"/>)
    /// and never collide with each other.</summary>
    /// <exception cref="ArgumentException">The two bodies are the same, or a body belongs to another world or was
    /// removed.</exception>
    /// <exception cref="InvalidOperationException">Both bodies are static (the world counts as static).</exception>
    /// <exception cref="ArgumentOutOfRangeException">A component of <paramref name="point"/> is not finite.</exception>
    public BodyJoint2D CreatePin(Body2D body1, Body2D? body2, Vector2 point)
    {
        var world = Live;
        CheckJoined(body1, body2);
        var anchor = Units2D.CheckedUnits(point, _ppu, nameof(point));
        return Join(world, BodyJointKind.Pin, body1, body2, (a, b) => new RevoluteJoint(a, b, anchor, true));
    }

    /// <summary>Welds <paramref name="body1"/> to <paramref name="body2"/>, or to the world when it is null: the two keep
    /// the distance and the angle to each other they have now, and never collide with each other.</summary>
    /// <exception cref="ArgumentException">The two bodies are the same, or a body belongs to another world or was
    /// removed.</exception>
    /// <exception cref="InvalidOperationException">Both bodies are static (the world counts as static).</exception>
    public BodyJoint2D CreateWeld(Body2D body1, Body2D? body2)
    {
        var world = Live;
        CheckJoined(body1, body2);
        return Join(world, BodyJointKind.Weld, body1, body2, (a, b) =>
            new WeldJoint(a, b, b.Position, b.Position, true) { FrequencyHz = 0 });
    }

    /// <summary>The highest frequency a spring is given, in oscillations a second: half the 60 steps a second.</summary>
    public const float MaxSpringFrequency = 30;

    /// <summary>A spring between the centres of mass of <paramref name="body1"/> and <paramref name="body2"/>, of rest
    /// <paramref name="length"/> pixels, oscillating <paramref name="frequency"/> times a second with
    /// <paramref name="damping"/> (0 none, 1 just enough not to overshoot); a frequency of 0 makes it a rigid rod. A
    /// frequency above <see cref="MaxSpringFrequency"/> (30, half the 60 steps a second) is used as 30: Aether's spring
    /// is unstable above it and gives NaN for a huge one. Any finite damping is safe (measured up to
    /// <see cref="float.MaxValue"/>). The two never collide with each other. A spring to a fixed point is made to a
    /// static body.</summary>
    /// <exception cref="ArgumentException">The two bodies are the same, or a body belongs to another world or was
    /// removed.</exception>
    /// <exception cref="InvalidOperationException">Both bodies are static.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The length is not finite, zero or less, or above 1e15 units, or
    /// the frequency or the damping is not finite or is negative.</exception>
    public BodyJoint2D CreateSpring(Body2D body1, Body2D body2, float length, float frequency, float damping)
    {
        var world = Live;
        ArgumentNullException.ThrowIfNull(body2);
        CheckJoined(body1, body2);
        var rest = Size(length, nameof(length));
        if (!float.IsFinite(frequency) || frequency < 0)
            throw new ArgumentOutOfRangeException(nameof(frequency), "frequency must be finite and 0 or more.");
        if (!float.IsFinite(damping) || damping < 0)
            throw new ArgumentOutOfRangeException(nameof(damping), "damping must be finite and 0 or more.");
        return Join(world, BodyJointKind.Spring, body1, body2, (a, b) =>
            new DistanceJoint(a, b, a.WorldCenter, b.WorldCenter, true)
            {
                Length = rest,
                Frequency = MathF.Min(frequency, MaxSpringFrequency),
                DampingRatio = damping,
            });
    }

    /// <summary>Removes <paramref name="joint"/> and wakes its bodies; a removed joint: nothing.</summary>
    /// <exception cref="ArgumentException">The joint belongs to another world.</exception>
    public void RemoveJoint(BodyJoint2D joint)
    {
        ArgumentNullException.ThrowIfNull(joint);
        if (joint.World != this) throw new ArgumentException("The joint belongs to another world.", nameof(joint));
        if (joint.IsRemoved) return;
        Live.Remove(joint.Native);
        Forget(joint);
        joint.Body1.Wake();
        joint.Body2?.Wake();
    }

    /// <summary>Refuses a joint of <paramref name="body1"/> and <paramref name="body2"/> (null: the world) as
    /// <see cref="CreatePin"/> does.</summary>
    void CheckJoined(Body2D body1, Body2D? body2)
    {
        ArgumentNullException.ThrowIfNull(body1);
        CheckLive(body1, nameof(body1));
        if (body2 is not null) CheckLive(body2, nameof(body2));
        if (body1 == body2) throw new ArgumentException("a joint needs two different bodies");
        if (body1.IsStatic && (body2 is null || body2.IsStatic))
            throw new InvalidOperationException("a joint needs a body with mass above 0");
    }

    void CheckLive(Body2D body, string name)
    {
        if (body.World != this || body.IsRemoved)
            throw new ArgumentException("The body belongs to another world or was removed.", name);
    }

    /// <summary>Makes the Aether joint with <paramref name="make"/> (body A = <paramref name="body2"/> or the hidden
    /// static body, body B = <paramref name="body1"/>), adds it to the world and to both bodies' joints. A static put
    /// somewhere since the last update is placed where it reads while the joint is made, so the joint's anchors and
    /// reference angle are computed from that pose, then put back as it was (the next update sweeps it as
    /// before).</summary>
    BodyJoint2D Join(World world, BodyJointKind kind, Body2D body1, Body2D? body2, Func<Body, Body, AetherJoint> make)
    {
        var a = body2?.Native ?? Hidden;
        var b = body1.Native;
        AetherJoint native;
        _placed.Clear();
        try
        {
            PlaceAtTarget(body2);
            PlaceAtTarget(body1);
            native = make(a, b);
        }
        finally
        {
            foreach (var (placed, position, rotation) in _placed)
            {
                var p = position;
                placed.SetTransformIgnoreContacts(ref p, rotation);
            }
            _placed.Clear();
        }
        native.CollideConnected = false;
        world.Add(native);
        var joint = new BodyJoint2D(this, kind, body1, body2, native);
        body1.JointList.Add(joint);
        body2?.JointList.Add(joint);
        return joint;
    }

    /// <summary>Puts a static with a pending <see cref="Body2D.Target"/> at it, making and breaking no contact, and
    /// notes in <see cref="_placed"/> where it was.</summary>
    void PlaceAtTarget(Body2D? body)
    {
        if (body?.Target is not { } target) return;
        var native = body.Native;
        _placed.Add((native, native.Position, native.Rotation));
        var position = target.Position;
        native.SetTransformIgnoreContacts(ref position, target.Rotation);
    }

    /// <summary>Marks a joint removed and drops it from its bodies' joints (Aether's joint is already gone or is
    /// removed by the caller).</summary>
    static void Forget(BodyJoint2D joint)
    {
        joint.IsRemoved = true;
        joint.Body1.JointList.Remove(joint);
        joint.Body2?.JointList.Remove(joint);
    }

    /// <summary>The smallest elapsed (in sixtieths of a second) that takes a step: 0.01, a step of 1/6000 s. Aether
    /// scales the impulses it carries from step to step by the ratio of two steps' lengths, so a far shorter step next
    /// to an ordinary one flings resting bodies, and one under about 1e-37 gives NaN.</summary>
    public const float MinElapsed = 0.01f;

    /// <summary>
    /// Advances the world by <paramref name="elapsed"/> sixtieths of a second, in at most 10 fixed steps of at most
    /// 1/60 s (so one call advances at most 1/6 s). No step is taken without bodies, or for an elapsed that is not
    /// finite or is below <see cref="MinElapsed"/> (0.01; zero or less included): such an update does what an update
    /// of 0 does. Before the steps, every static body put somewhere since the last update is swept
    /// there (as an Aether kinematic body, pushing and carrying what touches it), or simply put there when the update
    /// takes no step or the move is too far for Aether's steps; after them it is exactly there, at rest. A static swept
    /// in an earlier update and not in this one is an Aether static body again before the steps. The forces given
    /// since the last update act in every step taken, and are dropped at the end, also when no step was taken.
    /// </summary>
    public void Update(float elapsed)
    {
        var world = Live;
        if (BodyCount == 0) return;
        var (n, dt) = (0, 0f);
        if (float.IsFinite(elapsed) && elapsed >= MinElapsed)
        {
            var t = elapsed / 60;
            n = Math.Max(1, Math.Min(10, (int)MathF.Ceiling(t * 60 - 0.0001f)));
            dt = Math.Min(t / n, 1f / 60);
        }
        foreach (var body in _bodies)
        {
            if (body.Target is { } target) BeginMove(body, target, n, dt);
            // a static swept before and not now is an Aether static again (its velocities are already 0): a
            // kinematic body would join the islands of what rests on it and wake them with every landing on it
            if (n > 0 && body.Kinematic && !body.Swept)
            {
                body.Native.BodyType = BodyType.Static;
                body.Kinematic = false;
            }
        }
        if (n > 0)
            foreach (var body in _bodies) body.ClearContacts();
        for (var i = 0; i < n; i++)
        {
            ApplyForces();
            world.Step(dt);
            StepsTaken++;
            RecordContacts(world);
        }
        foreach (var body in _bodies)
            if (body.Swept) FinishMove(body);
        foreach (var body in Forced) body.ClearForces();
        Forced.Clear();
    }

    /// <summary>After a step: every contact touching and enabled between two bodies of the caller's, at least one of
    /// them dynamic and awake, gives each of the two a record of the other at the mean of the contact's points.</summary>
    void RecordContacts(World world)
    {
        foreach (var contact in world.ContactList)
        {
            if (!contact.IsTouching || !contact.Enabled) continue;
            if (contact.FixtureA.Body.Tag is not Body2D a || contact.FixtureB.Body.Tag is not Body2D b) continue;
            if (!(!a.IsStatic && a.Native.Awake) && !(!b.IsStatic && b.Native.Awake)) continue;
            var count = contact.Manifold.PointCount;
            if (count == 0) continue;
            contact.GetWorldManifold(out _, out var points);
            var sum = AVector2.Zero;
            for (var i = 0; i < count; i++) sum += points[i];
            var point = Units2D.ToPixels(sum / count, _ppu);
            a.Touched(b, point);
            b.Touched(a, point);
        }
    }

    /// <summary>The body a line from <paramref name="from"/> to <paramref name="to"/> (pixels) hits first, and in
    /// <paramref name="point"/> where, in pixels; null and (0, 0) on a miss. Static bodies and lines are seen, each where
    /// its <see cref="Body2D.Position"/> and <see cref="Body2D.Angle"/> read, also when put there since the last update
    /// (the pick changes nothing the next update does); a body
    /// whose shape contains <paramref name="from"/> is passed through, so a pick starting inside a body finds what
    /// lies beyond it. A line of length zero hits nothing.</summary>
    /// <exception cref="ArgumentOutOfRangeException">A component is not finite (in pixels or in units).</exception>
    public Body2D? Pick(Vector2 from, Vector2 to, out Vector2 point)
    {
        var world = Live;
        var a = Units2D.CheckedUnits(from, _ppu, nameof(from));
        var b = Units2D.CheckedUnits(to, _ppu, nameof(to));
        point = Vector2.Zero;
        if (a == b) return null;
        _picked = null;
        _pickFraction = float.PositiveInfinity;
        // statics put somewhere since the last update are cast at the pose they read, then put back exactly as they
        // were, so the next update sweeps them as before; SetTransformIgnoreContacts makes and breaks no contact
        _placed.Clear();
        foreach (var body in _bodies)
            if (body.Target is { } target)
            {
                var native = body.Native;
                _placed.Add((native, native.Position, native.Rotation));
                var position = target.Position;
                native.SetTransformIgnoreContacts(ref position, target.Rotation);
            }
        try
        {
            world.RayCast(_pick, a, b);
        }
        finally
        {
            foreach (var (native, position, rotation) in _placed)
            {
                var p = position;
                native.SetTransformIgnoreContacts(ref p, rotation);
            }
            _placed.Clear();
        }
        var hit = _picked;
        _picked = null;
        if (hit is null) return null;
        point = Units2D.ToPixels(_pickPoint, _ppu);
        return hit;
    }

    /// <summary>The pick's callback: keeps the hit of the smallest fraction and clips the ray there.</summary>
    float PickHit(Fixture fixture, AVector2 point, AVector2 normal, float fraction)
    {
        if (fixture.Body.Tag is not Body2D body) return -1;
        if (fraction < _pickFraction)
        {
            _picked = body;
            _pickPoint = point;
            _pickFraction = fraction;
        }
        return fraction;
    }

    /// <summary>Gives Aether, for the next step, the forces collected on each body (Aether drops them after the
    /// step); a sleeping body is woken first so the force moves it.</summary>
    void ApplyForces()
    {
        foreach (var body in Forced)
        {
            var native = body.Native;
            native.Awake = true;
            foreach (var (force, point) in body.Forces)
                if (point is { } p) native.ApplyForce(force, p);
                else native.ApplyForce(force);
        }
    }

    /// <summary>Clears and drops the Aether world; every body is removed. Later calls of the methods throw
    /// <see cref="ObjectDisposedException"/>.</summary>
    public void Dispose()
    {
        if (_world is not { } world) return;
        foreach (var body in _bodies) Forget(body);
        _bodies.Clear();
        Forced.Clear();
        world.Clear();
        _world = null;
    }

    /// <summary>Teleports a dynamic body to the pose given in units and radians, keeping its velocity: it and every
    /// dynamic body overlapping it before or after the move are woken.</summary>
    internal void Teleport(Body2D body, AVector2 position, float rotation)
    {
        var native = body.Native;
        WakeOverlapping(native);
        native.SetTransform(position, rotation);
        WakeOverlapping(native);
        native.Awake = true;
    }

    /// <summary>A moved static, before the steps: made an Aether kinematic body (if it is not one already) and given
    /// the velocity that takes it to its target over the <paramref name="n"/> steps; or, when there is no step, that
    /// velocity is not finite, or a step would move it further than Aether can, put there at once with its body type
    /// unchanged. It is a kinematic body only while it is swept (see <see cref="Update"/>). A target equal to the
    /// present pose is no move: it is dropped and the body is not swept, so it stays (or turns) an Aether static body
    /// and wakes nothing.</summary>
    void BeginMove(Body2D body, (AVector2 Position, float Rotation) target, int n, float dt)
    {
        var native = body.Native;
        if (target.Position == native.Position && target.Rotation == native.Rotation)
        {
            body.Target = null;
            return;
        }
        var shift = target.Position - native.Position;
        var turn = target.Rotation - native.Rotation;
        turn -= MathF.Tau * MathF.Floor((turn + MathF.PI) / MathF.Tau);   // the short way round
        if (n > 0)
        {
            var seconds = n * dt;
            var velocity = shift / seconds;
            var spin = turn / seconds;
            if (Units2D.IsFinite(velocity) && float.IsFinite(spin)
                && shift.Length() / n <= Units2D.MaxTranslation
                && MathF.Abs(turn) / n <= Units2D.MaxRotation)
            {
                if (!body.Kinematic)
                {
                    native.BodyType = BodyType.Kinematic;
                    body.Kinematic = true;
                }
                native.LinearVelocity = velocity;
                native.AngularVelocity = spin;
                native.Awake = true;
                body.Swept = true;
                return;
            }
        }
        // a reposition: put there without motion, waking what it left and what it lands on
        WakeOverlapping(native);
        native.SetTransform(target.Position, target.Rotation);
        native.LinearVelocity = AVector2.Zero;
        native.AngularVelocity = 0;
        WakeOverlapping(native);
        body.Target = null;
    }

    /// <summary>A swept static, after the steps: put exactly at its target and stopped, so a platform the program
    /// stops moving does not keep pushing.</summary>
    static void FinishMove(Body2D body)
    {
        var native = body.Native;
        var (position, rotation) = body.Target!.Value;
        native.SetTransform(position, rotation);
        native.LinearVelocity = AVector2.Zero;
        native.AngularVelocity = 0;
        body.Target = null;
        body.Swept = false;
    }

    /// <summary>Wakes every dynamic body with a fixture whose bounding box overlaps one of <paramref name="native"/>'s
    /// fixtures' boxes. The boxes are computed from the body's present transform: a fixture's proxy box
    /// (<c>Fixture.GetAABB</c>) was found still at the origin after a static made kinematic was repositioned.</summary>
    void WakeOverlapping(Body native)
    {
        var world = Live;
        native.GetTransform(out var transform);
        foreach (var fixture in native.FixtureList)
            for (var child = 0; child < fixture.Shape.ChildCount; child++)
            {
                fixture.Shape.ComputeAABB(out var box, ref transform, child);
                world.QueryAABB(_wake, ref box);
            }
    }

    static bool WakeDynamic(Fixture fixture)
    {
        if (fixture.Body.BodyType == BodyType.Dynamic) fixture.Body.Awake = true;
        return true;
    }

    /// <summary>Gives a new Aether body the defaults (friction 0.5, bounce 0, damping 3% a second) and its
    /// <see cref="Body2D"/>.</summary>
    Body2D Add(Body native, float mass)
    {
        foreach (var fixture in native.FixtureList)
        {
            fixture.Friction = 0.5f;
            fixture.Restitution = 0;
        }
        native.LinearDamping = 0.03f;
        native.AngularDamping = 0.03f;
        var body = new Body2D(this, native, mass);
        _bodies.Add(body);
        return body;
    }

    /// <summary>Marks a body removed, and its joints, and drops its move, its forces, its contact records and its
    /// Aether body's link to it.</summary>
    static void Forget(Body2D body)
    {
        body.IsRemoved = true;
        while (body.JointList.Count > 0) Forget(body.JointList[^1]);
        body.ClearForces();
        body.ClearContacts();
        body.Native.Tag = null;
        body.Target = null;
        body.Swept = false;
        body.Kinematic = false;
    }

    /// <summary>A size in pixels, in units; refused when not finite or zero or less, in pixels or in units, or above
    /// <see cref="Units2D.MaxSize"/> units (1e15: its square would no longer be comfortably finite).</summary>
    float Size(float pixels, string name)
    {
        var units = Units2D.ToUnits(pixels, _ppu);
        if (!float.IsFinite(pixels) || pixels <= 0 || !float.IsFinite(units) || units <= 0 || units > Units2D.MaxSize)
            throw new ArgumentOutOfRangeException(name, $"{name} must be finite, greater than zero and at most 1e15 units.");
        return units;
    }

    static void CheckMass(float mass)
    {
        if (!float.IsFinite(mass) || mass < 0)
            throw new ArgumentOutOfRangeException(nameof(mass), "Mass must be finite and 0 or more.");
    }

    /// <summary>The density that gives <paramref name="mass"/> over <paramref name="area"/> square units; 0 for a
    /// static body.</summary>
    /// <exception cref="ArgumentOutOfRangeException">The density is not finite or not above zero (a mass too large
    /// or a shape too small for its mass).</exception>
    static float Density(float mass, float area)
    {
        if (mass == 0) return 0;
        var density = mass / area;
        if (!float.IsFinite(density) || density <= 0)
            throw new ArgumentOutOfRangeException(nameof(mass), "Mass is too large or too small for the body's size.");
        return density;
    }
}

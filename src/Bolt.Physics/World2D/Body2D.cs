using nkast.Aether.Physics2D;
using nkast.Aether.Physics2D.Dynamics;
using AVector2 = nkast.Aether.Physics2D.Common.Vector2;
using Vector2 = System.Numerics.Vector2;

namespace Bolt.Physics;

/// <summary>What a <see cref="Body2D"/> touched in the last update that took a step: the other body, and
/// <paramref name="Point"/>, in pixels, on the surface midway between the two shapes (the mean of the contact's
/// points; from the last step of that update in which they touched).</summary>
/// <param name="Other">The body touched.</param>
/// <param name="Point">Where, in pixels.</param>
public readonly record struct Contact2D(Body2D Other, Vector2 Point);

/// <summary>
/// A rigid body of a <see cref="PhysicsWorld2D"/>: a box, a circle or a line. Everything is in pixels, pixels per
/// second and degrees clockwise on screen (y down). A body of mass 0 is static: it moves only where the program puts
/// it, and when it is put somewhere it is swept there during the next <see cref="PhysicsWorld2D.Update"/>, carrying and
/// pushing what touches it.
/// </summary>
public sealed class Body2D
{
    internal Body2D(PhysicsWorld2D world, Body native, float mass)
    {
        World = world;
        Native = native;
        Mass = mass;
        IsStatic = mass == 0;
        native.Tag = this;
        Contacts = _contacts.AsReadOnly();
        Joints = JointList.AsReadOnly();
    }

    /// <summary>The world the body was made in.</summary>
    public PhysicsWorld2D World { get; }

    /// <summary>Whether the body has mass 0 and moves only where the program puts it. A static body the program has
    /// moved stays static to every caller, although Aether sweeps it as a kinematic body while it moves.</summary>
    public bool IsStatic { get; }

    /// <summary>Whether the body has been removed from its world (or its world disposed).</summary>
    public bool IsRemoved { get; internal set; }

    /// <summary>The mass the body was made with; 0 for a static body.</summary>
    public float Mass { get; }

    /// <summary>The caller's number for the body (Bolt.Blitz: its handle); 0 until set.</summary>
    public int Handle { get; set; }

    /// <summary>The caller's data for the body (Bolt.Blitz: the image it draws).</summary>
    public object? Tag { get; set; }

    /// <summary>The Aether body.</summary>
    internal Body Native { get; }

    /// <summary>The pose, in units and radians, a static body was last put at and has not yet reached: set by
    /// <see cref="Position"/> and <see cref="Angle"/>, taken by the next update.</summary>
    internal (AVector2 Position, float Rotation)? Target { get; set; }

    /// <summary>Whether the static body is being swept to its <see cref="Target"/> during the current update.</summary>
    internal bool Swept { get; set; }

    /// <summary>Whether the static body is an Aether kinematic body: from the update that sweeps it to the next update
    /// that takes a step without sweeping it, when it becomes an Aether static body again.</summary>
    internal bool Kinematic { get; set; }

    float Ppu => World.PixelsPerUnit;

    /// <summary>The body's origin, in pixels. Setting it teleports a dynamic body (velocity kept, it and what it
    /// overlapped before and after the move woken); a static body reads the new position at once and is swept there
    /// by the next update.</summary>
    /// <exception cref="ArgumentOutOfRangeException">A component is not finite.</exception>
    /// <exception cref="InvalidOperationException">The body was removed.</exception>
    public Vector2 Position
    {
        get => Units2D.ToPixels(Target?.Position ?? Native.Position, Ppu);
        set
        {
            var units = Units2D.CheckedUnits(value, Ppu, nameof(Position));
            ThrowIfRemoved();
            if (IsStatic) Target = (units, Target?.Rotation ?? Native.Rotation);
            else World.Teleport(this, units, Native.Rotation);
        }
    }

    /// <summary>The body's turn about its origin, in degrees clockwise on screen, read in [-180, 180). Set as
    /// <see cref="Position"/>.</summary>
    /// <exception cref="ArgumentOutOfRangeException">Not finite.</exception>
    /// <exception cref="InvalidOperationException">The body was removed.</exception>
    public float Angle
    {
        get => Units2D.ToDegrees(Target?.Rotation ?? Native.Rotation);
        set
        {
            var radians = Units2D.CheckedRadians(value, nameof(Angle));
            ThrowIfRemoved();
            if (IsStatic) Target = (Target?.Position ?? Native.Position, radians);
            else World.Teleport(this, Native.Position, radians);
        }
    }

    /// <summary>The velocity of the body's origin, in pixels per second; (0, 0) for a static body. Setting it wakes
    /// the body. A speed above <see cref="PhysicsWorld2D.TopSpeed"/> is allowed: the body goes at the top
    /// speed.</summary>
    /// <exception cref="InvalidOperationException">The body is static, or was removed.</exception>
    /// <exception cref="ArgumentOutOfRangeException">A component is not finite, or the speed is above
    /// <see cref="Units2D.MaxSpeed"/> (1e15 units per second).</exception>
    public Vector2 Velocity
    {
        get => IsStatic ? Vector2.Zero : Units2D.ToPixels(Native.LinearVelocity, Ppu);
        set
        {
            ThrowIfStatic();
            var units = Units2D.CheckedUnits(value, Ppu, nameof(Velocity));
            Units2D.CheckSpeed(Units2D.Length(units), 0, nameof(Velocity));
            ThrowIfRemoved();
            Native.LinearVelocity = units;
            Native.Awake = true;
        }
    }

    /// <summary>How fast the body turns, in degrees per second; positive makes <see cref="Angle"/> grow (clockwise on
    /// screen). 0 for a static body. Aether turns a body at most 90 degrees a step, so it reads at most 5400. Setting
    /// it wakes the body.</summary>
    /// <exception cref="InvalidOperationException">The body is static, or was removed.</exception>
    /// <exception cref="ArgumentOutOfRangeException">Not finite, or above <see cref="Units2D.MaxSpin"/> (1e15 radians
    /// per second).</exception>
    public float Spin
    {
        get => IsStatic ? 0 : Units2D.ToDegreesPerSecond(Native.AngularVelocity);
        set
        {
            ThrowIfStatic();
            var radians = Units2D.CheckedSpin(value, nameof(Spin));
            Units2D.CheckSpeed(0, radians, nameof(Spin));
            ThrowIfRemoved();
            Native.AngularVelocity = radians;
            Native.Awake = true;
        }
    }

    /// <summary>The body's friction, 0 or more; default 0.5. A pair of bodies in contact uses the square root of the
    /// product of their frictions. A change applies at once, also to contacts already made, and wakes the body and
    /// what touches it.</summary>
    /// <exception cref="ArgumentOutOfRangeException">Negative or not finite.</exception>
    /// <exception cref="InvalidOperationException">The body was removed.</exception>
    public float Friction
    {
        get => Native.FixtureList[0].Friction;
        set
        {
            if (!float.IsFinite(value) || value < 0)
                throw new ArgumentOutOfRangeException(nameof(Friction), "Friction must be finite and 0 or more.");
            ThrowIfRemoved();
            foreach (var fixture in Native.FixtureList) fixture.Friction = value;
            for (var edge = Native.ContactList; edge is not null; edge = edge.Next)
            {
                var contact = edge.Contact;
                contact.Friction = Settings.MixFriction(contact.FixtureA.Friction, contact.FixtureB.Friction);
            }
            WakeTouching();
        }
    }

    /// <summary>How much of its speed the body keeps when it hits something, 0 to 1; default 0. A pair of bodies in
    /// contact uses the larger of their bounces. Aether does not bounce an arrival slower than 1 unit
    /// (<see cref="PhysicsWorld2D.PixelsPerUnit"/> pixels) per second. A change applies at once, also to contacts
    /// already made, and wakes the body and what touches it.</summary>
    /// <exception cref="ArgumentOutOfRangeException">Outside 0 to 1, or not finite.</exception>
    /// <exception cref="InvalidOperationException">The body was removed.</exception>
    public float Bounce
    {
        get => Native.FixtureList[0].Restitution;
        set
        {
            if (!float.IsFinite(value) || value < 0 || value > 1)
                throw new ArgumentOutOfRangeException(nameof(Bounce), "Bounce must be finite and from 0 to 1.");
            ThrowIfRemoved();
            foreach (var fixture in Native.FixtureList) fixture.Restitution = value;
            for (var edge = Native.ContactList; edge is not null; edge = edge.Next)
            {
                var contact = edge.Contact;
                contact.Restitution = Settings.MixRestitution(contact.FixtureA.Restitution, contact.FixtureB.Restitution);
            }
            WakeTouching();
        }
    }

    /// <summary>Whether the body is a bullet: Aether keeps it from passing through thin moving bodies too, not only
    /// through static ones, at some cost. Allowed on a static body, where it has no effect.</summary>
    /// <exception cref="InvalidOperationException">Set on a removed body.</exception>
    public bool Bullet
    {
        get => Native.IsBullet;
        set
        {
            ThrowIfRemoved();
            Native.IsBullet = value;
        }
    }

    readonly List<Contact2D> _contacts = [];

    /// <summary>What the body touched in the last update that took a step, one record per other body in the order
    /// first seen: every step of that update in which the two touched while at least one of them was a dynamic body
    /// awake counts, so a pair asleep at rest reports nothing, and an update that takes no step leaves the records as
    /// they were. Empty for a removed body; no record names a removed body.</summary>
    public IReadOnlyList<Contact2D> Contacts { get; }

    /// <summary>The joints the body is in and not removed, in the order made. Empty for a removed body.</summary>
    public IReadOnlyList<BodyJoint2D> Joints { get; }

    /// <summary>The list behind <see cref="Joints"/>, kept by <see cref="PhysicsWorld2D"/>.</summary>
    internal List<BodyJoint2D> JointList { get; } = [];

    /// <summary>Records that the body touched <paramref name="other"/> at <paramref name="point"/> (pixels) in a step:
    /// a new record, or the point of the one already naming <paramref name="other"/> replaced.</summary>
    internal void Touched(Body2D other, Vector2 point)
    {
        for (var i = 0; i < _contacts.Count; i++)
            if (_contacts[i].Other == other)
            {
                _contacts[i] = new Contact2D(other, point);
                return;
            }
        _contacts.Add(new Contact2D(other, point));
    }

    /// <summary>Drops the record naming <paramref name="other"/>, if any.</summary>
    internal void Untouched(Body2D other)
    {
        for (var i = 0; i < _contacts.Count; i++)
            if (_contacts[i].Other == other)
            {
                _contacts.RemoveAt(i);
                return;
            }
    }

    /// <summary>Drops every record.</summary>
    internal void ClearContacts() => _contacts.Clear();

    /// <summary>Whether a dynamic body has fallen asleep (it rests and costs no step time until something touches
    /// it); always false for a static body.</summary>
    public bool Asleep => !IsStatic && !Native.Awake;

    /// <summary>The forces given by <see cref="Force"/> since the last update, in units, each at a world point in units
    /// or at the centre of mass.</summary>
    internal List<(AVector2 Force, AVector2? Point)> Forces { get; } = [];

    /// <summary>The sum of <see cref="Forces"/> and of their moments about the centre of mass when given, in units:
    /// what they could make the velocity and spin in one update is kept within <see cref="Units2D.MaxSpeed"/> and
    /// <see cref="Units2D.MaxSpin"/>.</summary>
    (AVector2 Force, float Torque) _forceSum;

    /// <summary>Wakes a sleeping dynamic body; does nothing for a static body.</summary>
    /// <exception cref="InvalidOperationException">The body was removed.</exception>
    public void Wake()
    {
        ThrowIfRemoved();
        if (!IsStatic) Native.Awake = true;
    }

    /// <summary>Gives the body <paramref name="impulse"/> (mass times pixels per second) at once, at the world point
    /// <paramref name="point"/> in pixels, or at the centre of mass; an impulse off the centre also spins the body.
    /// Wakes the body.</summary>
    /// <exception cref="InvalidOperationException">The body is static, or was removed.</exception>
    /// <exception cref="ArgumentOutOfRangeException">A component is not finite, or the velocity or spin it gives
    /// would be above <see cref="Units2D.MaxSpeed"/> or <see cref="Units2D.MaxSpin"/>.</exception>
    public void Push(Vector2 impulse, Vector2? point = null)
    {
        ThrowIfStatic();
        var units = Units2D.CheckedImpulse(impulse, Ppu, nameof(impulse));
        var at = point is { } p ? Units2D.CheckedUnits(p, Ppu, nameof(point)) : (AVector2?)null;
        ThrowIfRemoved();
        var (velocity, spin) = (Native.LinearVelocity, (double)Native.AngularVelocity);
        var (mass, inertia) = (Native.Mass, CentralInertia());
        var vx = velocity.X + (double)units.X / mass;
        var vy = velocity.Y + (double)units.Y / mass;
        Units2D.CheckSpeed(Math.Sqrt(vx * vx + vy * vy), spin + Moment(units, at) / inertia, nameof(impulse));
        Native.Awake = true;
        if (at is { } a) Native.ApplyLinearImpulse(units, a);
        else Native.ApplyLinearImpulse(units);
    }

    /// <summary>Gives the body <paramref name="force"/> (mass times pixels per second squared) at the world point
    /// <paramref name="point"/> in pixels, or at the centre of mass, during the next
    /// <see cref="PhysicsWorld2D.Update"/> only: it acts in each of that update's steps, so for the time the update
    /// simulates. Forces given before one update add up.</summary>
    /// <exception cref="InvalidOperationException">The body is static, or was removed.</exception>
    /// <exception cref="ArgumentOutOfRangeException">A component is not finite, or the forces given could make the
    /// velocity or spin above <see cref="Units2D.MaxSpeed"/> or <see cref="Units2D.MaxSpin"/> in the next update: the
    /// present speed plus, for each of its up to 10 steps, a sixtieth of the gravity and of the forces over the
    /// mass (the spin likewise with the moments over the inertia).</exception>
    public void Force(Vector2 force, Vector2? point = null)
    {
        ThrowIfStatic();
        var units = Units2D.CheckedImpulse(force, Ppu, nameof(force));
        var at = point is { } p ? Units2D.CheckedUnits(p, Ppu, nameof(point)) : (AVector2?)null;
        ThrowIfRemoved();
        var sum = (Force: _forceSum.Force + units, Torque: _forceSum.Torque + Moment(units, at));
        if (!Units2D.IsFinite(sum.Force) || !float.IsFinite(sum.Torque))
            throw new ArgumentOutOfRangeException(nameof(force), "force is too large for the body's mass.");
        var acceleration = Units2D.Length(sum.Force) / Native.Mass;      // Aether: InvMass * Force, before the step
        var angular = Math.Abs((double)sum.Torque) / CentralInertia();   // Aether: InvI * Torque
        var gravity = Units2D.Length(Units2D.ToUnits(World.Gravity, Ppu));
        const double steps = 10.0 / 60;   // the up to 10 steps of 1/60 s of one update
        Units2D.CheckSpeed(Units2D.Length(Native.LinearVelocity) + steps * (gravity + acceleration),
            Math.Abs(Native.AngularVelocity) + steps * angular, nameof(force));
        _forceSum = sum;
        if (Forces.Count == 0) World.Forced.Add(this);
        Forces.Add((units, at));
    }

    /// <summary>Drops the forces given since the last update.</summary>
    internal void ClearForces()
    {
        Forces.Clear();
        _forceSum = default;
    }

    /// <summary>The moment of <paramref name="amount"/> (units) given at the world point <paramref name="point"/>
    /// about the body's centre of mass; 0 at the centre.</summary>
    float Moment(AVector2 amount, AVector2? point)
    {
        if (point is not { } p) return 0;
        var r = p - Native.WorldCenter;
        return r.X * amount.Y - r.Y * amount.X;
    }

    /// <summary>The body's rotational inertia about its centre of mass, in units (Aether's <c>Inertia</c> is about the
    /// body's origin).</summary>
    double CentralInertia()
    {
        var native = Native;
        var centre = native.LocalCenter;
        return native.Inertia - (double)native.Mass * ((double)centre.X * centre.X + (double)centre.Y * centre.Y);
    }

    /// <summary>Wakes the body, if dynamic, and every dynamic body it has a contact with, so a changed surface acts on
    /// a pair that had fallen asleep (Aether does not wake them: a box asleep on a slope stayed put when its friction
    /// and the contact's were set to 0).</summary>
    void WakeTouching()
    {
        if (!IsStatic) Native.Awake = true;
        for (var edge = Native.ContactList; edge is not null; edge = edge.Next)
            if (edge.Other.BodyType == BodyType.Dynamic) edge.Other.Awake = true;
    }

    void ThrowIfStatic()
    {
        if (IsStatic) throw new InvalidOperationException("a static body cannot be moved this way");
    }

    void ThrowIfRemoved()
    {
        if (IsRemoved) throw new InvalidOperationException("the body was removed");
    }
}

using nkast.Aether.Physics2D.Dynamics;
using AVector2 = nkast.Aether.Physics2D.Common.Vector2;
using Vector2 = System.Numerics.Vector2;

namespace Bolt.Physics;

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
    /// the body.</summary>
    /// <exception cref="InvalidOperationException">The body is static, or was removed.</exception>
    /// <exception cref="ArgumentOutOfRangeException">A component is not finite.</exception>
    public Vector2 Velocity
    {
        get => IsStatic ? Vector2.Zero : Units2D.ToPixels(Native.LinearVelocity, Ppu);
        set
        {
            ThrowIfStatic();
            var units = Units2D.CheckedUnits(value, Ppu, nameof(Velocity));
            ThrowIfRemoved();
            Native.LinearVelocity = units;
            Native.Awake = true;
        }
    }

    /// <summary>Whether a dynamic body has fallen asleep (it rests and costs no step time until something touches
    /// it); always false for a static body.</summary>
    public bool Asleep => !IsStatic && !Native.Awake;

    void ThrowIfStatic()
    {
        if (IsStatic) throw new InvalidOperationException("a static body cannot be moved this way");
    }

    void ThrowIfRemoved()
    {
        if (IsRemoved) throw new InvalidOperationException("the body was removed");
    }
}

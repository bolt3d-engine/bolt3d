using nkast.Aether.Physics2D.Dynamics.Joints;
using AetherJoint = nkast.Aether.Physics2D.Dynamics.Joints.Joint;   // Bolt.Physics.Joint is the 3D joint

namespace Bolt.Physics;

/// <summary>What a <see cref="BodyJoint2D"/> is.</summary>
public enum BodyJointKind
{
    /// <summary>The two bodies turn freely about a shared point, within limits if set.</summary>
    Pin,

    /// <summary>The two bodies keep their distance and their angle to each other.</summary>
    Weld,

    /// <summary>A spring between the two bodies' centres of mass.</summary>
    Spring,
}

/// <summary>A joint between two bodies of a <see cref="PhysicsWorld2D"/>, or a body and the world. Joined bodies never
/// collide with each other.</summary>
public sealed class BodyJoint2D
{
    internal BodyJoint2D(PhysicsWorld2D world, BodyJointKind kind, Body2D body1, Body2D? body2, AetherJoint native)
    {
        World = world;
        Kind = kind;
        Body1 = body1;
        Body2 = body2;
        Native = native;
    }

    /// <summary>The world the joint was made in.</summary>
    public PhysicsWorld2D World { get; }

    /// <summary>A pin, a weld or a spring.</summary>
    public BodyJointKind Kind { get; }

    /// <summary>The first body.</summary>
    public Body2D Body1 { get; }

    /// <summary>The second body; null when <see cref="Body1"/> is joined to the world.</summary>
    public Body2D? Body2 { get; }

    /// <summary>Whether the joint has been removed: by <see cref="PhysicsWorld2D.RemoveJoint"/>, with one of its
    /// bodies, or with its world.</summary>
    public bool IsRemoved { get; internal set; }

    /// <summary>The caller's number for the joint (Bolt.Blitz: its handle); 0 until set.</summary>
    public int Handle { get; set; }

    /// <summary>The Aether joint: its body A is <see cref="Body2"/> (or the world's hidden static body), its body B
    /// <see cref="Body1"/>.</summary>
    internal AetherJoint Native { get; }

    /// <summary>For a pin, how far <see cref="Body1"/> has turned relative to <see cref="Body2"/> (or the world) since
    /// the pin was made, in degrees clockwise on screen, not wrapped; 0 for a weld or a spring.</summary>
    public float Angle => Native is RevoluteJoint pin ? Units2D.ToDegreesTurned(pin.JointAngle) : 0;

    /// <summary>Limits a pin's <see cref="Angle"/> to <paramref name="minDegrees"/> .. <paramref name="maxDegrees"/>:
    /// the degrees <see cref="Body1"/> may turn, clockwise positive, relative to <see cref="Body2"/> (or the world),
    /// from where it was when the pin was made. A bar driven into a limit rests on it; one that reaches it slowly may
    /// stop up to 2 degrees short (see <see cref="Units2D.PinLimits"/>). Wakes the two bodies.</summary>
    /// <exception cref="InvalidOperationException">The joint is not a pin, or was removed.</exception>
    /// <exception cref="ArgumentOutOfRangeException">A limit is not finite.</exception>
    /// <exception cref="ArgumentException"><paramref name="minDegrees"/> is above
    /// <paramref name="maxDegrees"/>.</exception>
    public void SetLimits(float minDegrees, float maxDegrees)
    {
        if (Native is not RevoluteJoint pin) throw new InvalidOperationException("only a pin has limits");
        Units2D.CheckedRadians(minDegrees, nameof(minDegrees));
        Units2D.CheckedRadians(maxDegrees, nameof(maxDegrees));
        if (minDegrees > maxDegrees) throw new ArgumentException("min must not be above max");
        if (IsRemoved) throw new InvalidOperationException("the joint was removed");
        var (lower, upper) = Units2D.PinLimits(minDegrees, maxDegrees);
        pin.LimitEnabled = true;
        pin.SetLimits(lower, upper);
    }
}

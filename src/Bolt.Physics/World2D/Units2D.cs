using AVector2 = nkast.Aether.Physics2D.Common.Vector2;
using Vector2 = System.Numerics.Vector2;

namespace Bolt.Physics;

/// <summary>
/// The conversions between the programmer's units (pixels, pixels per second, degrees clockwise on screen with y down)
/// and Aether's (units of <c>PixelsPerUnit</c> pixels, radians): the only place the scale is applied. Lengths,
/// positions, velocities, accelerations, impulses and forces are divided by the scale (mass is unchanged); angles turn
/// from degrees to radians with the same sign, as Aether's rotation turns clockwise on a y-down screen.
/// </summary>
static class Units2D
{
    /// <summary>Aether's largest move of a body in one step, in units (<c>Settings.MaxTranslation</c>).</summary>
    internal const float MaxTranslation = 2;

    /// <summary>Aether's largest turn of a body in one step, in radians (<c>Settings.MaxRotation</c>, π/2: 90
    /// degrees).</summary>
    internal const float MaxRotation = MathF.PI / 2;

    /// <summary>The largest linear speed a body may be given, in units per second: 1e15. Aether squares the move of a
    /// step (speed / 60) to clamp it to <see cref="MaxTranslation"/>; a square that overflowed would make the clamp's
    /// ratio 0 and stop the body dead, or give NaN. The square of 1e15 (1e30) and of twice it stay comfortably finite.
    /// Any speed up to it is allowed: above Aether's top speed the body simply goes at the top speed.</summary>
    internal const float MaxSpeed = 1e15f;

    /// <summary>The largest spin a body may be given, in radians per second: 1e15, for the same reason as
    /// <see cref="MaxSpeed"/> (Aether squares the turn of a step to clamp it to <see cref="MaxRotation"/>).</summary>
    internal const float MaxSpin = 1e15f;

    /// <summary>The largest size (a side, a radius, a spring's length), in units: 1e15, so that its square (1e30) and
    /// the sums of a few such products, as Aether computes for areas and inertias, stay finite.</summary>
    internal const float MaxSize = 1e15f;

    /// <summary>Refuses a velocity (units per second) or a spin (radians per second) beyond <see cref="MaxSpeed"/> or
    /// <see cref="MaxSpin"/>, or not finite.</summary>
    /// <exception cref="ArgumentOutOfRangeException">Beyond the bound.</exception>
    internal static void CheckSpeed(double speed, double spin, string name)
    {
        if (!(speed <= MaxSpeed) || !(Math.Abs(spin) <= MaxSpin))
            throw new ArgumentOutOfRangeException(name, $"{name} would make the body faster than the physics allows.");
    }

    /// <summary>The length of a vector in units, in double (so a large component does not overflow).</summary>
    internal static double Length(AVector2 v) => Math.Sqrt((double)v.X * v.X + (double)v.Y * v.Y);

    /// <summary>A length (or position, velocity, acceleration, impulse, force) in pixels, in units.</summary>
    internal static float ToUnits(float pixels, float ppu) => pixels / ppu;

    /// <summary>A vector in pixels, in units.</summary>
    internal static AVector2 ToUnits(Vector2 pixels, float ppu) => new(pixels.X / ppu, pixels.Y / ppu);

    /// <summary>A vector in units, in pixels.</summary>
    internal static Vector2 ToPixels(AVector2 units, float ppu) => new(units.X * ppu, units.Y * ppu);

    /// <summary>The fastest a body moves, in pixels per second, at 60 steps a second.</summary>
    internal static float TopSpeed(float ppu) => MaxTranslation * ppu * 60;

    /// <summary>Degrees to radians, the same sign.</summary>
    internal static float ToRadians(float degrees) => degrees * (MathF.PI / 180);

    /// <summary>Radians to degrees in [-180, 180), as <c>EntityYaw</c> reads.</summary>
    internal static float ToDegrees(float radians)
    {
        var d = radians * (180 / MathF.PI);
        return d - 360 * MathF.Floor((d + 180) / 360);
    }

    /// <summary>Radians to degrees, the same sign and not wrapped: how far something has turned.</summary>
    internal static float ToDegreesTurned(float radians) => radians * (180 / MathF.PI);

    /// <summary>A pin's limits in degrees as the radians given to Aether, each end narrowed by
    /// s = clamp((range − 2·slop) / 2, 0, slop), where slop is Aether's angular slop (<c>Settings.AngularSlop</c>, 2
    /// degrees; read only). Aether's limit takes hold only once it is crossed and pushes back only to one slop past it,
    /// so a bar driven into a limit would rest one slop past the asked angle; narrowed, it rests on the asked angle (a
    /// bar that reaches a limit slowly may stop up to one slop short of it). Aether treats a range under 2 slops as
    /// equal limits and locks the pin there, so the narrowing never takes the range below 2 slops: a range of 4 to 8
    /// degrees keeps 4 degrees about its middle, and only an asked range under 4 degrees (equal limits included) locks
    /// the pin, at about the lower limit.</summary>
    internal static (float Lower, float Upper) PinLimits(float minDegrees, float maxDegrees)
    {
        var (min, max) = (ToRadians(minDegrees), ToRadians(maxDegrees));
        var slop = nkast.Aether.Physics2D.Settings.AngularSlop;
        var s = Math.Clamp((max - min - 2 * slop) / 2, 0, slop);
        return (min + s, max - s);
    }

    /// <summary>Whether both components are finite.</summary>
    internal static bool IsFinite(Vector2 v) => float.IsFinite(v.X) && float.IsFinite(v.Y);

    /// <summary>Whether both components are finite.</summary>
    internal static bool IsFinite(AVector2 v) => float.IsFinite(v.X) && float.IsFinite(v.Y);

    /// <summary><paramref name="pixels"/> in units, refused when a component is not finite in pixels or becomes
    /// infinite in units (a huge value at a small scale): nothing that is not finite reaches Aether.</summary>
    /// <exception cref="ArgumentOutOfRangeException">A component is not finite, before or after the conversion.</exception>
    internal static AVector2 CheckedUnits(Vector2 pixels, float ppu, string name)
    {
        var units = ToUnits(pixels, ppu);
        if (!IsFinite(pixels) || !IsFinite(units))
            throw new ArgumentOutOfRangeException(name, $"{name} must be finite.");
        return units;
    }

    /// <summary><paramref name="degrees"/> in radians, refused when not finite.</summary>
    /// <exception cref="ArgumentOutOfRangeException">Not finite.</exception>
    internal static float CheckedRadians(float degrees, string name)
    {
        if (!float.IsFinite(degrees)) throw new ArgumentOutOfRangeException(name, $"{name} must be finite.");
        return ToRadians(degrees);
    }

    /// <summary>A spin in radians per second, in degrees per second, the same sign and not wrapped.</summary>
    internal static float ToDegreesPerSecond(float radiansPerSecond) => radiansPerSecond * (180 / MathF.PI);

    /// <summary>A spin in degrees per second, in radians per second, refused when not finite.</summary>
    /// <exception cref="ArgumentOutOfRangeException">Not finite.</exception>
    internal static float CheckedSpin(float degreesPerSecond, string name) => CheckedRadians(degreesPerSecond, name);

    /// <summary>An impulse (pixels per second times mass) or a force (pixels per second squared times mass), in
    /// units; refused as <see cref="CheckedUnits"/> refuses.</summary>
    /// <exception cref="ArgumentOutOfRangeException">A component is not finite, before or after the conversion.</exception>
    internal static AVector2 CheckedImpulse(Vector2 pixels, float ppu, string name) => CheckedUnits(pixels, ppu, name);
}

using System.Numerics;

namespace Bolt.Audio;

/// <summary>The listener as OpenAL takes it: right-handed coordinates (Z already flipped), the orientation's "at" and
/// "up" vectors, the rolloff every 3D source gets, the doppler factor and the speed of sound in units a second.</summary>
internal readonly record struct AlListener(
    Vector3 Position, Vector3 Velocity, Vector3 At, Vector3 Up, float Rolloff, float DopplerFactor, float SpeedOfSound);

/// <summary>
/// How Blitz3D's 3D sound (FMOD 3) maps onto OpenAL; the formulas are stated on <see cref="Listener"/>.
/// </summary>
internal static class Spatial
{
    /// <summary>FMOD 3's default minimum distance of a sample, in units: OpenAL's AL_REFERENCE_DISTANCE.</summary>
    public const float ReferenceDistance = 1f;

    /// <summary>FMOD 3's default maximum distance of a sample, in units: OpenAL's AL_MAX_DISTANCE.</summary>
    public const float MaxDistance = 1e9f;

    /// <summary>The speed of sound FMOD 3 works with, in metres a second.</summary>
    public const float SpeedOfSound = 340f;

    /// <summary>A left-handed (Blitz3D, FMOD 3) vector in OpenAL's right-handed space: Z flipped.</summary>
    public static Vector3 ToOpenAl(Vector3 v) => new(v.X, v.Y, -v.Z);

    /// <summary>The vector with every component that is NaN or infinite replaced by 0.</summary>
    public static Vector3 Finite(Vector3 v) => new(Finite(v.X), Finite(v.Y), Finite(v.Z));

    private static float Finite(float f) => float.IsFinite(f) ? f : 0;
}

using System.Numerics;

namespace Bolt.Audio;

/// <summary>
/// The ears 3D channels (<see cref="Sound.Play3D"/>) are heard with, one per device (<see cref="AudioDevice.Listener"/>),
/// as Blitz3D's listener over FMOD 3. Coordinates are Blitz3D's left-handed ones: +X right, +Y up, +Z forward.
/// <para>
/// Until anything is set it stands at the origin, still, facing +Z with +Y up, with rolloff, doppler and distance
/// scale 1: FMOD 3's defaults, which is what Blitz3D plays 3D sound against when no listener entity was created.
/// </para>
/// <para>
/// <b>Loudness.</b> A 3D channel's gain is its <see cref="Channel.Volume"/> times
/// <c>min / (min + Rolloff * (clamp(distance, min, max) - min))</c>, where distance is from the listener to the
/// channel's position, min = 1 unit and max = 1e9 units (FMOD 3's default sample distances). So with rolloff 1 the
/// gain is 1 up to 1 unit away and <c>1 / distance</c> beyond (half at 2 units, a tenth at 10); with rolloff 2 it is
/// <c>1 / (2 * distance - 1)</c>; with rolloff 0 distance makes no difference. On OpenAL this is
/// AL_INVERSE_DISTANCE_CLAMPED with AL_REFERENCE_DISTANCE 1, AL_MAX_DISTANCE 1e9 and each 3D source's
/// AL_ROLLOFF_FACTOR = <see cref="Rolloff"/>.
/// </para>
/// <para>
/// <b>Doppler.</b> AL_DOPPLER_FACTOR = <see cref="Doppler"/>, and AL_SPEED_OF_SOUND = 340 * <see cref="DistanceScale"/>
/// units a second (FMOD 3's 340 m/s, with <see cref="DistanceScale"/> units to the metre). Velocities are taken as
/// units a second. <see cref="DistanceScale"/> changes doppler only, never loudness, as in FMOD 3.
/// </para>
/// <para>
/// <b>Handedness.</b> OpenAL is right-handed, so the Z of every position, velocity and of the listener's forward and up
/// is negated on the way to it; left and right are as a Blitz3D program expects.
/// </para>
/// <para>
/// Every vector is cleaned on the way in: a NaN or infinite component becomes 0 (a velocity computed over an elapsed
/// time of 0 is harmless). A forward of zero length means +Z, an up of zero length means +Y; an up along the forward
/// is replaced by +Y (or by -Z when facing straight up or down) so the orientation stays defined. Forward and up are
/// normalised. Changes reach the sound system at once, under the device's lock, from any thread; on a closed device
/// they are kept and reach nothing.
/// </para>
/// </summary>
public sealed class Listener
{
    private readonly AudioDevice _device;
    private Vector3 _position, _velocity, _forward = Vector3.UnitZ, _up = Vector3.UnitY;
    private float _rolloff = 1, _doppler = 1, _distanceScale = 1;

    internal Listener(AudioDevice device) => _device = device;

    /// <summary>Where the listener is.</summary>
    public Vector3 Position
    {
        get => Read(() => _position);
        set => Change(() => _position = Spatial.Finite(value));
    }

    /// <summary>How fast the listener moves, in units a second (for doppler).</summary>
    public Vector3 Velocity
    {
        get => Read(() => _velocity);
        set => Change(() => _velocity = Spatial.Finite(value));
    }

    /// <summary>The direction the listener faces, normalised; +Z to begin with.</summary>
    public Vector3 Forward
    {
        get => Read(() => _forward);
        set => Change(() => _forward = Direction(value, Vector3.UnitZ));
    }

    /// <summary>The listener's up, normalised and never along <see cref="Forward"/>; +Y to begin with.</summary>
    public Vector3 Up
    {
        get => Read(() => Orient(_forward, _up));
        set => Change(() => _up = Direction(value, Vector3.UnitY));
    }

    /// <summary>How fast loudness falls with distance (FMOD 3's rolloff factor): 1, the start value, is the real world's
    /// inverse distance; 0 turns attenuation off. NaN or infinity counts as 1, below 0 as 0.</summary>
    public float Rolloff
    {
        get => Read(() => _rolloff);
        set => Change(() => _rolloff = Factor(value));
    }

    /// <summary>How strong the doppler shift is (FMOD 3's doppler factor): 1 as in the real world, 0 for none. NaN or
    /// infinity counts as 1, below 0 as 0.</summary>
    public float Doppler
    {
        get => Read(() => _doppler);
        set => Change(() => _doppler = Factor(value));
    }

    /// <summary>Units to the metre (FMOD 3's distance factor): only the speed of sound, so doppler, depends on it. 1 to
    /// begin with; a value that is not a positive number counts as 1.</summary>
    public float DistanceScale
    {
        get => Read(() => _distanceScale);
        set => Change(() => _distanceScale = float.IsFinite(value) && value > 0 ? value : 1);
    }

    /// <summary>Sets where the listener is, how it moves and which way it faces, in one go (what a game does each
    /// frame). The same cleaning applies as for each property.</summary>
    public void Set(Vector3 position, Vector3 velocity, Vector3 forward, Vector3 up) => Change(() =>
    {
        _position = Spatial.Finite(position);
        _velocity = Spatial.Finite(velocity);
        _forward = Direction(forward, Vector3.UnitZ);
        _up = Direction(up, Vector3.UnitY);
    });

    /// <summary>The listener in OpenAL's terms. Call holding the device's lock.</summary>
    internal AlListener ToOpenAl() => new(
        Spatial.ToOpenAl(_position),
        Spatial.ToOpenAl(_velocity),
        Spatial.ToOpenAl(_forward),
        Spatial.ToOpenAl(Orient(_forward, _up)),
        _rolloff,
        _doppler,
        MathF.Min(Spatial.SpeedOfSound * _distanceScale, float.MaxValue));

    private T Read<T>(Func<T> read)
    {
        lock (_device.Gate) return read();
    }

    private void Change(Action change)
    {
        lock (_device.Gate)
        {
            change();
            _device.PushListener();
        }
    }

    private static float Factor(float value) => float.IsFinite(value) ? Math.Max(value, 0) : 1;

    private static Vector3 Direction(Vector3 value, Vector3 fallback)
    {
        var v = Spatial.Finite(value);
        var length = v.Length();
        return length > 1e-6f && float.IsFinite(length) ? v / length : fallback;
    }

    /// <summary>The up to use with <paramref name="forward"/>: <paramref name="up"/>, unless it lies along the forward.</summary>
    private static Vector3 Orient(Vector3 forward, Vector3 up)
    {
        if (Vector3.Cross(forward, up).Length() > 1e-3f) return up;
        return MathF.Abs(forward.Y) < 0.99f ? Vector3.UnitY : -Vector3.UnitZ;
    }
}

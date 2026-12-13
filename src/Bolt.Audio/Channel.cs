using System.Numerics;

namespace Bolt.Audio;

/// <summary>
/// One playing of a sound, from <see cref="Sound.Play"/>, or of streamed music, from <see cref="Music.Play"/>. Once it
/// has finished (played to its end, been stopped, lost its voice to a newer sound, or its sound was disposed) it stays
/// finished: <see cref="IsPlaying"/> is false and every command does nothing. Keeping a channel after that is harmless; there is nothing to dispose.
/// </summary>
public sealed class Channel
{
    private readonly AudioDevice _device;
    private int _pitch;
    private float _volume, _pan, _lowPass, _highPass, _reverb;

    internal Channel(AudioDevice device, Sound? sound, int source, ChannelStart start, long order, bool is3D = false)
    {
        Is3D = is3D;
        _device = device;
        Sound = sound;
        Source = source;
        Loop = start.Loop;
        Order = order;
        _pitch = start.Pitch;
        _volume = start.Volume;
        _pan = is3D ? 0 : start.Pan;
        _reverb = start.Reverb;
    }

    /// <summary>True for a channel from <see cref="Sound.Play3D"/>: placed in the world and heard through the
    /// <see cref="AudioDevice.Listener"/>, rather than panned between the speakers.</summary>
    public bool Is3D { get; }

    /// <summary>The backend source this channel plays on; -1 once it has finished.</summary>
    internal int Source { get; private set; }

    /// <summary>The sound playing; null for streamed music.</summary>
    internal Sound? Sound { get; }

    internal bool Loop { get; }

    /// <summary>When the channel started, counting plays on its device: smaller is older.</summary>
    internal long Order { get; }

    /// <summary>True from the start until the sound has played to its end or the channel was stopped. A paused channel
    /// is still playing, and so is one held still at a pitch of 0.</summary>
    public bool IsPlaying => _device.IsPlaying(this);

    /// <summary>Playback rate in hertz: the sound's sample rate plays it as recorded, double that an octave up and twice
    /// as fast. At 0 or below the channel holds still, silent, until a rate above 0 is set; it does not end meanwhile.</summary>
    public int Pitch
    {
        get => _pitch;
        set
        {
            if (_device.Control(this, (backend, source) => backend.SetPitch(source, value))) _pitch = value;
        }
    }

    /// <summary>Loudness from 0 (silent) to 1 (as recorded); values outside are clamped and NaN counts as 0.</summary>
    public float Volume
    {
        get => _volume;
        set
        {
            var volume = ClampVolume(value);
            if (_device.Control(this, (backend, source) => backend.SetVolume(source, volume))) _volume = volume;
        }
    }

    /// <summary>
    /// Position between the speakers from -1 (left) through 0 (centre) to 1 (right); values outside are clamped and NaN
    /// counts as 0. A mono sound is placed at that angle. A stereo sound keeps both its channels audible and turns them
    /// together: at 1 both come from the right, at -1 both from the left (on OpenAL Soft through AL_EXT_STEREO_ANGLES;
    /// without that extension pan does nothing to stereo sounds). A 3D channel (<see cref="Is3D"/>) ignores pan, as
    /// FMOD 3 does: it is placed by its position, its pan stays 0 and setting it does nothing.
    /// </summary>
    public float Pan
    {
        get => _pan;
        set
        {
            if (Is3D) return;
            var pan = ClampPan(value);
            if (_device.Control(this, (backend, source) => backend.SetPan(source, pan))) _pan = pan;
        }
    }

    /// <summary>Muffling, from 0 (none) to 1 (the most): the high frequencies are turned down. Values outside are
    /// clamped and NaN counts as 0.</summary>
    public float LowPass
    {
        get => _lowPass;
        set => SetEffects(ClampVolume(value), _highPass, _reverb);
    }

    /// <summary>Thinning, from 0 (none) to 1 (the most): the low frequencies are turned down.</summary>
    public float HighPass
    {
        get => _highPass;
        set => SetEffects(_lowPass, ClampVolume(value), _reverb);
    }

    /// <summary>How much of the channel goes into the world reverb (<see cref="AudioDevice.SetReverb"/>), 0..1.</summary>
    public float ReverbSend
    {
        get => _reverb;
        set => SetEffects(_lowPass, _highPass, ClampVolume(value));
    }

    private void SetEffects(float lowPass, float highPass, float reverb)
    {
        if (_device.Control(this, (backend, source) => backend.SetEffects(source, lowPass, highPass, reverb)))
            (_lowPass, _highPass, _reverb) = (lowPass, highPass, reverb);
    }

    /// <summary>
    /// Moves a 3D channel: where its sound comes from and how fast it moves, in units a second (for doppler), in
    /// Blitz3D's left-handed coordinates; a NaN or infinite component counts as 0. Does nothing to a 2D channel or one
    /// that has finished. See <see cref="Listener"/> for how position becomes loudness and direction.
    /// </summary>
    public void SetPosition(Vector3 position, Vector3 velocity)
    {
        if (!Is3D) return;
        var at = Spatial.ToOpenAl(Spatial.Finite(position));
        var moving = Spatial.ToOpenAl(Spatial.Finite(velocity));
        _device.Control(this, (backend, source) => backend.SetPosition(source, at, moving));
    }

    /// <summary>Ends the channel at once.</summary>
    public void Stop() => _device.Stop(this);

    /// <summary>Holds the channel where it is; <see cref="Resume"/> carries on from there.</summary>
    public void Pause()
    {
        _device.Control(this, (backend, source) => backend.Pause(source));
    }

    /// <summary>Carries on after <see cref="Pause"/>; does nothing to a channel that is not paused.</summary>
    public void Resume()
    {
        _device.Control(this, (backend, source) => backend.Resume(source));
    }

    /// <summary>Marks the channel finished; its source now belongs to the device again.</summary>
    internal void Detach() => Source = -1;

    internal static float ClampVolume(float volume) => float.IsNaN(volume) ? 0 : Math.Clamp(volume, 0, 1);

    internal static float ClampPan(float pan) => float.IsNaN(pan) ? 0 : Math.Clamp(pan, -1, 1);
}

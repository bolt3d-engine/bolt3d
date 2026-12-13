using System.Numerics;

namespace Bolt.Audio;

/// <summary>How a channel starts: whether it loops, its pitch in hertz (always above 0), volume 0..1, pan -1..1 and how
/// much of it goes into the world reverb, 0..1. A channel always starts unfiltered.</summary>
internal readonly record struct ChannelStart(bool Loop, int Pitch, float Volume, float Pan, float Reverb = 1);

/// <summary>
/// What <see cref="AudioDevice"/> needs from a sound system: buffers of decoded sound, and sources that play one buffer
/// each, or a queue of buffers for streamed music. Ids are the backend's own; the device decides which source plays
/// what. Calls come from more than one thread but never at the same time: the device makes every one under its lock.
/// </summary>
internal interface IAudioBackend : IDisposable
{
    /// <summary>Copies the sound into a new buffer; -1 when the backend could not make one.</summary>
    int CreateBuffer(PcmAudio audio);

    /// <summary>Frees a buffer, first stopping and emptying any source still holding it.</summary>
    void DeleteBuffer(int buffer);

    /// <summary>A new source; -1 when the backend has no more.</summary>
    int CreateSource();

    /// <summary>Starts the buffer from its beginning on the source, which is stopped first if it was playing.</summary>
    void Start(int source, int buffer, ChannelStart start);

    void Stop(int source);

    /// <summary>Holds the source where it is; it is not finished while paused.</summary>
    void Pause(int source);

    /// <summary>Carries on after <see cref="Pause"/>; does nothing to a source that is not paused.</summary>
    void Resume(int source);

    /// <summary>Playback rate in hertz. At 0 or below the source holds still without finishing until a rate above 0 is
    /// set (a frequency of 0 does not advance).</summary>
    void SetPitch(int source, int hertz);

    void SetVolume(int source, float volume);

    void SetPan(int source, float pan);

    /// <summary>True once the source has played to its end or was stopped (or never started). A stream source has
    /// played to its end only once <see cref="EndStream"/> was called and everything queued has played; a stream that
    /// has run dry before that is waiting, not finished.</summary>
    bool IsFinished(int source);

    /// <summary>Gets the source ready to play a stream of 16-bit sound in the given format, stopping whatever it played.
    /// Nothing sounds until the first <see cref="QueueStream"/>. The source itself never loops (the stream does).</summary>
    void StartStream(int source, int channels, int sampleRate, ChannelStart start);

    /// <summary>How many more buffers the stream source takes now, at most <see cref="AudioDevice.StreamQueueLength"/>
    /// (buffers that have played are let go first); 0 for a source that is not streaming.</summary>
    int StreamSpace(int source);

    /// <summary>Copies whole frames of interleaved samples into a new buffer at the end of the source's queue, and sets
    /// the source going again if it had run dry (unless it is paused or held still).</summary>
    void QueueStream(int source, ReadOnlySpan<short> samples);

    /// <summary>No more buffers will come: the source finishes once its queue has played.</summary>
    void EndStream(int source);

    /// <summary>False when the sound system cannot filter or reverberate; the two calls below then do nothing.</summary>
    bool HasEffects { get; }

    /// <summary>The source's filters (0 none .. 1 the most) and how much of it goes into the world reverb (0..1). The
    /// filters apply to what goes into the reverb as well.</summary>
    void SetEffects(int source, float lowPass, float highPass, float reverb);

    /// <summary>The world reverb: a name from <see cref="ReverbNames.All"/>, or "" for none, and its loudness 0..1.</summary>
    void SetReverb(string preset, float mix);

    /// <summary>Silences everything without stopping anything.</summary>
    bool Muted { set; }

    /// <summary>The listener 3D sources are heard with, already in OpenAL's terms; its rolloff applies to every 3D
    /// source, those playing included. The distance model is inverse distance, clamped.</summary>
    void SetListener(AlListener listener);

    /// <summary>Starts a mono buffer from its beginning as a 3D source at <paramref name="position"/> moving at
    /// <paramref name="velocity"/> (OpenAL coordinates), heard relative to the listener with reference distance
    /// <see cref="Spatial.ReferenceDistance"/>, maximum distance <see cref="Spatial.MaxDistance"/> and the listener's
    /// rolloff. <paramref name="start"/>'s pan is not used. A later <see cref="Start"/> or <see cref="StartStream"/> on
    /// the source makes it a 2D source again (listener-relative, no attenuation, placed by pan).</summary>
    void Start3D(int source, int buffer, ChannelStart start, Vector3 position, Vector3 velocity);

    /// <summary>Moves a 3D source (OpenAL coordinates); does nothing to a 2D source.</summary>
    void SetPosition(int source, Vector3 position, Vector3 velocity);
}

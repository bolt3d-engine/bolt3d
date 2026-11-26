namespace Bolt.Audio;

/// <summary>How a channel starts: whether it loops, its pitch in hertz (always above 0), volume 0..1 and pan -1..1.</summary>
internal readonly record struct ChannelStart(bool Loop, int Pitch, float Volume, float Pan);

/// <summary>
/// What <see cref="AudioDevice"/> needs from a sound system: buffers of decoded sound, and sources that play one buffer
/// each. Ids are the backend's own; the device decides which source plays what. All calls come from one thread.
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

    /// <summary>True once the source has played to its end or was stopped (or never started).</summary>
    bool IsFinished(int source);

    /// <summary>Silences everything without stopping anything.</summary>
    bool Muted { set; }
}

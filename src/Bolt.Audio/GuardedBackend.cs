using System.Numerics;

namespace Bolt.Audio;

/// <summary>
/// The device's only way to the backend: every call is made inside a catch, so that a sound system failing in the middle
/// of a session (a native error, a driver gone) never escapes as an exception. A call that fails gives the answer that
/// means "nothing happened": no buffer, no source, a source that has finished.
/// </summary>
internal sealed class GuardedBackend(IAudioBackend inner)
{
    public IAudioBackend Inner => inner;

    public int CreateBuffer(PcmAudio audio) => Try(() => inner.CreateBuffer(audio), -1);

    public void DeleteBuffer(int buffer) => Try(() => inner.DeleteBuffer(buffer));

    public int CreateSource() => Try(inner.CreateSource, -1);

    /// <summary>False when the backend failed to start the source.</summary>
    public bool Start(int source, int buffer, ChannelStart start) => Try(() => inner.Start(source, buffer, start));

    public void Stop(int source) => Try(() => inner.Stop(source));

    public void Pause(int source) => Try(() => inner.Pause(source));

    public void Resume(int source) => Try(() => inner.Resume(source));

    public void SetPitch(int source, int hertz) => Try(() => inner.SetPitch(source, hertz));

    public void SetVolume(int source, float volume) => Try(() => inner.SetVolume(source, volume));

    public void SetPan(int source, float pan) => Try(() => inner.SetPan(source, pan));

    /// <summary>True also when the backend cannot say: a source nobody can ask about plays nothing.</summary>
    public bool IsFinished(int source) => Try(() => inner.IsFinished(source), true);

    /// <summary>False when the backend failed to make the source ready.</summary>
    public bool StartStream(int source, int channels, int sampleRate, ChannelStart start) =>
        Try(() => inner.StartStream(source, channels, sampleRate, start));

    /// <summary>-1 when the backend failed: unlike 0 ("no room now"), nothing more can be queued on the source.</summary>
    public int StreamSpace(int source) => Try(() => inner.StreamSpace(source), -1);

    /// <summary>False when the backend failed to queue the samples.</summary>
    public bool QueueStream(int source, ReadOnlySpan<short> samples)
    {
        try
        {
            inner.QueueStream(source, samples);
            return true;
        }
        catch (Exception)
        {
            // Deliberately broad, as above.
            return false;
        }
    }

    public void EndStream(int source) => Try(() => inner.EndStream(source));

    public bool HasEffects => Try(() => inner.HasEffects, false);

    public void SetEffects(int source, float lowPass, float highPass, float reverb) =>
        Try(() => inner.SetEffects(source, lowPass, highPass, reverb));

    public void SetReverb(string preset, float mix) => Try(() => inner.SetReverb(preset, mix));

    public void SetMuted(bool muted) => Try(() => inner.Muted = muted);

    public void SetListener(AlListener listener) => Try(() => inner.SetListener(listener));

    /// <summary>False when the backend failed to start the source.</summary>
    public bool Start3D(int source, int buffer, ChannelStart start, Vector3 position, Vector3 velocity) =>
        Try(() => inner.Start3D(source, buffer, start, position, velocity));

    public void SetPosition(int source, Vector3 position, Vector3 velocity) =>
        Try(() => inner.SetPosition(source, position, velocity));

    public void Dispose() => Try(inner.Dispose);

    private static bool Try(Action call)
    {
        try
        {
            call();
            return true;
        }
        catch (Exception)
        {
            // Deliberately broad: whatever the sound system throws, the program carries on in silence.
            return false;
        }
    }

    private static T Try<T>(Func<T> call, T failed)
    {
        try
        {
            return call();
        }
        catch (Exception)
        {
            // Deliberately broad, as above.
            return failed;
        }
    }
}

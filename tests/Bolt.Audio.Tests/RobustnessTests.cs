namespace Bolt.Audio.Tests;

/// <summary>A backend that works until <see cref="Broken"/> is set, then throws from every call, as a native library
/// failing in the middle of a session would.</summary>
internal sealed class ThrowingBackend : IAudioBackend
{
    private readonly NullAudioBackend _inner = new(manualClock: true);

    public bool Broken { get; set; }

    public bool Disposed { get; private set; }

    private T Call<T>(Func<T> call) => Broken ? throw new InvalidOperationException("native failure") : call();

    private void Call(Action call)
    {
        if (Broken) throw new InvalidOperationException("native failure");
        call();
    }

    public int CreateBuffer(PcmAudio audio) => Call(() => _inner.CreateBuffer(audio));
    public void DeleteBuffer(int buffer) => Call(() => _inner.DeleteBuffer(buffer));
    public int CreateSource() => Call(_inner.CreateSource);
    public void Start(int source, int buffer, ChannelStart start) => Call(() => _inner.Start(source, buffer, start));
    public void Stop(int source) => Call(() => _inner.Stop(source));
    public void Pause(int source) => Call(() => _inner.Pause(source));
    public void Resume(int source) => Call(() => _inner.Resume(source));
    public void SetPitch(int source, int hertz) => Call(() => _inner.SetPitch(source, hertz));
    public void SetVolume(int source, float volume) => Call(() => _inner.SetVolume(source, volume));
    public void SetPan(int source, float pan) => Call(() => _inner.SetPan(source, pan));
    public bool IsFinished(int source) => Call(() => _inner.IsFinished(source));
    public void StartStream(int source, int channels, int sampleRate, ChannelStart start) =>
        Call(() => _inner.StartStream(source, channels, sampleRate, start));
    public int StreamSpace(int source) => Call(() => _inner.StreamSpace(source));
    public void QueueStream(int source, ReadOnlySpan<short> samples)
    {
        if (Broken) throw new InvalidOperationException("native failure");
        _inner.QueueStream(source, samples);
    }
    public void EndStream(int source) => Call(() => _inner.EndStream(source));
    public bool Muted { set => Call(() => _inner.Muted = value); }

    public void Dispose()
    {
        Disposed = true;
        Call(_inner.Dispose);
    }
}

public sealed class RobustnessTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "bolt-audio-tests-" + Guid.NewGuid().ToString("N"));

    public RobustnessTests() => Directory.CreateDirectory(_folder);

    public void Dispose()
    {
        Directory.Delete(_folder, recursive: true);
        TestAudio.UseNull();
    }

    private static ThrowingBackend UseThrowing()
    {
        var backend = new ThrowingBackend();
        AudioDevice.UseBackend(() => backend, streamThread: false);
        return backend;
    }

    [Fact]
    public void A_file_larger_than_the_cap_fails_to_load_without_reading_it()
    {
        TestAudio.UseNull();
        var path = Path.Combine(_folder, "huge.wav");
        using (var file = File.Create(path))
        {
            file.Write(Wav.Silence(0.01));
            file.SetLength(Sound.MaxFileBytes + 1); // the file system fills the rest with zeros without writing them
        }

        var before = GC.GetAllocatedBytesForCurrentThread();
        Assert.Null(Sound.Load(path));
        Assert.True(GC.GetAllocatedBytesForCurrentThread() - before < 1_000_000);
    }

    [Fact]
    public void A_backend_that_fails_mid_session_never_throws_out_of_play_or_load()
    {
        var backend = UseThrowing();
        var path = Path.Combine(_folder, "a.wav");
        File.WriteAllBytes(path, Wav.Silence(0.5));
        using var sound = Sound.Load(path);
        Assert.NotNull(sound);
        var playing = sound.Play();
        Assert.True(playing.IsPlaying);

        backend.Broken = true;
        Assert.Null(Sound.Load(path));
        var channel = sound.Play();
        Assert.False(channel.IsPlaying);
        channel.Pitch = 100;
        channel.Volume = 0.5f;
        channel.Pan = 0.5f;
        channel.Pause();
        channel.Resume();
        channel.Stop();

        // A channel started before the failure: asking whether it plays fails, so it counts as finished.
        Assert.False(playing.IsPlaying);
        playing.Stop();
        AudioDevice.Default.Mute = true;
        sound.Dispose();
        AudioDevice.Default.Dispose();
        Assert.True(backend.Disposed);
    }

    [Fact]
    public void A_backend_that_fails_when_starting_gives_a_finished_channel()
    {
        var backend = UseThrowing();
        using var sound = TestAudio.Sound(0.5);
        backend.Broken = true;
        var channel = sound.Play();
        backend.Broken = false;
        Assert.False(channel.IsPlaying);
        Assert.True(sound.Play().IsPlaying); // the device carries on once the backend answers again
    }

    [Fact]
    public void A_free_source_is_taken_without_asking_every_playing_source()
    {
        var backend = TestAudio.UseNull();
        using var loop = TestAudio.Sound(0.5);
        loop.Loop = true;
        var channels = Enumerable.Range(0, 100).Select(_ => loop.Play()).ToList();
        channels[50].Stop();

        var before = backend.IsFinishedCalls;
        var next = loop.Play();
        Assert.True(backend.IsFinishedCalls - before <= 2, $"{backend.IsFinishedCalls - before} sources polled");
        Assert.Equal(100, backend.SourcesCreated);
        Assert.True(next.IsPlaying);
    }

    [Fact]
    public void A_disposed_device_is_silent_and_inert()
    {
        var backend = TestAudio.UseNull();
        using var sound = TestAudio.Sound(0.5);
        var channel = sound.Play();
        var device = AudioDevice.Default;

        device.Dispose();
        Assert.False(channel.IsPlaying);
        Assert.Equal(NullSourceState.Stopped, backend.GetSource(0).State);
        Assert.False(device.IsAvailable);
        Assert.False(sound.Play().IsPlaying);
        var path = Path.Combine(_folder, "a.wav");
        File.WriteAllBytes(path, Wav.Silence(0.1));
        Assert.Null(Sound.Load(path));
        device.Mute = true;
        device.Dispose(); // twice is fine
    }

    [Fact]
    public void Closing_at_process_exit_never_throws_even_when_the_backend_does()
    {
        var backend = UseThrowing();
        using var sound = TestAudio.Sound(0.5);
        sound.Play();
        backend.Broken = true;
        AudioDevice.CloseAtExit();
        Assert.True(backend.Disposed);
    }
}

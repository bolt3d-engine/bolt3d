namespace Bolt.Audio.Tests;

/// <summary>A backend that works until <see cref="Broken"/> is set, then throws from every call, as a native library
/// failing in the middle of a session would.</summary>
internal sealed class ThrowingBackend : IAudioBackend
{
    private readonly NullAudioBackend _inner = new(manualClock: true);

    public bool Broken { get; set; }

    public bool Disposed { get; private set; }

    /// <summary>Makes only <see cref="StreamSpace"/> throw, as OpenAL failing to unqueue played buffers does.</summary>
    public bool StreamSpaceBroken { get; set; }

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
    public int StreamSpace(int source) =>
        StreamSpaceBroken ? throw new InvalidOperationException("unqueueing stream buffers failed") : Call(() => _inner.StreamSpace(source));

    /// <summary>Moves the silent clock on.</summary>
    public void Advance(double seconds) => _inner.Advance(seconds);
    public void QueueStream(int source, ReadOnlySpan<short> samples)
    {
        if (Broken) throw new InvalidOperationException("native failure");
        _inner.QueueStream(source, samples);
    }
    public void EndStream(int source) => Call(() => _inner.EndStream(source));
    public bool Muted { set => Call(() => _inner.Muted = value); }
    public bool HasEffects => Call(() => _inner.HasEffects);
    public void SetEffects(int source, float lowPass, float highPass, float reverb) =>
        Call(() => _inner.SetEffects(source, lowPass, highPass, reverb));
    public void SetReverb(string preset, float mix) => Call(() => _inner.SetReverb(preset, mix));
    public void SetListener(AlListener listener) => Call(() => _inner.SetListener(listener));
    public void Start3D(int source, int buffer, ChannelStart start, System.Numerics.Vector3 position, System.Numerics.Vector3 velocity) =>
        Call(() => _inner.Start3D(source, buffer, start, position, velocity));
    public void SetPosition(int source, System.Numerics.Vector3 position, System.Numerics.Vector3 velocity) =>
        Call(() => _inner.SetPosition(source, position, velocity));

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
    public void Music_whose_queue_can_no_longer_be_asked_about_ends_and_lets_its_file_go()
    {
        var backend = UseThrowing();
        // An Ogg file, looping: it is streamed from disk and its decoder holds it open for as long as it plays (a WAV is
        // read into memory and closed when it is opened, and would show nothing here).
        var path = Path.Combine(_folder, "tone.ogg");
        File.Copy(Tones.Ogg, path);
        var channel = Music.Play(path, loop: true)!;
        Assert.True(channel.IsPlaying);
        Assert.True(TestAudio.HeldOpen(path)); // held open while it plays
        if (OperatingSystem.IsWindows())
            Assert.Throws<IOException>(() => File.Delete(path)); // which on Windows also keeps it from being deleted

        backend.StreamSpaceBroken = true;
        AudioDevice.Default.PumpStreams();
        lock (AudioDevice.Default.Gate) backend.Advance(2); // what was queued (1 s) has played
        AudioDevice.Default.PumpStreams();
        Assert.False(channel.IsPlaying);
        Assert.False(TestAudio.HeldOpen(path));
        File.Delete(path); // throws on Windows while the decoder still holds the file open
    }

    [Fact]
    public void A_stereo_sounds_mono_mix_is_decoded_outside_the_device_lock()
    {
        TestAudio.UseNull();
        var device = AudioDevice.Default;
        var audio = new PcmAudio(2, 8000, new short[2 * 800]);
        bool? locked = null;
        using var sound = Sound.FromPcm(audio, () =>
        {
            locked = Monitor.IsEntered(device.Gate);
            return audio;
        });

        var channel = sound.Play3D(default, default);
        Assert.True(channel.IsPlaying);
        Assert.False(locked); // decoding a long file under the lock would starve the music refill thread
        Assert.True(sound.Play3D(default, default).IsPlaying);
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

    /// <summary>Gives four chunks of silence at once, then blocks in its next read until released.</summary>
    private sealed class BlockingDecoder : IAudioDecoder
    {
        private int _reads;

        public ManualResetEventSlim Entered { get; } = new();
        public ManualResetEventSlim Release { get; } = new();
        public int Disposals { get; private set; }
        public bool ReadAfterDispose { get; private set; }

        public int Channels => 1;
        public int SampleRate => 8000;

        public int Read(Span<short> samples)
        {
            if (Disposals > 0) ReadAfterDispose = true;
            if (++_reads > AudioDevice.StreamQueueLength)
            {
                Entered.Set();
                Release.Wait(TimeSpan.FromSeconds(10));
            }
            samples.Clear();
            return samples.Length;
        }

        public void Rewind() { }
        public void Dispose() => Disposals++;
    }

    [Fact]
    public void A_close_that_times_out_leaves_the_threads_streams_alone_and_a_later_dispose_finishes_the_job()
    {
        AudioDevice.UseBackend(() => new NullAudioBackend(manualClock: true), streamThread: true);
        var device = AudioDevice.Default;
        var backend = (NullAudioBackend)device.Backend;
        var decoder = new BlockingDecoder();
        var channel = Music.Play(device, decoder, loop: true);
        Assert.NotNull(channel);
        lock (device.Gate) backend.Advance(0.3); // one buffer played: the thread decodes the next and blocks
        Assert.True(decoder.Entered.Wait(TimeSpan.FromSeconds(5)), "the refill thread never asked for more");

        Assert.True(device.Close(TimeSpan.FromMilliseconds(50)));
        Assert.True(device.IsClosed);
        Assert.False(channel.IsPlaying);
        Assert.Equal(0, decoder.Disposals); // the thread is still inside it: not disposed under its feet
        Assert.True(device.StreamThreadRunning);

        decoder.Release.Set();
        device.Dispose(); // joins this time, then lets go of what is left
        Assert.False(device.StreamThreadRunning);
        Assert.Equal(1, decoder.Disposals);
        Assert.False(decoder.ReadAfterDispose);
    }

    [Fact]
    public void Music_started_after_the_device_closed_starts_no_thread()
    {
        AudioDevice.UseBackend(() => new NullAudioBackend(manualClock: true), streamThread: true);
        var device = AudioDevice.Default;
        device.Dispose();
        var decoder = new BlockingDecoder();
        var channel = Music.Play(device, decoder, loop: true);
        Assert.False(channel?.IsPlaying ?? false);
        Assert.False(device.StreamThreadRunning);
        Assert.Equal(1, decoder.Disposals);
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

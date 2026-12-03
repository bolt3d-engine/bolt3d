namespace Bolt.Audio.Tests;

/// <summary>A decoder of silence that gives <paramref name="frames"/> frames, then throws on the next read.</summary>
internal sealed class FailingDecoder(int frames, int rate = 8000) : IAudioDecoder
{
    private int _left = frames;

    public int Channels => 1;
    public int SampleRate => rate;
    public bool Disposed { get; private set; }

    public int Read(Span<short> samples)
    {
        if (_left == 0) throw new InvalidDataException("broken frame");
        var n = Math.Min(_left, samples.Length);
        samples[..n].Clear();
        _left -= n;
        return n;
    }

    public void Rewind() => throw new InvalidDataException("cannot rewind");

    public void Dispose() => Disposed = true;
}

public sealed class MusicTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "bolt-audio-tests-" + Guid.NewGuid().ToString("N"));

    public MusicTests() => Directory.CreateDirectory(_folder);

    public void Dispose()
    {
        TestAudio.UseNull(); // closes whatever device the test left, so files are let go
        Directory.Delete(_folder, recursive: true);
    }

    private string Write(string name, byte[] bytes)
    {
        var path = Path.Combine(_folder, name);
        File.WriteAllBytes(path, bytes);
        return path;
    }

    private string Copy(string file) => Write(Path.GetFileName(file), File.ReadAllBytes(file));

    /// <summary>Moves the clock on in small steps, refilling streams after each, as the device's thread would.</summary>
    private static void Run(NullAudioBackend backend, double seconds, double step = 0.05)
    {
        for (var t = 0.0; t < seconds - 1e-9; t += step)
        {
            backend.Advance(step);
            AudioDevice.Default.PumpStreams();
        }
    }

    [Fact]
    public void A_streamed_wav_plays_for_its_length_then_finishes()
    {
        var backend = TestAudio.UseNull();
        var channel = Music.Play(Write("three.wav", Wav.Silence(3.0)));
        Assert.NotNull(channel);
        Assert.Null(Music.LastError);
        Assert.True(channel.IsPlaying);
        Assert.True(backend.GetSource(channel.Source).Streaming);

        Run(backend, 2.9);
        Assert.True(channel.IsPlaying);
        Run(backend, 0.2);
        Assert.False(channel.IsPlaying);
        Assert.Equal(3 * 8000, backend.GetSource(0).FramesQueued);
    }

    [Fact]
    public void The_queue_holds_a_few_short_buffers_not_the_whole_file()
    {
        var backend = TestAudio.UseNull();
        var channel = Music.Play(Write("three.wav", Wav.Silence(3.0)))!;
        var source = backend.GetSource(channel.Source);
        Assert.Equal(AudioDevice.StreamQueueLength, source.QueuedBuffers);
        Assert.Equal(AudioDevice.StreamQueueLength * 2000, source.FramesQueued); // 0.25 s each at 8000 Hz
    }

    [Theory]
    [InlineData("tone440.mp3", Tones.Mp3Frames, 44100)]
    [InlineData("tone880.ogg", Tones.OggFrames, 22050)]
    public void Streamed_mp3_and_ogg_play_for_their_length(string name, int frames, int rate)
    {
        var backend = TestAudio.UseNull();
        var channel = Music.Play(Path.Combine(AppContext.BaseDirectory, "Data", name))!;
        var seconds = (double)frames / rate;
        Run(backend, seconds - 0.02, 0.01);
        Assert.True(channel.IsPlaying);
        Run(backend, 0.04, 0.01);
        Assert.False(channel.IsPlaying);
        Assert.Equal(frames, backend.GetSource(0).FramesQueued);
    }

    [Fact]
    public void Looping_music_restarts_the_decoder_and_never_ends()
    {
        var backend = TestAudio.UseNull();
        var channel = Music.Play(Tones.Ogg, loop: true)!;
        Run(backend, 5);
        Assert.True(channel.IsPlaying);
        var queued = backend.GetSource(channel.Source).FramesQueued;
        Assert.True(queued >= 5 * 22050, $"only {queued} frames queued in 5 s");
        Assert.False(backend.GetSource(channel.Source).Loop); // the decoder loops, not the source
    }

    [Fact]
    public void Stop_pause_resume_volume_pitch_and_pan_work_on_music()
    {
        var backend = TestAudio.UseNull();
        var channel = Music.Play(Write("one.wav", Wav.Silence(1.0)))!;
        var source = backend.GetSource(channel.Source);
        Assert.Equal(8000, source.Pitch);
        Assert.Equal(1f, source.Volume);

        channel.Volume = 0.25f;
        channel.Pan = -0.5f;
        channel.Pitch = 16000;
        Assert.Equal((0.25f, -0.5f, 16000), (source.Volume, source.Pan, source.Pitch));

        channel.Pause();
        Run(backend, 3);
        Assert.True(channel.IsPlaying);
        channel.Resume();
        Run(backend, 0.4);
        Assert.True(channel.IsPlaying);
        Run(backend, 0.2); // 1 s of sound at double speed
        Assert.False(channel.IsPlaying);

        var again = Music.Play(Write("two.wav", Wav.Silence(2.0)))!;
        again.Stop();
        Assert.False(again.IsPlaying);
        Assert.Equal(0, backend.GetSource(0).QueuedBuffers);
    }

    [Fact]
    public void A_stream_that_is_not_refilled_waits_rather_than_ends()
    {
        var backend = TestAudio.UseNull();
        var channel = Music.Play(Write("three.wav", Wav.Silence(3.0)))!;
        backend.Advance(2); // the queue (1 s) runs dry with nobody refilling it
        Assert.True(channel.IsPlaying);
        Run(backend, 1.9);
        Assert.True(channel.IsPlaying);
        Run(backend, 0.2);
        Assert.False(channel.IsPlaying);
    }

    [Fact]
    public void A_decoder_error_mid_stream_ends_the_channel_quietly()
    {
        var backend = TestAudio.UseNull();
        var decoder = new FailingDecoder(frames: 12000);
        var channel = Music.Play(AudioDevice.Default, decoder, loop: true)!;
        Run(backend, 1.4);
        Assert.True(channel.IsPlaying);
        Run(backend, 0.2);
        Assert.False(channel.IsPlaying);
        Assert.True(decoder.Disposed);
    }

    [Fact]
    public void A_stopped_stream_lets_its_file_go()
    {
        TestAudio.UseNull();
        var path = Copy(Tones.Ogg);
        var channel = Music.Play(path, loop: true)!;
        channel.Stop();
        AudioDevice.Default.PumpStreams();
        Assert.False(TestAudio.HeldOpen(path));
        File.Delete(path); // throws on Windows while the decoder still holds the file open
    }

    [Fact]
    public void Disposing_the_device_ends_music_and_lets_its_file_go()
    {
        TestAudio.UseNull();
        var path = Copy(Tones.Mp3);
        var channel = Music.Play(path, loop: true)!;
        AudioDevice.Default.Dispose();
        Assert.False(channel.IsPlaying);
        Assert.False(TestAudio.HeldOpen(path));
        File.Delete(path);
        Assert.Null(Music.Play(Tones.Ogg));
        Assert.Equal("the audio device is closed", Music.LastError);
    }

    [Theory]
    [InlineData("song.mod", "tracker music (.mod) is not supported")]
    [InlineData("song.XM", "tracker music (.xm) is not supported")]
    [InlineData("song.s3m", "tracker music (.s3m) is not supported")]
    [InlineData("song.it", "tracker music (.it) is not supported")]
    [InlineData("song.mid", "MIDI is not supported")]
    [InlineData("song.midi", "MIDI is not supported")]
    [InlineData("song.rmi", "MIDI is not supported")]
    [InlineData("song.wma", ".wma is not supported")]
    [InlineData("song.asf", ".asf is not supported")]
    [InlineData("song.raw", ".raw is not supported")]
    [InlineData("song.txt", "\".txt\" is not a kind of music Bolt can play (Blitz3D would try it as tracker music or MIDI)")]
    [InlineData("song", "\"\" is not a kind of music Bolt can play (Blitz3D would try it as tracker music or MIDI)")]
    public void Unsupported_kinds_give_null_and_say_which_kind(string name, string error)
    {
        TestAudio.UseNull();
        Assert.Null(Music.Play(Write(name, [1, 2, 3, 4])));
        Assert.Equal(error, Music.LastError);
    }

    [Fact]
    public void Blitz3D_streams_any_name_that_contains_a_stream_extension()
    {
        // gxaudio.cpp's playFile looks for ".wav", ".mp3", ".ogg" anywhere in the lower-cased name.
        TestAudio.UseNull();
        Assert.NotNull(Music.Play(Write("Tone.OGG.bak", File.ReadAllBytes(Tones.Ogg))));
        Assert.Null(Music.LastError);
    }

    [Fact]
    public void Missing_empty_or_broken_music_gives_null_with_a_reason()
    {
        TestAudio.UseNull();
        Assert.Null(Music.Play(Path.Combine(_folder, "missing.ogg")));
        Assert.StartsWith("cannot open", Music.LastError);
        Assert.Null(Music.Play(Write("empty.mp3", [])));
        Assert.Equal("not a sound file Bolt can decode", Music.LastError);
        var noise = new byte[5000];
        new Random(3).NextBytes(noise);
        Assert.Null(Music.Play(Write("noise.ogg", noise)));
        Assert.Equal("not a sound file Bolt can decode", Music.LastError);
        Assert.Null(Music.Play(Write("noise.wav", noise)));
        Assert.NotNull(Music.Play(Tones.Mp3));
        Assert.Null(Music.LastError);
    }

    [Fact]
    public void Every_truncated_stream_plays_or_fails_without_throwing()
    {
        var backend = TestAudio.UseNull();
        foreach (var file in new[] { Tones.Mp3, Tones.Ogg })
        {
            var full = File.ReadAllBytes(file);
            for (var length = 0; length < full.Length; length += 7)
            {
                var channel = Music.Play(Write("cut" + Path.GetExtension(file), full[..length]));
                if (channel is null) continue;
                Run(backend, 0.3);
                Assert.False(channel.IsPlaying);
            }
        }
    }

    [Fact]
    public void Music_steals_and_is_stolen_like_any_channel()
    {
        var backend = TestAudio.UseNull(maxSources: 2);
        using var shot = TestAudio.Sound(5);
        var first = shot.Play();
        var music = Music.Play(Write("five.wav", Wav.Silence(5.0)))!;
        var second = shot.Play(); // takes the oldest: the first shot
        Assert.False(first.IsPlaying);
        Assert.True(music.IsPlaying);
        var third = shot.Play(); // the oldest now is the music
        Assert.False(music.IsPlaying);
        Assert.Equal(0, backend.GetSource(1).QueuedBuffers); // the music's source now plays the third shot
        Assert.False(backend.GetSource(1).Streaming);
        Run(backend, 0.1);
        Assert.True(second.IsPlaying && third.IsPlaying);
    }

    [Fact]
    public void The_device_thread_refills_streams_and_is_joined_at_dispose()
    {
        AudioDevice.UseBackend(() => new NullAudioBackend(manualClock: true), streamThread: true);
        var backend = (NullAudioBackend)AudioDevice.Default.Backend;
        var channel = Music.Play(Write("three.wav", Wav.Silence(3.0)))!;
        Assert.True(AudioDevice.Default.StreamThreadRunning);

        lock (AudioDevice.Default.Gate) backend.Advance(0.6); // two buffers played
        var deadline = DateTime.UtcNow.AddSeconds(5);
        while (backend.GetSource(0).FramesQueued < 6 * 2000 && DateTime.UtcNow < deadline) Thread.Sleep(5);
        Assert.Equal(6 * 2000, backend.GetSource(0).FramesQueued);
        Assert.True(channel.IsPlaying);

        AudioDevice.Default.Dispose();
        Assert.False(AudioDevice.Default.StreamThreadRunning);
        Assert.False(channel.IsPlaying);
    }
}

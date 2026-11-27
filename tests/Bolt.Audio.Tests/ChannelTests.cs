namespace Bolt.Audio.Tests;

public class ChannelTests
{
    [Fact]
    public void A_half_second_sound_plays_then_stops_by_the_clock()
    {
        var backend = TestAudio.UseNull();
        using var sound = TestAudio.Sound(0.5);
        var channel = sound.Play();

        Assert.True(channel.IsPlaying);
        backend.Advance(0.45);
        Assert.True(channel.IsPlaying);
        backend.Advance(0.1);
        Assert.False(channel.IsPlaying);
    }

    [Fact]
    public void A_looping_sound_never_stops()
    {
        var backend = TestAudio.UseNull();
        using var sound = TestAudio.Sound(0.5);
        sound.Loop = true;
        var channel = sound.Play();

        for (var i = 0; i < 100; i++) backend.Advance(1);
        Assert.True(channel.IsPlaying);
        Assert.True(backend.GetSource(channel.Source).Loop);
    }

    [Fact]
    public void Stop_ends_the_channel_at_once()
    {
        var backend = TestAudio.UseNull();
        using var sound = TestAudio.Sound(0.5);
        var channel = sound.Play();
        var source = channel.Source;

        channel.Stop();
        Assert.False(channel.IsPlaying);
        Assert.Equal(NullSourceState.Stopped, backend.GetSource(source).State);
    }

    [Fact]
    public void A_paused_channel_still_counts_as_playing_and_its_clock_stands_still()
    {
        var backend = TestAudio.UseNull();
        using var sound = TestAudio.Sound(0.5);
        var channel = sound.Play();
        backend.Advance(0.3);

        channel.Pause();
        backend.Advance(10);
        Assert.True(channel.IsPlaying);
        Assert.Equal(NullSourceState.Paused, backend.GetSource(channel.Source).State);

        channel.Resume();
        backend.Advance(0.15);
        Assert.True(channel.IsPlaying);
        backend.Advance(0.1);
        Assert.False(channel.IsPlaying);
    }

    [Fact]
    public void Resume_without_pause_and_pause_twice_change_nothing()
    {
        var backend = TestAudio.UseNull();
        using var sound = TestAudio.Sound(0.5);
        var channel = sound.Play();
        channel.Resume();
        Assert.Equal(NullSourceState.Playing, backend.GetSource(channel.Source).State);
        channel.Pause();
        channel.Pause();
        channel.Resume();
        Assert.Equal(NullSourceState.Playing, backend.GetSource(channel.Source).State);
    }

    [Fact]
    public void The_sound_defaults_reach_the_backend_when_a_channel_starts()
    {
        var backend = TestAudio.UseNull();
        using var sound = TestAudio.Sound(0.5);
        sound.Pitch = 11025;
        sound.Volume = 0.5f;
        sound.Pan = -0.25f;
        var channel = sound.Play();

        var source = backend.GetSource(channel.Source);
        Assert.Equal(11025, source.Pitch);
        Assert.Equal(0.5f, source.Volume);
        Assert.Equal(-0.25f, source.Pan);
        Assert.Equal(11025, channel.Pitch);
        Assert.Equal(0.5f, channel.Volume);
        Assert.Equal(-0.25f, channel.Pan);
    }

    [Fact]
    public void A_new_sound_plays_at_its_file_rate_full_volume_and_centre()
    {
        var backend = TestAudio.UseNull();
        using var sound = TestAudio.Sound(0.5, rate: 22050);
        Assert.Equal(0, sound.Pitch);
        Assert.Equal(1f, sound.Volume);
        Assert.Equal(0f, sound.Pan);
        Assert.False(sound.Loop);

        var channel = sound.Play();
        var source = backend.GetSource(channel.Source);
        Assert.Equal(22050, source.Pitch);
        Assert.Equal(1f, source.Volume);
        Assert.Equal(0f, source.Pan);
        Assert.Equal(22050, channel.Pitch);
    }

    [Fact]
    public void Changing_a_sound_affects_later_channels_only()
    {
        var backend = TestAudio.UseNull();
        using var sound = TestAudio.Sound(0.5);
        var first = sound.Play();
        sound.Volume = 0.25f;
        sound.Loop = true;
        var second = sound.Play();

        Assert.Equal(1f, backend.GetSource(first.Source).Volume);
        Assert.False(backend.GetSource(first.Source).Loop);
        Assert.Equal(0.25f, backend.GetSource(second.Source).Volume);
        Assert.True(backend.GetSource(second.Source).Loop);
    }

    [Fact]
    public void Setting_sound_pitch_back_to_zero_means_the_file_rate_again()
    {
        var backend = TestAudio.UseNull();
        using var sound = TestAudio.Sound(0.5, rate: 8000);
        sound.Pitch = 4000;
        sound.Pitch = 0;
        Assert.Equal(8000, backend.GetSource(sound.Play().Source).Pitch);
    }

    [Fact]
    public void Channel_pitch_volume_and_pan_reach_the_backend_in_blitz_ranges()
    {
        var backend = TestAudio.UseNull();
        using var sound = TestAudio.Sound(0.5);
        var channel = sound.Play();
        var source = channel.Source;

        channel.Pitch = 16000;
        channel.Volume = 0.75f;
        channel.Pan = 1f;
        Assert.Equal(16000, backend.GetSource(source).Pitch);
        Assert.Equal(0.75f, backend.GetSource(source).Volume);
        Assert.Equal(1f, backend.GetSource(source).Pan);

        channel.Volume = 2f;
        channel.Pan = -7f;
        Assert.Equal(1f, backend.GetSource(source).Volume);
        Assert.Equal(-1f, backend.GetSource(source).Pan);
        Assert.Equal(1f, channel.Volume);
        Assert.Equal(-1f, channel.Pan);

        channel.Volume = -1f;
        channel.Pan = 7f;
        Assert.Equal(0f, backend.GetSource(source).Volume);
        Assert.Equal(1f, backend.GetSource(source).Pan);

        channel.Volume = float.NaN;
        channel.Pan = float.NaN;
        Assert.Equal(0f, backend.GetSource(source).Volume);
        Assert.Equal(0f, backend.GetSource(source).Pan);
    }

    [Fact]
    public void Doubling_the_pitch_halves_the_time_a_sound_plays()
    {
        var backend = TestAudio.UseNull();
        using var sound = TestAudio.Sound(0.5, rate: 8000);
        var channel = sound.Play();
        channel.Pitch = 16000;
        backend.Advance(0.2);
        Assert.True(channel.IsPlaying);
        backend.Advance(0.1);
        Assert.False(channel.IsPlaying);
    }

    [Fact]
    public void Channel_pitch_zero_holds_the_sound_still_without_ending_it()
    {
        var backend = TestAudio.UseNull();
        using var sound = TestAudio.Sound(0.5, rate: 8000);
        var channel = sound.Play();

        channel.Pitch = 0;
        backend.Advance(60);
        Assert.True(channel.IsPlaying);
        Assert.Equal(0, backend.GetSource(channel.Source).Pitch);

        channel.Pitch = 8000;
        backend.Advance(0.45);
        Assert.True(channel.IsPlaying);
        backend.Advance(0.1);
        Assert.False(channel.IsPlaying);
    }

    [Fact]
    public void A_negative_channel_pitch_holds_the_sound_still_too()
    {
        var backend = TestAudio.UseNull();
        using var sound = TestAudio.Sound(0.5);
        var channel = sound.Play();
        channel.Pitch = -100;
        backend.Advance(60);
        Assert.True(channel.IsPlaying);
    }

    [Fact]
    public void A_finished_channel_ignores_every_command_and_leaves_its_old_source_alone()
    {
        var backend = TestAudio.UseNull(maxSources: 1);
        using var sound = TestAudio.Sound(0.5);
        var finished = sound.Play();
        backend.Advance(1);
        Assert.False(finished.IsPlaying);

        var current = sound.Play(); // takes the only source
        Assert.True(current.IsPlaying);
        var source = current.Source;

        finished.Stop();
        finished.Pause();
        finished.Resume();
        finished.Pitch = 1;
        finished.Volume = 0;
        finished.Pan = -1;

        Assert.False(finished.IsPlaying);
        Assert.True(current.IsPlaying);
        var state = backend.GetSource(source);
        Assert.Equal(NullSourceState.Playing, state.State);
        Assert.Equal(1f, state.Volume);
        Assert.Equal(0f, state.Pan);
        Assert.Equal(8000, state.Pitch);
    }

    [Fact]
    public void A_stopped_channel_ignores_later_commands()
    {
        TestAudio.UseNull();
        using var sound = TestAudio.Sound(0.5);
        var channel = sound.Play();
        channel.Stop();
        channel.Resume();
        Assert.False(channel.IsPlaying);
        channel.Stop();
    }

    [Fact]
    public void Three_hundred_plays_in_a_loop_never_exceed_the_source_limit()
    {
        var backend = TestAudio.UseNull(maxSources: 32);
        using var sound = TestAudio.Sound(0.5);
        var channels = new List<Channel>();
        for (var i = 0; i < 300; i++) channels.Add(sound.Play());

        Assert.True(backend.SourcesCreated <= 32);
        Assert.All(channels.Take(300 - 32), c => Assert.False(c.IsPlaying)); // the oldest were taken over
        Assert.All(channels.Skip(300 - 32), c => Assert.True(c.IsPlaying));

        backend.Advance(1);
        Assert.All(channels, c => Assert.False(c.IsPlaying));
    }

    [Fact]
    public void Finished_channels_give_their_sources_back()
    {
        var backend = TestAudio.UseNull(maxSources: 32);
        using var sound = TestAudio.Sound(0.5);
        for (var i = 0; i < 300; i++)
        {
            var channel = sound.Play();
            Assert.True(channel.IsPlaying);
            backend.Advance(0.6);
        }
        Assert.Equal(1, backend.SourcesCreated);
    }

    [Fact]
    public void Finished_channels_are_reused_even_when_nobody_asks_whether_they_play()
    {
        var backend = TestAudio.UseNull(maxSources: 4);
        using var sound = TestAudio.Sound(0.5);
        for (var i = 0; i < 4; i++) sound.Play();
        backend.Advance(1);
        using var loop = TestAudio.Sound(0.5);
        loop.Loop = true;
        var channels = Enumerable.Range(0, 4).Select(_ => loop.Play()).ToList();
        Assert.All(channels, c => Assert.True(c.IsPlaying));
        Assert.Equal(4, backend.SourcesCreated);
    }

    [Fact]
    public void When_sources_run_out_the_oldest_non_looping_channel_is_taken_over()
    {
        var backend = TestAudio.UseNull(maxSources: 3);
        using var music = TestAudio.Sound(0.5);
        music.Loop = true;
        using var shot = TestAudio.Sound(0.5);

        var loop = music.Play();
        var older = shot.Play();
        var newer = shot.Play();
        var latest = shot.Play();

        Assert.True(loop.IsPlaying);
        Assert.False(older.IsPlaying);
        Assert.True(newer.IsPlaying);
        Assert.True(latest.IsPlaying);
        Assert.Equal(3, backend.SourcesCreated);
    }

    [Fact]
    public void When_every_source_loops_a_new_play_gives_a_channel_that_has_already_finished()
    {
        var backend = TestAudio.UseNull(maxSources: 2);
        using var music = TestAudio.Sound(0.5);
        music.Loop = true;
        var a = music.Play();
        var b = music.Play();
        using var shot = TestAudio.Sound(0.5);
        var c = shot.Play();

        Assert.True(a.IsPlaying);
        Assert.True(b.IsPlaying);
        Assert.False(c.IsPlaying);
        c.Volume = 0.5f;
        c.Stop();
        Assert.Equal(2, backend.SourcesCreated);
    }

    [Fact]
    public void Disposing_a_sound_stops_its_channels_and_frees_its_buffer()
    {
        var backend = TestAudio.UseNull();
        var sound = TestAudio.Sound(0.5);
        using var other = TestAudio.Sound(0.5);
        var a = sound.Play();
        var b = sound.Play();
        var c = other.Play();
        var sourceA = a.Source;
        Assert.Equal(2, backend.LiveBuffers);

        sound.Dispose();
        Assert.False(a.IsPlaying);
        Assert.False(b.IsPlaying);
        Assert.True(c.IsPlaying);
        Assert.Equal(NullSourceState.Stopped, backend.GetSource(sourceA).State);
        Assert.Equal(1, backend.LiveBuffers);

        a.Volume = 0.5f;
        a.Resume();
        Assert.False(a.IsPlaying);
        sound.Dispose();
        Assert.Throws<ObjectDisposedException>(() => sound.Play());
    }

    [Fact]
    public void Mute_silences_without_stopping_the_clock()
    {
        var backend = TestAudio.UseNull();
        using var sound = TestAudio.Sound(0.5);
        var channel = sound.Play();

        AudioDevice.Default.Mute = true;
        Assert.True(AudioDevice.Default.Mute);
        Assert.True(backend.Muted);
        Assert.True(channel.IsPlaying);
        backend.Advance(0.6);
        Assert.False(channel.IsPlaying);

        AudioDevice.Default.Mute = false;
        Assert.False(backend.Muted);
    }

    [Fact]
    public void The_null_backend_is_not_available()
    {
        AudioDevice.UseNullBackend();
        Assert.False(AudioDevice.Default.IsAvailable);
    }

    [Fact]
    public void Without_a_device_sounds_still_end_in_real_time()
    {
        AudioDevice.UseNullBackend();
        using var sound = TestAudio.Sound(0.05);
        var channel = sound.Play();
        Assert.True(channel.IsPlaying);
        var clock = System.Diagnostics.Stopwatch.StartNew();
        while (channel.IsPlaying && clock.Elapsed < TimeSpan.FromSeconds(5)) Thread.Sleep(5);
        Assert.False(channel.IsPlaying);
    }

    [Fact]
    public void A_device_that_cannot_open_falls_back_to_silence()
    {
        AudioDevice.UseBackend(() => throw new DllNotFoundException("no soft_oal"));
        Assert.False(AudioDevice.Default.IsAvailable);
        using var sound = TestAudio.Sound(0.5);
        var channel = sound.Play();
        Assert.True(channel.IsPlaying);
        AudioDevice.Default.Mute = true;

        AudioDevice.UseBackend(() => null);
        Assert.False(AudioDevice.Default.IsAvailable);
    }

    [Fact]
    public void The_device_opens_on_first_use_not_before()
    {
        var opened = 0;
        AudioDevice.UseBackend(() => { opened++; return new NullAudioBackend(manualClock: true); });
        var device = AudioDevice.Default;
        Assert.Equal(0, opened);
        _ = device.IsAvailable;
        _ = device.IsAvailable;
        Assert.Equal(1, opened);
    }

    [Fact]
    public void Replacing_the_default_device_ends_what_the_old_one_was_playing()
    {
        TestAudio.UseNull();
        var sound = TestAudio.Sound(0.5);
        var channel = sound.Play();

        TestAudio.UseNull();
        Assert.False(channel.IsPlaying);
        channel.Volume = 0.1f;
        var late = sound.Play();
        Assert.False(late.IsPlaying);
        sound.Dispose();
    }
}

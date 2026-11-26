using System.Numerics;

namespace Bolt.Audio.Tests;

/// <summary>
/// 3D sound on the null backend, which records the OpenAL-space values it is given and computes what OpenAL's
/// inverse-distance-clamped model would make of them (<see cref="NullAudioBackend.DistanceGain"/>,
/// <see cref="NullAudioBackend.Side"/>). Positions here are in Blitz3D's left-handed world: +X right, +Y up, +Z forward.
/// </summary>
public sealed class Sound3DTests : IDisposable
{
    private readonly NullAudioBackend _backend = TestAudio.UseNull();

    public void Dispose() => TestAudio.UseNull();

    private static Listener Listener => AudioDevice.Default.Listener;

    [Theory]
    // FMOD 3 with min distance 1: gain = 1 / (1 + rolloff * (distance - 1)), and 1 inside the min distance.
    [InlineData(1f, 0.5f, 1f)]
    [InlineData(1f, 1f, 1f)]
    [InlineData(1f, 2f, 0.5f)]
    [InlineData(1f, 10f, 0.1f)]
    [InlineData(2f, 1f, 1f)]
    [InlineData(2f, 2f, 1f / 3)]
    [InlineData(2f, 10f, 1f / 19)]
    [InlineData(0f, 10f, 1f)]
    public void Gain_falls_off_with_distance_as_the_stated_formula(float rolloff, float distance, float expected)
    {
        Listener.Rolloff = rolloff;
        using var sound = TestAudio.Sound(1);
        var channel = sound.Play3D(new Vector3(0, 0, distance), Vector3.Zero);

        Assert.True(channel.Is3D);
        Assert.Equal(expected, _backend.DistanceGain(channel.Source), 5);
    }

    [Fact]
    public void Gain_is_measured_from_where_the_listener_is_in_any_direction()
    {
        Listener.Position = new Vector3(10, 5, -3);
        using var sound = TestAudio.Sound(1);
        var channel = sound.Play3D(new Vector3(10, 5, -3) + new Vector3(3, 0, 4) * 2, Vector3.Zero); // 10 away

        Assert.Equal(0.1f, _backend.DistanceGain(channel.Source), 5);
        channel.SetPosition(new Vector3(10, 7, -3), Vector3.Zero); // 2 away, straight above
        Assert.Equal(0.5f, _backend.DistanceGain(channel.Source), 5);
    }

    [Fact]
    public void A_rolloff_change_reaches_channels_already_playing()
    {
        using var sound = TestAudio.Sound(1);
        var channel = sound.Play3D(new Vector3(0, 0, 2), Vector3.Zero);
        Assert.Equal(0.5f, _backend.DistanceGain(channel.Source), 5);

        Listener.Rolloff = 2;
        Assert.Equal(1f / 3, _backend.DistanceGain(channel.Source), 5);
    }

    [Fact]
    public void The_distance_model_is_recorded_as_fmod_3_defaults()
    {
        using var sound = TestAudio.Sound(1);
        var channel = sound.Play3D(new Vector3(0, 0, 5), Vector3.Zero);
        var source = _backend.GetSource(channel.Source);

        Assert.False(source.Relative);
        Assert.Equal(1f, source.ReferenceDistance);
        Assert.Equal(1e9f, source.MaxDistance);
        Assert.Equal(1f, source.Rolloff);
    }

    [Fact]
    public void Positions_velocities_and_orientation_reach_openal_with_z_flipped()
    {
        Listener.Set(new Vector3(1, 2, 3), new Vector3(4, 5, 6), new Vector3(0, 0, 2), new Vector3(0, 3, 0));
        using var sound = TestAudio.Sound(1);
        var channel = sound.Play3D(new Vector3(7, 8, 9), new Vector3(-1, -2, -3));

        var listener = _backend.Listener;
        Assert.Equal(new Vector3(1, 2, -3), listener.Position);
        Assert.Equal(new Vector3(4, 5, -6), listener.Velocity);
        Assert.Equal(new Vector3(0, 0, -1), listener.At); // normalised
        Assert.Equal(new Vector3(0, 1, 0), listener.Up);
        var source = _backend.GetSource(channel.Source);
        Assert.Equal(new Vector3(7, 8, -9), source.SpatialPosition);
        Assert.Equal(new Vector3(-1, -2, 3), source.SpatialVelocity);
    }

    [Fact]
    public void Without_a_listener_being_set_it_stands_at_the_origin_facing_forward()
    {
        Assert.Equal(Vector3.Zero, Listener.Position);
        Assert.Equal(Vector3.Zero, Listener.Velocity);
        Assert.Equal(Vector3.UnitZ, Listener.Forward);
        Assert.Equal(Vector3.UnitY, Listener.Up);
        Assert.Equal(1f, Listener.Rolloff);
        Assert.Equal(1f, Listener.Doppler);
        Assert.Equal(1f, Listener.DistanceScale);

        using var sound = TestAudio.Sound(1);
        var right = sound.Play3D(new Vector3(4, 0, 0), Vector3.Zero);

        // The backend was told the default listener when it opened, without anything being set.
        Assert.Equal(new Vector3(0, 0, -1), _backend.Listener.At);
        Assert.Equal(Vector3.UnitY, _backend.Listener.Up);
        Assert.Equal(1f, _backend.Side(right.Source), 5);
        Assert.Equal(0.25f, _backend.DistanceGain(right.Source), 5);
    }

    [Fact]
    public void Right_and_left_follow_the_listener_when_it_turns()
    {
        using var sound = TestAudio.Sound(1);
        var east = sound.Play3D(new Vector3(5, 0, 0), Vector3.Zero);
        var north = sound.Play3D(new Vector3(0, 0, 5), Vector3.Zero);
        var south = sound.Play3D(new Vector3(0, 0, -5), Vector3.Zero);

        // Facing +Z: +X is on the right, +Z straight ahead.
        Assert.Equal(1f, _backend.Side(east.Source), 5);
        Assert.Equal(0f, _backend.Side(north.Source), 5);

        // Turned to face +X (a quarter turn right in a left-handed world): -Z is now on the right, +Z on the left.
        Listener.Forward = Vector3.UnitX;
        Assert.Equal(0f, _backend.Side(east.Source), 5);
        Assert.Equal(1f, _backend.Side(south.Source), 5);
        Assert.Equal(-1f, _backend.Side(north.Source), 5);

        // Facing -Z: left and right swap from the start.
        Listener.Forward = -Vector3.UnitZ;
        Assert.Equal(-1f, _backend.Side(east.Source), 5);

        // Upside down (up -Y) while facing +Z: +X is on the left.
        Listener.Set(Vector3.Zero, Vector3.Zero, Vector3.UnitZ, -Vector3.UnitY);
        Assert.Equal(-1f, _backend.Side(east.Source), 5);
    }

    [Fact]
    public void A_moved_source_and_a_moved_listener_change_the_side()
    {
        using var sound = TestAudio.Sound(1);
        var channel = sound.Play3D(new Vector3(-3, 0, 0), Vector3.Zero);
        Assert.Equal(-1f, _backend.Side(channel.Source), 5);

        Listener.Position = new Vector3(-6, 0, 0);
        Assert.Equal(1f, _backend.Side(channel.Source), 5);
    }

    [Fact]
    public void Doppler_and_distance_scale_reach_openal()
    {
        Listener.Doppler = 2.5f;
        Listener.DistanceScale = 100; // centimetres: 340 m/s is 34000 units a second
        using var sound = TestAudio.Sound(1);
        var channel = sound.Play3D(new Vector3(0, 0, 10), Vector3.Zero);

        Assert.Equal(2.5f, _backend.Listener.DopplerFactor);
        Assert.Equal(34000f, _backend.Listener.SpeedOfSound);
        // The distance scale affects doppler only, not attenuation.
        Assert.Equal(0.1f, _backend.DistanceGain(channel.Source), 5);
    }

    [Fact]
    public void Non_finite_positions_and_velocities_become_zero()
    {
        var bad = new Vector3(float.NaN, float.PositiveInfinity, float.NegativeInfinity);
        Listener.Set(bad, bad, bad, bad);
        using var sound = TestAudio.Sound(1);
        var channel = sound.Play3D(new Vector3(float.NaN, 2, 0), new Vector3(1, float.NaN, float.PositiveInfinity));

        Assert.Equal(Vector3.Zero, _backend.Listener.Position);
        Assert.Equal(Vector3.Zero, _backend.Listener.Velocity);
        Assert.Equal(new Vector3(0, 0, -1), _backend.Listener.At); // a forward of nothing keeps facing forward
        Assert.Equal(Vector3.UnitY, _backend.Listener.Up);
        var source = _backend.GetSource(channel.Source);
        Assert.Equal(new Vector3(0, 2, 0), source.SpatialPosition);
        Assert.Equal(new Vector3(1, 0, 0), source.SpatialVelocity);

        channel.SetPosition(bad, bad);
        Assert.Equal(Vector3.Zero, source.SpatialPosition);
        Assert.Equal(Vector3.Zero, source.SpatialVelocity);
        Assert.Equal(1f, _backend.DistanceGain(channel.Source));
        Assert.False(float.IsNaN(_backend.Side(channel.Source)));
    }

    [Fact]
    public void Up_along_forward_is_replaced_so_the_orientation_stays_defined()
    {
        Listener.Set(Vector3.Zero, Vector3.Zero, Vector3.UnitZ, Vector3.UnitZ * 3);
        Assert.Equal(Vector3.UnitY, Listener.Up);
        Listener.Set(Vector3.Zero, Vector3.Zero, Vector3.UnitY, Vector3.UnitY);
        var listener = _backend.Listener;
        Assert.True(Vector3.Cross(listener.At, listener.Up).Length() > 0.5f);
    }

    [Theory]
    [InlineData(float.NaN, 1f)]
    [InlineData(float.PositiveInfinity, 1f)]
    [InlineData(-2f, 0f)]
    [InlineData(3f, 3f)]
    public void Rolloff_and_doppler_are_kept_in_range(float value, float expected)
    {
        Listener.Rolloff = value;
        Listener.Doppler = value;
        Assert.Equal(expected, Listener.Rolloff);
        Assert.Equal(expected, Listener.Doppler);
        Assert.Equal(expected, _backend.Listener.Rolloff);
        Assert.Equal(expected, _backend.Listener.DopplerFactor);
    }

    [Theory]
    [InlineData(0f)]
    [InlineData(-1f)]
    [InlineData(float.NaN)]
    [InlineData(float.PositiveInfinity)]
    public void A_distance_scale_that_is_not_a_positive_number_counts_as_1(float value)
    {
        Listener.DistanceScale = value;
        Assert.Equal(1f, Listener.DistanceScale);
        Assert.Equal(340f, _backend.Listener.SpeedOfSound);
    }

    [Fact]
    public void A_3d_channel_ignores_pan_and_honours_volume_and_pitch()
    {
        using var sound = TestAudio.Sound(1);
        sound.Pan = -1;
        sound.Volume = 0.5f;
        sound.Pitch = 11025;
        var channel = sound.Play3D(new Vector3(3, 0, 0), Vector3.Zero);
        var source = _backend.GetSource(channel.Source);

        Assert.Equal(0f, source.Pan);
        Assert.Equal(0.5f, source.Volume);
        Assert.Equal(11025, source.Pitch);
        channel.Pan = 1;
        Assert.Equal(0f, source.Pan);
        channel.Volume = 0.25f;
        channel.Pitch = 22050;
        Assert.Equal(0.25f, source.Volume);
        Assert.Equal(22050, source.Pitch);
        Assert.Equal(1f, _backend.Side(channel.Source), 5); // still placed by position
    }

    [Fact]
    public void A_2d_channel_keeps_listener_relative_pan_and_ignores_the_listener()
    {
        Listener.Set(new Vector3(100, 0, 0), Vector3.Zero, -Vector3.UnitZ, Vector3.UnitY);
        Listener.Rolloff = 5;
        using var sound = TestAudio.Sound(1);
        sound.Pan = 1;
        var channel = sound.Play();
        var source = _backend.GetSource(channel.Source);

        Assert.False(channel.Is3D);
        Assert.True(source.Relative);
        Assert.Equal(0f, source.Rolloff);
        Assert.Equal(1f, source.Pan);
        Assert.Equal(1f, _backend.DistanceGain(channel.Source));
        channel.SetPosition(new Vector3(1000, 0, 0), Vector3.Zero); // does nothing to a 2D channel
        Assert.True(source.Relative);
        Assert.Equal(1f, _backend.DistanceGain(channel.Source));
    }

    [Fact]
    public void A_source_reused_for_2d_after_3d_is_made_relative_again()
    {
        var backend = TestAudio.UseNull(maxSources: 1);
        using var sound = TestAudio.Sound(0.1);
        var spatial = sound.Play3D(new Vector3(0, 0, 50), new Vector3(1, 1, 1));
        backend.Advance(0.2);
        Assert.False(spatial.IsPlaying);

        var flat = sound.Play();
        var source = backend.GetSource(flat.Source);
        Assert.True(source.Relative);
        Assert.Equal(0f, source.Rolloff);
        Assert.Equal(Vector3.Zero, source.SpatialVelocity);
        Assert.Equal(1f, backend.DistanceGain(flat.Source));
    }

    [Fact]
    public void A_stereo_sound_plays_in_3d_through_a_cached_mono_mix()
    {
        using var stereo = TestAudio.Sound(0.5, channels: 2);
        var buffersBefore = _backend.LiveBuffers;

        var first = stereo.Play3D(new Vector3(0, 0, 2), Vector3.Zero);
        var mono = _backend.GetSource(first.Source).Buffer;
        Assert.NotEqual(stereo.Buffer, mono);
        Assert.Equal(1, _backend.BufferChannels(mono));
        Assert.Equal(_backend.BufferFrames(stereo.Buffer), _backend.BufferFrames(mono));
        Assert.Equal(buffersBefore + 1, _backend.LiveBuffers);

        var second = stereo.Play3D(new Vector3(0, 0, 2), Vector3.Zero);
        Assert.Equal(mono, _backend.GetSource(second.Source).Buffer); // cached
        Assert.Equal(buffersBefore + 1, _backend.LiveBuffers);
        Assert.Equal(stereo.Buffer, _backend.GetSource(stereo.Play().Source).Buffer); // 2D keeps the stereo buffer

        _backend.Advance(0.45);
        Assert.True(first.IsPlaying);
        _backend.Advance(0.1);
        Assert.False(first.IsPlaying); // the mono mix is as long as the sound

        stereo.Dispose();
        Assert.Equal(buffersBefore - 1, _backend.LiveBuffers); // both buffers freed
    }

    [Fact]
    public void A_mono_sound_plays_in_3d_from_its_own_buffer()
    {
        using var sound = TestAudio.Sound(0.5);
        var buffersBefore = _backend.LiveBuffers;
        var channel = sound.Play3D(Vector3.UnitZ, Vector3.Zero);

        Assert.Equal(sound.Buffer, _backend.GetSource(channel.Source).Buffer);
        Assert.Equal(buffersBefore, _backend.LiveBuffers);
    }

    [Fact]
    public void A_forced_mono_load_needs_no_extra_buffer_for_3d()
    {
        var path = Path.Combine(Path.GetTempPath(), "bolt-3d-" + Guid.NewGuid().ToString("N") + ".wav");
        File.WriteAllBytes(path, Wav.Silence(0.2, channels: 2));
        try
        {
            using var sound = Sound.Load(path, forceMono: true);
            Assert.NotNull(sound);
            var buffersBefore = _backend.LiveBuffers;
            var channel = sound.Play3D(Vector3.UnitZ, Vector3.Zero);
            Assert.Equal(sound.Buffer, _backend.GetSource(channel.Source).Buffer);
            Assert.Equal(1, _backend.BufferChannels(sound.Buffer));
            Assert.Equal(buffersBefore, _backend.LiveBuffers);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void A_3d_channel_plays_ends_loops_and_stops_like_any_channel()
    {
        using var sound = TestAudio.Sound(0.5);
        var once = sound.Play3D(Vector3.UnitZ, Vector3.Zero);
        sound.Loop = true;
        var looping = sound.Play3D(Vector3.UnitZ, Vector3.Zero);

        _backend.Advance(0.6);
        Assert.False(once.IsPlaying);
        Assert.True(looping.IsPlaying);
        once.SetPosition(Vector3.One, Vector3.One); // a finished channel ignores it
        looping.Stop();
        Assert.False(looping.IsPlaying);
    }

    [Fact]
    public void Listener_changes_on_a_closed_device_are_kept_but_reach_nothing()
    {
        using var sound = TestAudio.Sound(0.5);
        var device = AudioDevice.Default;
        device.Dispose();

        device.Listener.Position = new Vector3(1, 2, 3);
        device.Listener.Rolloff = 4;
        Assert.Equal(new Vector3(1, 2, 3), device.Listener.Position);
        Assert.False(sound.Play3D(Vector3.UnitZ, Vector3.Zero).IsPlaying);
    }

    [Fact]
    public void A_backend_that_fails_never_throws_out_of_3d_calls()
    {
        var backend = new ThrowingBackend();
        AudioDevice.UseBackend(() => backend, streamThread: false);
        using var sound = TestAudio.Sound(0.5, channels: 2);
        var playing = sound.Play3D(Vector3.UnitZ, Vector3.Zero);
        Assert.True(playing.IsPlaying);

        backend.Broken = true;
        AudioDevice.Default.Listener.Set(Vector3.One, Vector3.One, Vector3.UnitX, Vector3.UnitY);
        AudioDevice.Default.Listener.Rolloff = 2;
        playing.SetPosition(Vector3.One, Vector3.Zero);
        var failed = sound.Play3D(Vector3.UnitZ, Vector3.Zero);
        Assert.False(failed.IsPlaying);
    }

    [Fact]
    public void Listener_and_positions_can_be_updated_from_another_thread_while_this_one_asks_about_channels()
    {
        using var sound = TestAudio.Sound(10);
        var channels = Enumerable.Range(0, 8).Select(i => sound.Play3D(new Vector3(i, 0, 0), Vector3.Zero)).ToList();
        var worker = new Thread(() =>
        {
            for (var frame = 0; frame < 2000; frame++)
            {
                Listener.Set(new Vector3(frame, 0, 0), Vector3.UnitX, Vector3.UnitZ, Vector3.UnitY);
                foreach (var channel in channels) channel.SetPosition(new Vector3(frame, 1, 0), Vector3.Zero);
            }
        });
        worker.Start();
        for (var i = 0; i < 2000; i++) _ = channels[i % channels.Count].IsPlaying;
        Assert.True(worker.Join(TimeSpan.FromSeconds(30)));

        Assert.Equal(new Vector3(1999, 0, 0), _backend.Listener.Position);
        Assert.All(channels, c => Assert.Equal(new Vector3(1999, 1, 0), _backend.GetSource(c.Source).SpatialPosition));
    }
}

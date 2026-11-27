using System.Numerics;
using System.Runtime.CompilerServices;

namespace Bolt.Audio.Tests;

/// <summary>A stereo sound lets go of its samples once uploaded and decodes the file again for its first 3D play; and
/// the neighbouring clean-ups: sources reused for 2D, and a device closed more than once.</summary>
public sealed class StereoSoundMemoryTests : IDisposable
{
    private readonly NullAudioBackend _backend = TestAudio.UseNull();

    public void Dispose() => TestAudio.UseNull();

    private static string StereoFile()
    {
        var path = Path.Combine(Path.GetTempPath(), "bolt-mem-" + Guid.NewGuid().ToString("N") + ".wav");
        File.WriteAllBytes(path, Wav.Silence(0.5, channels: 2));
        return path;
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static (Sound Sound, WeakReference Samples) LoadFromMemory()
    {
        var audio = new PcmAudio(2, 8000, new short[8000]);
        return (Sound.FromPcm(audio), new WeakReference(audio));
    }

    [Fact]
    public void A_stereo_sound_keeps_no_samples_after_it_is_uploaded()
    {
        var (sound, samples) = LoadFromMemory();
        using var _ = sound;
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();

        Assert.False(samples.IsAlive);
        Assert.Null(sound.Reload); // nothing to decode again from, so no 3D play either
    }

    [Fact]
    public void The_first_3d_play_decodes_the_file_again_once_and_the_mix_is_cached()
    {
        var path = StereoFile();
        try
        {
            using var sound = Sound.Load(path);
            Assert.NotNull(sound);
            var buffers = _backend.LiveBuffers;

            var first = sound.Play3D(Vector3.UnitZ, Vector3.Zero);
            Assert.True(first.IsPlaying);
            Assert.Equal(1, _backend.BufferChannels(_backend.GetSource(first.Source).Buffer));
            Assert.Equal(buffers + 1, _backend.LiveBuffers);

            File.Delete(path); // a second decode would now fail
            var second = sound.Play3D(Vector3.UnitZ, Vector3.Zero);
            Assert.True(second.IsPlaying);
            Assert.Equal(_backend.GetSource(first.Source).Buffer, _backend.GetSource(second.Source).Buffer);
            Assert.Equal(buffers + 1, _backend.LiveBuffers);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void Playing_in_2d_never_decodes_again()
    {
        var decodes = 0;
        var audio = new PcmAudio(2, 8000, new short[8000]);
        using var sound = Sound.FromPcm(audio, () => { decodes++; return audio; });

        Assert.True(sound.Play().IsPlaying);
        Assert.Equal(0, decodes);
        Assert.True(sound.Play3D(Vector3.UnitZ, Vector3.Zero).IsPlaying);
        Assert.True(sound.Play3D(Vector3.UnitZ, Vector3.Zero).IsPlaying);
        Assert.Equal(1, decodes);
    }

    [Fact]
    public void A_file_that_is_gone_gives_a_finished_3d_channel_and_2d_still_plays()
    {
        var path = StereoFile();
        using var sound = Sound.Load(path);
        Assert.NotNull(sound);
        File.Delete(path);

        var channel = sound.Play3D(Vector3.UnitZ, Vector3.Zero);
        Assert.False(channel.IsPlaying);
        Assert.True(sound.Play().IsPlaying);
    }

    [Fact]
    public void A_file_that_no_longer_matches_gives_a_finished_3d_channel()
    {
        var path = StereoFile();
        try
        {
            using var sound = Sound.Load(path);
            Assert.NotNull(sound);
            File.WriteAllBytes(path, Wav.Silence(0.1, channels: 2)); // shorter now
            Assert.False(sound.Play3D(Vector3.UnitZ, Vector3.Zero).IsPlaying);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void A_mix_too_big_to_allocate_gives_a_finished_3d_channel()
    {
        using var sound = Sound.FromPcm(new PcmAudio(2, 8000, new short[8000]), () => throw new OutOfMemoryException());

        Assert.False(sound.Play3D(Vector3.UnitZ, Vector3.Zero).IsPlaying);
        Assert.True(sound.Play().IsPlaying);
    }

    [Fact]
    public void A_source_reused_for_2d_after_3d_sits_at_the_listener()
    {
        _backend.MaxSources = 1;
        using var mono = TestAudio.Sound(0.5);
        using var stereo = TestAudio.Sound(0.5, channels: 2);

        var placed = mono.Play3D(new Vector3(5, 6, 7), new Vector3(1, 2, 3));
        var index = placed.Source;
        var source = _backend.GetSource(index);
        Assert.False(source.Relative);
        placed.Stop();

        var flat = stereo.Play();
        Assert.Equal(index, flat.Source);
        Assert.True(source.Relative);
        Assert.Equal(Vector3.Zero, source.SpatialPosition);
        Assert.Equal(Vector3.Zero, source.SpatialVelocity);
    }

    [Fact]
    public void A_device_closed_again_does_not_throw()
    {
        using var sound = TestAudio.Sound(0.5);
        sound.Play();
        var device = AudioDevice.Default;

        AudioDevice.CloseAtExit();
        device.Dispose();
        device.Dispose();
        AudioDevice.CloseAtExit();
    }
}

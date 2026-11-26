using System.Diagnostics;

namespace Bolt.Audio.Tests;

/// <summary>A fact that makes real sound through the machine's speakers: skipped unless BOLT_AUDIO_TESTS=1.</summary>
public sealed class AudioDeviceFactAttribute : FactAttribute
{
    public AudioDeviceFactAttribute()
    {
        if (Environment.GetEnvironmentVariable("BOLT_AUDIO_TESTS") != "1")
            Skip = "plays sound through the real device: set BOLT_AUDIO_TESTS=1 to run";
    }
}

public class RealDeviceTests
{
    [AudioDeviceFact]
    public void A_quiet_100_ms_tone_plays_through_openal_and_ends()
    {
        AudioDevice.UseSystemBackend();
        try
        {
            Assert.True(AudioDevice.Default.IsAvailable, "OpenAL did not open a device");
            var backend = Assert.IsType<OpenAlBackend>(AudioDevice.Default.Backend);
            Assert.True(backend.HasStereoAngles, "OpenAL Soft lacks AL_EXT_STEREO_ANGLES");

            using var sound = Sound.FromPcm(TestAudio.Tone(0.1, 440, peak: 0.1));
            sound.Volume = 0.3f;
            sound.Pan = -0.5f;
            var channel = sound.Play();
            Assert.True(channel.IsPlaying);
            channel.Pitch = 48000;
            channel.Pan = 0.5f;

            var clock = Stopwatch.StartNew();
            while (channel.IsPlaying && clock.Elapsed < TimeSpan.FromSeconds(2)) Thread.Sleep(5);
            Assert.False(channel.IsPlaying, "the tone was still playing after 2 s");
            Assert.InRange(clock.Elapsed.TotalSeconds, 0.05, 1.0);
            Assert.Equal(Silk.NET.OpenAL.AudioError.NoError, backend.TakeError());

            // The same tone in stereo, panned (the stereo-angles path), then held at pitch 0 and stopped.
            var mono = TestAudio.Tone(0.1, 440, peak: 0.1);
            var stereo = new short[mono.Samples.Length * 2];
            for (var i = 0; i < mono.Samples.Length; i++) stereo[2 * i] = stereo[2 * i + 1] = mono.Samples[i];
            using var wide = Sound.FromPcm(new PcmAudio(2, mono.SampleRate, stereo));
            wide.Volume = 0.3f;
            wide.Pan = 0.75f;
            var held = wide.Play();
            held.Pitch = 0;
            Thread.Sleep(200);
            Assert.True(held.IsPlaying, "a channel at pitch 0 ended");
            held.Pitch = 44100;
            clock.Restart();
            while (held.IsPlaying && clock.Elapsed < TimeSpan.FromSeconds(2)) Thread.Sleep(5);
            Assert.False(held.IsPlaying);
            Assert.Equal(Silk.NET.OpenAL.AudioError.NoError, backend.TakeError());
        }
        finally
        {
            AudioDevice.UseNullBackend();
        }
    }

    [AudioDeviceFact]
    public void A_quiet_streamed_tone_plays_for_300_ms_refilled_by_the_device_thread()
    {
        AudioDevice.UseSystemBackend();
        try
        {
            var device = AudioDevice.Default;
            Assert.True(device.IsAvailable, "OpenAL did not open a device");
            var backend = Assert.IsType<OpenAlBackend>(device.Backend);
            device.StreamChunkSeconds = 0.05; // short buffers, so the thread must refill several times in 300 ms

            var channel = Music.Play(Tones.Ogg, loop: true);
            Assert.NotNull(channel);
            channel.Volume = 0.3f;
            Thread.Sleep(300);
            Assert.True(channel.IsPlaying);
            Assert.True(device.StreamThreadRunning);
            var queued = backend.StreamBuffersQueued;
            Assert.True(queued > AudioDevice.StreamQueueLength + 2, $"only {queued} buffers queued");
            channel.Stop();
            Assert.False(channel.IsPlaying);
            lock (device.Gate) Assert.Equal(Silk.NET.OpenAL.AudioError.NoError, backend.TakeError());

            device.Dispose();
            Assert.False(device.StreamThreadRunning);
        }
        finally
        {
            AudioDevice.UseNullBackend();
        }
    }
}

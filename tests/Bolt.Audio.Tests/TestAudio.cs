namespace Bolt.Audio.Tests;

internal static class TestAudio
{
    /// <summary>Whether someone holds <paramref name="path"/> open: opening it for the test alone fails. On Windows the
    /// tests also see this by deleting the file, which fails while it is open; Linux and macOS delete an open file
    /// without complaint, so there only this shows a decoder that kept its file (.NET locks each file it opens).</summary>
    public static bool HeldOpen(string path)
    {
        try
        {
            using var alone = new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
            return false;
        }
        catch (IOException)
        {
            return true;
        }
    }

    /// <summary>Puts <see cref="AudioDevice.Default"/> on a fresh null backend whose clock moves only when the test
    /// advances it, and returns that backend.</summary>
    public static NullAudioBackend UseNull(int maxSources = NullAudioBackend.DefaultMaxSources)
    {
        AudioDevice.UseBackend(() => new NullAudioBackend(manualClock: true), streamThread: false);
        var backend = (NullAudioBackend)AudioDevice.Default.Backend;
        backend.MaxSources = maxSources;
        return backend;
    }

    /// <summary>A silent mono sound of the given length, on the default device.</summary>
    public static Sound Sound(double seconds, int rate = 8000, int channels = 1)
    {
        var audio = new PcmAudio(channels, rate, new short[(int)Math.Round(seconds * rate) * channels]);
        // A stereo sound drops its samples after the upload; this stand-in hands them back for its first 3D play.
        return Audio.Sound.FromPcm(audio, () => audio);
    }

    /// <summary>A sine tone at the given peak (0..1), 16-bit mono.</summary>
    public static PcmAudio Tone(double seconds, double hertz, double peak, int rate = 44100)
    {
        var samples = new short[(int)Math.Round(seconds * rate)];
        for (var i = 0; i < samples.Length; i++)
        {
            // A short fade at each end, so the tone starts and stops without a click.
            var fade = Math.Min(1.0, Math.Min(i, samples.Length - 1 - i) / (0.005 * rate));
            samples[i] = (short)Math.Round(Math.Sin(2 * Math.PI * hertz * i / rate) * peak * fade * short.MaxValue);
        }
        return new PcmAudio(1, rate, samples);
    }
}

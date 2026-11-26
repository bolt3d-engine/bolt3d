namespace Bolt.Audio.Tests;

/// <summary>
/// The tiny tones checked in under Data/, made with ffmpeg 9.1 (gyan.dev full build) from its own sine generator:
/// <code>
/// ffmpeg -f lavfi -i "sine=frequency=440:sample_rate=44100:duration=0.2" -ac 1 -c:a libmp3lame -b:a 32k
///        -write_xing 0 -id3v2_version 0 -map_metadata -1 -fflags +bitexact -flags +bitexact tone440.mp3
/// ffmpeg -f lavfi -i "sine=frequency=880:sample_rate=22050:duration=0.2" -ac 1 -c:a libvorbis -q:a 0
///        -page_duration 50000 -map_metadata -1 -fflags +bitexact -flags +bitexact tone880.ogg
/// </code>
/// (940 and 3704 bytes; the sine generator's amplitude is 1/8 of full scale. The OGG has 50 ms pages so that a cut
/// file still holds whole pages of sound.)
/// </summary>
internal static class Tones
{
    private static string Data(string name) => Path.Combine(AppContext.BaseDirectory, "Data", name);

    /// <summary>440 Hz, 0.2 s, 44100 Hz mono, MPEG-1 layer 3 at 32 kbit/s, no Xing/LAME header: 9 frames.</summary>
    public static string Mp3 => Data("tone440.mp3");

    /// <summary>9 frames of 1152 samples: the encoder's delay and padding are part of the stream (no gapless header).</summary>
    public const int Mp3Frames = 9 * 1152;

    /// <summary>880 Hz, 0.2 s, 22050 Hz mono, Vorbis quality 0.</summary>
    public static string Ogg => Data("tone880.ogg");

    /// <summary>Vorbis marks the exact end, so the decoded length is the tone's: 0.2 s at 22050 Hz.</summary>
    public const int OggFrames = 4410;

    /// <summary>Which of a few candidate frequencies is strongest in the samples (Goertzel power at each).</summary>
    public static double DominantFrequency(PcmAudio audio, params double[] candidates)
    {
        var mono = audio.ToMono().Samples;
        return candidates.MaxBy(f => Power(mono, f, audio.SampleRate));
    }

    private static double Power(short[] samples, double hertz, int rate)
    {
        double re = 0, im = 0;
        for (var i = 0; i < samples.Length; i++)
        {
            var angle = 2 * Math.PI * hertz * i / rate;
            re += samples[i] * Math.Cos(angle);
            im += samples[i] * Math.Sin(angle);
        }
        return re * re + im * im;
    }

    public static readonly double[] Candidates = [220, 330, 440, 550, 660, 880, 1100, 1320];
}

public sealed class DecoderTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "bolt-audio-tests-" + Guid.NewGuid().ToString("N"));

    public DecoderTests() => Directory.CreateDirectory(_folder);

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private string Write(string name, byte[] bytes)
    {
        var path = Path.Combine(_folder, name);
        File.WriteAllBytes(path, bytes);
        return path;
    }

    [Fact]
    public void The_mp3_tone_decodes_to_its_frame_count_and_frequency()
    {
        var audio = AudioFile.Decode(File.ReadAllBytes(Tones.Mp3), Tones.Mp3);
        Assert.NotNull(audio);
        Assert.Equal(1, audio.Channels);
        Assert.Equal(44100, audio.SampleRate);
        Assert.Equal(Tones.Mp3Frames, audio.FrameCount);
        Assert.Equal(440, Tones.DominantFrequency(audio, Tones.Candidates));
    }

    [Fact]
    public void The_ogg_tone_decodes_to_its_frame_count_and_frequency()
    {
        var audio = AudioFile.Decode(File.ReadAllBytes(Tones.Ogg), Tones.Ogg);
        Assert.NotNull(audio);
        Assert.Equal(1, audio.Channels);
        Assert.Equal(22050, audio.SampleRate);
        Assert.Equal(Tones.OggFrames, audio.FrameCount);
        Assert.Equal(880, Tones.DominantFrequency(audio, Tones.Candidates));
    }

    [Fact]
    public void Sound_load_reads_mp3_and_ogg_files()
    {
        TestAudio.UseNull();
        using var mp3 = Sound.Load(Tones.Mp3);
        using var ogg = Sound.Load(Tones.Ogg);
        Assert.Equal(Tones.Mp3Frames, mp3!.FrameCount);
        Assert.Equal(Tones.OggFrames, ogg!.FrameCount);
        Assert.Equal(22050, ogg.SampleRate);
    }

    [Fact]
    public void The_content_decides_before_the_name()
    {
        TestAudio.UseNull();
        using var mp3 = Sound.Load(Write("tone.ogg", File.ReadAllBytes(Tones.Mp3)));
        using var ogg = Sound.Load(Write("tone.dat", File.ReadAllBytes(Tones.Ogg)));
        using var wav = Sound.Load(Write("tone.mp3", Wav.Silence(0.1)));
        Assert.Equal(Tones.Mp3Frames, mp3!.FrameCount);
        Assert.Equal(Tones.OggFrames, ogg!.FrameCount);
        Assert.Equal(800, wav!.FrameCount);
    }

    [Fact]
    public void An_mp3_whose_start_is_not_recognised_still_loads_by_its_name()
    {
        TestAudio.UseNull();
        var padded = new byte[64].Concat(File.ReadAllBytes(Tones.Mp3)).ToArray();
        using var named = Sound.Load(Write("padded.mp3", padded));
        Assert.NotNull(named);
        Assert.Equal(Tones.Mp3Frames, named.FrameCount);
        Assert.Null(Sound.Load(Write("padded.dat", padded)));
    }

    [Fact]
    public void An_id3_tagged_mp3_is_recognised_by_its_tag()
    {
        TestAudio.UseNull();
        // An ID3v2.3 header with an empty 10-byte body (sizes are syncsafe), then the frames.
        byte[] id3 = [(byte)'I', (byte)'D', (byte)'3', 3, 0, 0, 0, 0, 0, 10, .. new byte[10]];
        using var sound = Sound.Load(Write("tagged.dat", id3.Concat(File.ReadAllBytes(Tones.Mp3)).ToArray()));
        Assert.NotNull(sound);
        Assert.Equal(Tones.Mp3Frames, sound.FrameCount);
    }

    [Fact]
    public void Mp3_inside_a_wav_file_is_decoded_as_mp3()
    {
        TestAudio.UseNull();
        var file = new Wav().Fmt(0x55, 1, 44100, 0).Chunk("data", File.ReadAllBytes(Tones.Mp3)).ToBytes();
        using var sound = Sound.Load(Write("wrapped.wav", file));
        Assert.NotNull(sound);
        Assert.Equal(Tones.Mp3Frames, sound.FrameCount);
    }

    [Fact]
    public void Force_mono_applies_to_decoded_files_too()
    {
        TestAudio.UseNull();
        using var sound = Sound.Load(Tones.Ogg, forceMono: true);
        Assert.Equal(1, sound!.ChannelCount);
    }

    [Theory]
    [InlineData("tone440.mp3")]
    [InlineData("tone880.ogg")]
    public void Every_truncation_loads_less_or_nothing_without_throwing(string name)
    {
        TestAudio.UseNull();
        var full = File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Data", name));
        var fullFrames = AudioFile.Decode(full, name)!.FrameCount;
        var loaded = 0;
        for (var length = 0; length < full.Length; length++)
        {
            var audio = AudioFile.Decode(full[..length], name);
            if (audio is null) continue;
            // Vorbis keeps the exact end in its last page: a file cut inside that page decodes its last block whole, so
            // it may come out up to half of the largest Vorbis block (8192) longer than the full file.
            Assert.InRange(audio.FrameCount, 1, fullFrames + 4096);
            loaded++;
        }
        Assert.True(loaded > 0, "no truncation decoded anything");
    }

    [Theory]
    [InlineData("noise.mp3")]
    [InlineData("noise.ogg")]
    [InlineData("noise.wav")]
    [InlineData("noise.dat")]
    public void Noise_and_text_load_as_nothing(string name)
    {
        TestAudio.UseNull();
        var noise = new byte[20000];
        new Random(1).NextBytes(noise);
        Assert.Null(Sound.Load(Write(name, noise)));
        Assert.Null(Sound.Load(Write("text-" + name, "this is not a sound file\n"u8.ToArray())));
    }

    [Fact]
    public void Damaged_bytes_in_the_middle_never_throw()
    {
        TestAudio.UseNull();
        var random = new Random(7);
        foreach (var source in new[] { Tones.Mp3, Tones.Ogg })
        {
            var full = File.ReadAllBytes(source);
            for (var trial = 0; trial < 200; trial++)
            {
                var damaged = (byte[])full.Clone();
                for (var i = 0; i < 8; i++) damaged[random.Next(4, damaged.Length)] = (byte)random.Next(256);
                AudioFile.Decode(damaged, source); // null or some sound; never an exception
            }
        }
    }

    [Fact]
    public void Only_mono_and_stereo_files_are_accepted()
    {
        Assert.False(AudioFile.SupportedChannels(6));
        Assert.True(AudioFile.SupportedChannels(2));
    }

    [CorpusFact]
    public void The_corpus_mp3_and_mp3_in_wav_decode_to_plausible_lengths()
    {
        TestAudio.UseNull();
        // Lengths measured with ffmpeg 9.1 (decoded sample count / rate): 4772736 frames at 44100 Hz stereo, and
        // 56448 frames at 11025 Hz mono. A decoder may differ by a frame or two of MPEG padding.
        var atmos = Path.Combine(CorpusSamples.Folder, "RobHutchinson", "SkyPlateau", "Music", "atmos.mp3");
        var storm = Path.Combine(CorpusSamples.Folder, "Hi-Toro", "Death Island", "snd", "txstorm.wav");

        using var music = Sound.Load(atmos);
        Assert.NotNull(music);
        Assert.Equal(2, music.ChannelCount);
        Assert.Equal(44100, music.SampleRate);
        Assert.InRange((double)music.FrameCount / music.SampleRate, 108.0, 108.4);

        using var thunder = Sound.Load(storm);
        Assert.NotNull(thunder);
        Assert.Equal(1, thunder.ChannelCount);
        Assert.Equal(11025, thunder.SampleRate);
        Assert.InRange((double)thunder.FrameCount / thunder.SampleRate, 5.0, 5.2);
    }
}

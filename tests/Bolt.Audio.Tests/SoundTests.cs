namespace Bolt.Audio.Tests;

public sealed class SoundTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "bolt-audio-tests-" + Guid.NewGuid().ToString("N"));

    public SoundTests() => Directory.CreateDirectory(_folder);

    public void Dispose() => Directory.Delete(_folder, recursive: true);

    private string Write(string name, byte[] bytes)
    {
        var path = Path.Combine(_folder, name);
        File.WriteAllBytes(path, bytes);
        return path;
    }

    [Fact]
    public void A_wav_file_loads_and_plays_for_its_length()
    {
        var backend = TestAudio.UseNull();
        using var sound = Sound.Load(Write("half.wav", Wav.Silence(0.5)));
        Assert.NotNull(sound);
        var channel = sound.Play();
        backend.Advance(0.45);
        Assert.True(channel.IsPlaying);
        backend.Advance(0.1);
        Assert.False(channel.IsPlaying);
    }

    [Fact]
    public void A_missing_or_broken_file_gives_null()
    {
        TestAudio.UseNull();
        Assert.Null(Sound.Load(Path.Combine(_folder, "missing.wav")));
        Assert.Null(Sound.Load(_folder));
        Assert.Null(Sound.Load(""));
        Assert.Null(Sound.Load(Write("text.wav", "hello"u8.ToArray())));
        Assert.Null(Sound.Load(Write("empty.wav", [])));
        Assert.Null(Sound.Load(Write("truncated.wav", Wav.Silence(0.1)[..30])));
    }

    [Fact]
    public void A_file_whose_sizes_are_hostile_loads_quickly_and_small()
    {
        TestAudio.UseNull();
        var file = new Wav().Fmt(1, 2, 44100, 16).Chunk("data", new byte[8], declaredSize: uint.MaxValue - 1).ToBytes();
        var before = GC.GetAllocatedBytesForCurrentThread();
        using var sound = Sound.Load(Write("huge-claim.wav", file));
        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.NotNull(sound);
        Assert.Equal(2, sound.FrameCount);
        Assert.True(allocated < 1_000_000, $"allocated {allocated} bytes");
    }

    [Fact]
    public void Force_mono_mixes_a_stereo_file_down()
    {
        TestAudio.UseNull();
        var path = Write("stereo.wav", Wav.Pcm16(2, 8000, 1000, 3000, -2000, -4000, short.MaxValue, short.MaxValue));
        using var stereo = Sound.Load(path);
        using var mono = Sound.Load(path, forceMono: true);
        Assert.Equal(2, stereo!.ChannelCount);
        Assert.Equal(1, mono!.ChannelCount);
        Assert.Equal(3, mono.FrameCount);
    }

    [Fact]
    public void To_mono_averages_the_two_channels()
    {
        var mono = new PcmAudio(2, 8000, [1000, 3000, -2000, -4000, short.MaxValue, short.MaxValue, short.MinValue, short.MinValue]).ToMono();
        Assert.Equal(1, mono.Channels);
        Assert.Equal(new short[] { 2000, -3000, short.MaxValue, short.MinValue }, mono.Samples);
    }

    [Fact]
    public void Sound_volume_and_pan_are_kept_in_range()
    {
        TestAudio.UseNull();
        using var sound = TestAudio.Sound(0.1);
        sound.Volume = 3;
        sound.Pan = -3;
        Assert.Equal(1f, sound.Volume);
        Assert.Equal(-1f, sound.Pan);
        sound.Volume = float.NaN;
        sound.Pan = float.NaN;
        Assert.Equal(0f, sound.Volume);
        Assert.Equal(0f, sound.Pan);
        sound.Pitch = -5;
        Assert.Equal(-5, sound.Pitch);
        Assert.Equal(8000, sound.Play().Pitch); // not a positive rate: the file's rate
    }
}

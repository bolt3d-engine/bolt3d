using System.Buffers.Binary;

namespace Bolt.Audio.Tests;

/// <summary>Files whose headers claim what would make the reader allocate by the claim: rates, tag sizes, checksums.</summary>
public sealed class HostileHeaderTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "bolt-audio-hostile-" + Guid.NewGuid().ToString("N"));

    public HostileHeaderTests()
    {
        Directory.CreateDirectory(_folder);
        TestAudio.UseNull();
    }

    public void Dispose()
    {
        TestAudio.UseNull();
        Directory.Delete(_folder, recursive: true);
    }

    private string Write(string name, byte[] bytes)
    {
        var path = Path.Combine(_folder, name);
        File.WriteAllBytes(path, bytes);
        return path;
    }

    private static long Allocated(Action action)
    {
        var before = GC.GetAllocatedBytesForCurrentThread();
        action();
        return GC.GetAllocatedBytesForCurrentThread() - before;
    }

    [Theory]
    [InlineData(int.MaxValue)]
    [InlineData(1 << 30)]
    [InlineData(705_601)]
    [InlineData(99)]
    public void A_wav_claiming_an_impossible_rate_loads_and_streams_as_nothing(int rate)
    {
        var path = Write("rate.wav", Wav.Pcm16(1, rate, 1, 2, 3, 4));

        Assert.Null(WavReader.Read(File.ReadAllBytes(path)));
        Assert.True(Allocated(() => Assert.Null(Sound.Load(path))) < 1_000_000);
        Assert.True(Allocated(() => Assert.Null(Music.Play(path))) < 1_000_000);
        Assert.Equal("not a sound file Bolt can decode", Music.LastError);
    }

    [Theory]
    [InlineData(100)]
    [InlineData(705_600)]
    public void Rates_at_the_ends_of_fmod_3s_range_still_load(int rate)
    {
        var path = Write("edge.wav", Wav.Pcm16(1, rate, 1, 2, 3, 4));
        using var sound = Sound.Load(path);
        Assert.NotNull(sound);
        Assert.Equal(rate, sound.SampleRate);
    }

    [Fact]
    public void A_wav_with_more_than_two_channels_is_refused()
    {
        var path = Write("six.wav", Wav.Pcm16(6, 44100, 1, 2, 3, 4, 5, 6));
        Assert.Null(Sound.Load(path));
        Assert.Null(Music.Play(path));
    }

    /// <summary>The checked-in Ogg tone with the identification header's rate replaced and the page checksum
    /// recomputed, so that the rate is what the decoder sees.</summary>
    private static byte[] OggClaimingRate(uint rate)
    {
        var bytes = File.ReadAllBytes(Tones.Ogg);
        var segments = bytes[26];
        var packet = 27 + segments;
        Assert.Equal(1, bytes[packet]); // identification header: 1 "vorbis" version(4) channels(1) rate(4)
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(packet + 12), rate);
        var pageLength = packet + bytes.AsSpan(27, segments).ToArray().Sum(b => b);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(22), 0);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(22), OggCrc(bytes.AsSpan(0, pageLength)));
        return bytes;
    }

    /// <summary>Ogg's page checksum: CRC-32, polynomial 0x04C11DB7, not reflected, starting at 0.</summary>
    private static uint OggCrc(ReadOnlySpan<byte> page)
    {
        uint crc = 0;
        foreach (var b in page)
        {
            crc ^= (uint)b << 24;
            for (var i = 0; i < 8; i++) crc = (crc & 0x80000000) != 0 ? (crc << 1) ^ 0x04C11DB7 : crc << 1;
        }
        return crc;
    }

    [Fact]
    public void The_ogg_patch_keeps_a_valid_file_valid()
    {
        var path = Write("same.ogg", OggClaimingRate(22050));
        using var sound = Sound.Load(path);
        Assert.NotNull(sound);
        Assert.Equal(22050, sound.SampleRate);
    }

    [Theory]
    [InlineData(int.MaxValue)]
    [InlineData(800_000)]
    [InlineData(50)]
    public void An_ogg_claiming_an_impossible_rate_loads_and_streams_as_nothing(int rate)
    {
        var bytes = OggClaimingRate((uint)rate);
        Assert.Null(VorbisDecoder.Open(new MemoryStream(bytes)));
        var path = Write("rate.ogg", bytes);
        Assert.True(Allocated(() => Assert.Null(Sound.Load(path))) < 4_000_000);
        Assert.True(Allocated(() => Assert.Null(Music.Play(path))) < 4_000_000);
    }

    [Fact]
    public void An_ogg_page_with_a_bad_checksum_never_throws()
    {
        var full = File.ReadAllBytes(Tones.Ogg);
        var fullFrames = Sound.Load(Tones.Ogg)!.FrameCount;
        // Each page in turn gets a broken checksum.
        var pages = new List<int>();
        for (var i = 0; i + 4 <= full.Length; i++)
            if (full.AsSpan(i, 4).SequenceEqual("OggS"u8)) pages.Add(i);
        Assert.True(pages.Count > 2);
        foreach (var page in pages)
        {
            var bytes = (byte[])full.Clone();
            bytes[page + 22] ^= 0x5A;
            var path = Write($"crc{page}.ogg", bytes);
            using (var sound = Sound.Load(path))
                if (sound is not null) Assert.InRange(sound.FrameCount, 1, fullFrames + 4096);
            Music.Play(path)?.Stop();
        }
    }

    [Fact]
    public void An_id3_tag_claiming_almost_256_mb_in_a_tiny_file_is_nothing()
    {
        // "ID3", version 3.0, no flags, syncsafe size 0x7F7F7F7F (2^28 - 1 bytes), then a few bytes.
        byte[] bytes = [(byte)'I', (byte)'D', (byte)'3', 3, 0, 0, 0x7F, 0x7F, 0x7F, 0x7F, 1, 2, 3, 4, 5, 6, 7, 8];
        var path = Write("tag.mp3", bytes);
        var elapsed = System.Diagnostics.Stopwatch.StartNew();
        var load = Allocated(() => Assert.Null(Sound.Load(path)));
        Assert.True(load < 4_000_000, $"Sound.Load allocated {load} bytes");
        var play = Allocated(() => Assert.Null(Music.Play(path)));
        Assert.True(play < 4_000_000, $"Music.Play allocated {play} bytes");
        Assert.True(elapsed.Elapsed < TimeSpan.FromSeconds(5));
    }

    [Fact]
    public void An_id3_tag_claiming_more_than_the_file_in_front_of_a_real_mp3_never_throws()
    {
        var mp3 = File.ReadAllBytes(Tones.Mp3);
        byte[] tag = [(byte)'I', (byte)'D', (byte)'3', 3, 0, 0, 0x7F, 0x7F, 0x7F, 0x7F];
        var path = Write("tagged.mp3", [.. tag, .. mp3]);
        using (Sound.Load(path)) { }
        Music.Play(path)?.Stop();
    }

    [Fact]
    public void Stream_buffers_are_sized_from_a_bounded_rate()
    {
        var decoder = new FakeDecoder(channels: 2, sampleRate: int.MaxValue);
        using var stream = new MusicStream(decoder, loop: false, chunkSeconds: 0.25);
        Assert.True(stream.ChunkSamples <= MusicStream.MaxChunkFrames * 2);
    }

    [Fact]
    public void Running_out_of_memory_inside_music_play_returns_null_with_a_reason()
    {
        var device = AudioDevice.Default;
        Assert.Null(Music.Play(device, () => throw new OutOfMemoryException(), loop: false));
        Assert.Equal("out of memory", Music.LastError);
    }

    [Fact]
    public void Music_with_every_source_held_by_a_loop_gives_a_finished_channel_and_says_why()
    {
        TestAudio.UseNull(maxSources: 1);
        using var loop = TestAudio.Sound(0.5);
        loop.Loop = true;
        loop.Play();

        var channel = Music.Play(Tones.Ogg);
        Assert.NotNull(channel);
        Assert.False(channel.IsPlaying);
        Assert.Equal("no free sound channel", Music.LastError);

        TestAudio.UseNull();
        Assert.NotNull(Music.Play(Tones.Ogg));
        Assert.Null(Music.LastError);
    }
}

/// <summary>A decoder that gives silence, for tests that need a stream with a given format.</summary>
internal sealed class FakeDecoder(int channels, int sampleRate) : IAudioDecoder
{
    public int Channels => channels;
    public int SampleRate => sampleRate;
    public int Read(Span<short> samples) => 0;
    public void Rewind() { }
    public void Dispose() { }
}

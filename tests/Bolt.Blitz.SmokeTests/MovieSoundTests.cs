using System.Diagnostics;
using Bolt.Audio;
using Bolt.SmokeTests;
using Bolt.Video;

namespace Bolt.Blitz.SmokeTests;

/// <summary>A movie's sound from hostile files, end to end as OpenMovie opens it: <see cref="MpegAudioStream"/> into
/// <see cref="Music.PlayMpegAudio"/> on the null backend (no window). The program streams are built here from ipb25's
/// video stream and made-up audio packets.</summary>
[Collection(WindowCollection.Name)]
public sealed class MovieSoundTests : IDisposable
{
    public MovieSoundTests() => AudioDevice.UseBackend(() => new NullAudioBackend(manualClock: true), streamThread: false);

    public void Dispose() => AudioDevice.UseNullBackend();

    static byte[] Clip(string name) => File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Movies", name));

    /// <summary>A program stream: a pack header, then the audio packets (stream C0), then ipb25's video stream in packets
    /// (stream E0), each packet with no time stamps.</summary>
    static byte[] ProgramStream(IEnumerable<byte[]> audio)
    {
        var data = new MemoryStream();
        data.Write([0, 0, 1, 0xBA, 0x21, 0x11, 0x11, 0x11, 0x11, 0x80, 0x11, 0x11]);
        void Packet(int stream, ReadOnlySpan<byte> payload)
        {
            var length = payload.Length + 1;
            data.Write([0, 0, 1, (byte)stream, (byte)(length >> 8), (byte)length, 0x0F]);
            data.Write(payload);
        }
        foreach (var payload in audio) Packet(0xC0, payload);
        var video = Clip("ipb25.m1v");
        for (var at = 0; at < video.Length; at += 4096) Packet(0xE0, video.AsSpan(at, Math.Min(4096, video.Length - at)));
        return data.ToArray();
    }

    /// <summary>Opens the movie's sound as OpenMovie does; null when there is none.</summary>
    static Channel? OpenSound(Stream file) => MpegAudioStream.Open(file) is { } audio ? Music.PlayMpegAudio(audio) : null;

    /// <summary><paramref name="prefix"/> zero bytes, then an ID3v2 tag header ("ID3", version 4.0, no flags, the largest
    /// syncsafe size: 256 MB) and a little of what a tag could hold.</summary>
    static byte[] HugeTag(int prefix = 0)
    {
        var tag = new byte[prefix + 64];
        "ID3"u8.CopyTo(tag.AsSpan(prefix));
        tag[prefix + 3] = 4;
        tag[prefix + 6] = tag[prefix + 7] = tag[prefix + 8] = tag[prefix + 9] = 0x7F;
        return tag;
    }

    /// <summary>Opens the movie's sound and plays it to its end on the null backend (the refill pumped here, on this
    /// thread): it either does not start or plays, and what it allocates stays below 4 MB (NLayer would allocate twice a
    /// tag's claimed size).</summary>
    static void AssertPlaysWithinBounds(byte[] file)
    {
        var backend = (NullAudioBackend)AudioDevice.Default.Backend;
        var before = GC.GetAllocatedBytesForCurrentThread();
        var channel = OpenSound(new MemoryStream(file));
        for (var t = 0; t < 40 && channel is { IsPlaying: true }; t++)
        {
            backend.Advance(0.05);
            AudioDevice.Default.PumpStreams();
        }
        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.True(allocated < 4 << 20, $"{allocated} bytes allocated");
        channel?.Stop();
    }

    [Fact]
    public void Sound_starting_with_an_ID3_tag_claiming_256_MB_does_not_allocate_it()
    {
        var file = ProgramStream([HugeTag()]);
        using (var picture = MoviePlayer.Open(new MemoryStream(file)))
            Assert.NotNull(picture);   // the picture plays
        AssertPlaysWithinBounds(file);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(7)]
    public void An_ID3_tag_after_a_few_bytes_does_not_allocate_its_size(int prefix) =>
        AssertPlaysWithinBounds(ProgramStream([HugeTag(prefix)]));

    [Fact]
    public void An_ID3_tag_split_across_two_audio_packets_does_not_allocate_its_size()
    {
        var tag = HugeTag(5);
        AssertPlaysWithinBounds(ProgramStream([tag[..7], tag[7..]]));   // "ID" ends the first packet, "3" starts the next
    }

    [Fact]
    public void An_ID3_tag_after_frames_of_sound_does_not_allocate_its_size()
    {
        var sound = Clip("sound30.mp2");
        AssertPlaysWithinBounds(ProgramStream([sound[..(4 * 288)], HugeTag(), sound[(4 * 288)..]]));   // 288-byte frames
    }

    [Fact]
    public void Sound_of_3_MiB_of_junk_is_given_up_quickly_after_a_bounded_read()
    {
        var random = new Random(11);
        var junk = Enumerable.Range(0, 3 * 1024 / 2).Select(_ =>
        {
            var payload = new byte[2048];
            random.NextBytes(payload);
            return payload;
        });
        var source = new CountingStream(ProgramStream(junk));
        var watch = Stopwatch.StartNew();
        var channel = OpenSound(source);
        watch.Stop();
        Assert.True(channel is null or { IsPlaying: false }, "junk plays");
        Assert.True(watch.ElapsedMilliseconds < 5000, $"took {watch.ElapsedMilliseconds} ms");
        // NLayer gives up on its own: 1,507,328 bytes were read here, the same with 30 MiB of junk, so no byte budget is
        // needed on the movie-sound path. The limit leaves room for read-ahead and stays well below the 3 MiB of junk.
        Assert.True(source.Count <= 2 << 20, $"{source.Count} bytes read");
    }

    [Fact]
    public void The_sound_of_sound30_plays_to_its_end()
    {
        var backend = (NullAudioBackend)AudioDevice.Default.Backend;
        var channel = OpenSound(new MemoryStream(Clip("sound30.mpg")));
        Assert.NotNull(channel);
        Assert.True(channel.IsPlaying);
        var source = backend.GetSource(channel.Source);
        for (var t = 0; t < 40; t++)
        {
            backend.Advance(0.05);
            AudioDevice.Default.PumpStreams();
        }
        Assert.False(channel.IsPlaying);
        Assert.Equal(28 * 1152, source.FramesQueued);   // every layer II frame of the clip's sound
    }

    sealed class CountingStream(byte[] data) : MemoryStream(data)
    {
        public long Count { get; private set; }

        public override int Read(byte[] buffer, int offset, int count)
        {
            var n = base.Read(buffer, offset, count);
            Count += n;
            return n;
        }

        public override int Read(Span<byte> buffer)
        {
            var n = base.Read(buffer);
            Count += n;
            return n;
        }
    }
}

namespace Bolt.Video.Tests;

public class HostileFileTests
{
    /// <summary>Runs the body on its own task and fails when it throws or takes longer than 20 seconds.</summary>
    private static void Guarded(Action body)
    {
        var task = Task.Run(body);
        Assert.True(task.Wait(TimeSpan.FromSeconds(20)), "took longer than 20 seconds");
    }

    /// <summary>Opens the bytes and, when that works, plays on in frame steps until the movie ends.</summary>
    private static void OpenAndPlay(byte[] data, int maxSide = 2048)
    {
        using var player = MoviePlayer.Open(new MemoryStream(data), maxSide);
        if (player is null) return;
        for (var i = 1; i <= 30 && player.Advance(i / 25.0); i++) _ = player.Pixels.Length;
    }

    [Fact]
    public void Missing_empty_tiny_and_wrong_files_do_not_open() => Guarded(() =>
    {
        Assert.Null(MoviePlayer.Open(Path.Combine(AppContext.BaseDirectory, "no", "such.mpg")));
        Assert.Null(MoviePlayer.Open(AppContext.BaseDirectory));
        Assert.Null(MoviePlayer.Open(new MemoryStream([])));
        Assert.Null(MoviePlayer.Open(new MemoryStream([1, 2, 3])));
        Assert.Null(MoviePlayer.Open(new MemoryStream(Enumerable.Repeat((byte)0x55, 16).ToArray())));
        var png = new byte[200];
        new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }.CopyTo(png, 0);
        Assert.Null(MoviePlayer.Open(new MemoryStream(png)));
        Assert.Null(MoviePlayer.Open(Clips.Path("mpeg2.mpg")));
    });

    [Fact]
    public void Every_truncation_of_a_clip_opens_or_not_and_plays_to_an_end() => Guarded(() =>
    {
        var data = Clips.Bytes("ipb25.mpg");
        for (var length = 0; length <= data.Length; length++) OpenAndPlay(data[..length]);
    });

    [Fact]
    public void Seeded_corruptions_never_throw() => Guarded(() =>
    {
        foreach (var clip in new[] { "ipb25.mpg", "sound30.mpg" })
        {
            var original = Clips.Bytes(clip);
            for (var seed = 0; seed < 2000; seed++)
            {
                var random = new Random(seed);
                var data = (byte[])original.Clone();
                for (var n = random.Next(1, 9); n > 0; n--) data[random.Next(data.Length)] = (byte)random.Next(256);
                OpenAndPlay(data);
            }
        }
    });

    [Fact]
    public void Runs_of_start_codes_only() => Guarded(() =>
    {
        foreach (byte lead in new byte[] { 0xB3, 0xBA })
        {
            var codes = new byte[400_000];
            for (var i = 0; i < codes.Length; i += 4) codes[i + 2] = 1;
            codes[3] = lead; // the run is parsed only when the data looks like MPEG
            OpenAndPlay(codes);
        }

        var packets = new List<byte> { 0, 0, 1, 0xBA };
        for (var i = 0; i < 100_000; i++) packets.AddRange([0, 0, 1, 0xE0, 0, 0]);
        OpenAndPlay([.. packets]);
    });

    [Fact]
    public void A_file_without_video_is_not_read_past_the_probe_limit() => Guarded(() =>
    {
        // A pack header, then empty audio packets forever (3 MiB): Open gives up near ProbeBytes.
        var data = new byte[3 << 20];
        new byte[] { 0, 0, 1, 0xBA }.CopyTo(data, 0);
        for (var i = 4; i + 6 <= data.Length; i += 6)
            new byte[] { 0, 0, 1, 0xC0, 0, 0 }.CopyTo(data, i);
        var counting = new CountingStream(data);
        Assert.Null(MoviePlayer.Open(counting));
        Assert.True(counting.Total < MoviePlayer.ProbeBytes + (256 << 10), $"read {counting.Total} bytes");
    });

    [Fact]
    public void Damaged_data_meets_the_jump_path() => Guarded(() =>
    {
        var original = Clips.Bytes("long.mpg");
        for (var seed = 0; seed < 300; seed++)
        {
            var random = new Random(seed);
            var data = (byte[])original.Clone();
            for (var n = random.Next(1, 9); n > 0; n--) data[random.Next(data.Length)] = (byte)random.Next(256);
            using var player = MoviePlayer.Open(new MemoryStream(data));
            if (player is null) continue;
            for (var i = 1; i <= 3 && player.Advance(i * 2.0); i++) _ = player.Pixels.Length;
        }
    });

    private sealed class CountingStream(byte[] data) : MemoryStream(data)
    {
        public long Total { get; private set; }

        public override int Read(byte[] buffer, int offset, int count)
        {
            var n = base.Read(buffer, offset, count);
            Total += n;
            return n;
        }

        public override int Read(Span<byte> buffer)
        {
            var n = base.Read(buffer);
            Total += n;
            return n;
        }
    }

    [Fact]
    public void A_header_claiming_a_huge_picture_allocates_nothing_large() => Guarded(() =>
    {
        var data = Clips.Bytes("bare.m1v");
        Assert.Equal(new byte[] { 0, 0, 1, 0xB3 }, data[..4]);
        data[4] = 0xFF; // width 4095, height 4095
        data[5] = 0xFF;
        data[6] = 0xFF;
        var before = GC.GetAllocatedBytesForCurrentThread();
        using var player = MoviePlayer.Open(new MemoryStream(data));
        var grown = GC.GetAllocatedBytesForCurrentThread() - before;
        Assert.Null(player);
        Assert.True(grown < 4 << 20, $"allocated {grown} bytes");
    });

    [Fact]
    public void The_size_limit_argument_is_honoured()
    {
        using var player = MoviePlayer.Open(Clips.Path("ipb25.mpg"), 32);
        Assert.Null(player);
    }
}

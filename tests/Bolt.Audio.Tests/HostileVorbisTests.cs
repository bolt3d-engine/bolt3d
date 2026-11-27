using System.Buffers.Binary;
using System.Diagnostics;

namespace Bolt.Audio.Tests;

/// <summary>
/// Ogg Vorbis files made to hurt: each is the tone fixture with one header field changed and the page checksums put
/// right, a few kilobytes that NVorbis by itself answers with a gigabyte of tables, an endless loop or (once its code
/// is hot) a write outside an array. <see cref="GuardedVorbisPackets"/> has to refuse them before NVorbis sees them:
/// every one fails to load, or loads as plain sound, at once and in little memory.
/// </summary>
public sealed class HostileVorbisTests : IDisposable
{
    private static readonly TimeSpan TimeLimit = TimeSpan.FromSeconds(10);
    private const long AllocationLimit = 8L << 20;
    private const ulong CodebookSync = 0x564342;

    private readonly byte[] _tone = File.ReadAllBytes(Tones.Ogg);

    public HostileVorbisTests() => TestAudio.UseNull();

    public void Dispose() => TestAudio.UseNull();

    /// <summary>Decodes the file as <see cref="Sound.Load"/> does, on a thread of its own: an endless loop fails the
    /// test instead of hanging it.</summary>
    private static PcmAudio? Decode(byte[] file)
    {
        PcmAudio? audio = null;
        Exception? thrown = null;
        long allocated = 0;
        var work = new Thread(() =>
        {
            var before = GC.GetAllocatedBytesForCurrentThread();
            try
            {
                audio = AudioFile.Decode(file, "hostile.ogg");
            }
            catch (Exception e)
            {
                thrown = e;
            }
            allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        }) { IsBackground = true, Name = "Bolt.Audio hostile file" };
        var clock = Stopwatch.StartNew();
        work.Start();
        Assert.True(work.Join(TimeLimit), $"still decoding after {TimeLimit.TotalSeconds} s");
        Assert.True(thrown is null, $"{thrown}");
        Assert.True(allocated <= AllocationLimit, $"allocated {allocated:N0} bytes in {clock.ElapsedMilliseconds} ms");
        return audio;
    }

    [Fact]
    public void The_fixture_itself_still_decodes_and_its_headers_are_read_to_their_end()
    {
        Assert.Equal(Tones.OggFrames, Decode(_tone)!.FrameCount);

        // The guard reads all 35 codebooks of the fixture in step with NVorbis: it sees every one of their entries.
        using var container = new NVorbis.Ogg.ContainerReader(new MemoryStream(_tone), closeOnDispose: true);
        long entries = 0, values = 0;
        var setups = 0;
        container.NewStreamCallback = packets =>
        {
            for (var packet = packets.GetNextPacket(); packet is not null && setups == 0; packet = packets.GetNextPacket())
            {
                Assert.True(VorbisHeaders.Fit(packet, long.MaxValue, long.MaxValue, out var e, out var v));
                if (e == 0) continue;
                (entries, values) = (e, v);
                setups++;
            }
            return false;
        };
        container.TryInit();
        Assert.Equal(1, setups);
        Assert.Equal((FixtureEntries, FixtureValues), (entries, values));
        Assert.True(entries * 20 < VorbisHeaders.MaxCodebookEntries && values * 20 < VorbisHeaders.MaxCodebookValues);
    }

    /// <summary>The guard's own verdict on the file's setup header. A file the guard lets through may still fail to load
    /// for a later reason of NVorbis's, so "does not load" alone does not show that the guard refused it.</summary>
    private static bool SetupHeaderFits(byte[] file)
    {
        using var container = new NVorbis.Ogg.ContainerReader(new MemoryStream(file), closeOnDispose: true);
        bool? fits = null;
        container.NewStreamCallback = packets =>
        {
            for (var packet = packets.GetNextPacket(); packet is not null && fits is null; packet = packets.GetNextPacket())
            {
                var kind = packet.TryPeekBits(8, out _);
                packet.Reset();
                if (kind == 5) fits = VorbisHeaders.Fit(packet);
            }
            return false;
        };
        container.TryInit();
        Assert.NotNull(fits);
        return fits.Value;
    }

    /// <summary>What the fixture's setup header declares, counted with a separate reader of the format.</summary>
    private const long FixtureEntries = 4130, FixtureValues = 7854;

    [Fact]
    public void The_checksums_these_tests_write_are_ogg_checksums()
    {
        var copy = (byte[])_tone.Clone();
        OggPages.FixChecksums(copy);
        Assert.Equal(_tone, copy); // an undamaged file's checksums are right already: the helper finds the same ones
    }

    [Fact]
    public void An_ordered_codebook_whose_runs_never_come_is_refused_instead_of_read_for_ever()
    {
        // 8 entries, ordered, first length 1, and then nothing: NVorbis reads runs of 0 entries without end.
        var file = OggPages.WithCodebooks(_tone, 1, bits => bits.Write(CodebookSync, 24).Write(1, 16).Write(8, 24).Write(1, 1).Write(0, 5));
        Assert.Null(Decode(file));
    }

    [Theory]
    [InlineData((1 << 24) - 1)] // NVorbis alone: 940 MB and six seconds
    [InlineData(VorbisHeaders.MaxCodebookEntries + 1)]
    public void A_codebook_with_more_entries_than_the_limit_is_refused(int entries)
    {
        var runBits = 32 - int.LeadingZeroCount(entries);
        var file = OggPages.WithCodebooks(_tone, 1, bits => bits.Write(CodebookSync, 24).Write(1, 16).Write((ulong)entries, 24)
            .Write(1, 1).Write(23, 5).Write((ulong)entries, runBits).Write(0, 4));
        Assert.Null(Decode(file));
    }

    [Fact]
    public void Many_codebooks_are_counted_together()
    {
        // 256 codebooks of 2^11 entries each: every one is modest, together they are twice the limit.
        var file = OggPages.WithCodebooks(_tone, 256, bits =>
        {
            for (var book = 0; book < 256; book++)
                bits.Write(CodebookSync, 24).Write(1, 16).Write(1 << 11, 24).Write(1, 1).Write(10, 5).Write(1 << 11, 12).Write(0, 4);
        });
        Assert.Null(Decode(file));
    }

    [Theory]
    [InlineData(1, 1 << 13, 1 << 13)] // NVorbis alone: a table of 2^26 values, 256 MB (2^15 by 2^15 would be 4 GB)
    [InlineData(2, 1 << 13, 1 << 13)]
    [InlineData(3, 4, 4)] // a kind of lookup that does not exist
    [InlineData(1, 0, 16)] // no dimensions: the table's size cannot be worked out
    public void A_codebook_with_a_lookup_table_beyond_the_limit_or_beyond_the_format_is_refused(int kind, int dimensions, int entries)
    {
        var runBits = 32 - int.LeadingZeroCount(entries);
        var file = OggPages.WithCodebooks(_tone, 1, bits => bits.Write(CodebookSync, 24).Write((ulong)dimensions, 16).Write((ulong)entries, 24)
            .Write(1, 1).Write((ulong)(runBits - 2), 5).Write((ulong)entries, runBits)
            .Write((ulong)kind, 4).Write(0, 32).Write(0, 32).Write(0, 4).Write(0, 1));
        Assert.False(SetupHeaderFits(file));
        Assert.Null(Decode(file));
    }

    [Fact]
    public void An_ordered_codebook_whose_run_is_longer_than_its_entries_is_refused_by_the_guard()
    {
        // 4 entries, ordered, first length 1, and a run of 7: NVorbis alone writes past its table of lengths and is
        // stopped only by the array's bounds check.
        var file = OggPages.WithCodebooks(_tone, 1, bits => bits.Write(CodebookSync, 24).Write(1, 16).Write(4, 24).Write(1, 1)
            .Write(0, 5).Write(7, 3).Write(0, 4));
        Assert.False(SetupHeaderFits(file));
        Assert.Null(Decode(file));
    }

    [Fact]
    public void Codewords_of_32_bits_are_refused_also_once_the_decoder_is_hot()
    {
        // Warm: on .NET 10.0.202 NVorbis's codebook builder, compiled a second time, no longer throws for a codeword
        // of 32 bits but writes past its table, and the process dies with an access violation. Whether this run would
        // have got that far or not, the file has to be refused before NVorbis builds anything.
        for (var i = 0; i < 600; i++)
        {
            using var decoder = VorbisDecoder.Open(new MemoryStream(_tone));
            Assert.NotNull(decoder);
        }
        Thread.Sleep(300);

        // Lengths 1, 2, 3 and 32, each written out.
        var plain = OggPages.WithCodebooks(_tone, 1, bits => bits.Write(CodebookSync, 24).Write(1, 16).Write(4, 24).Write(0, 1).Write(0, 1)
            .Write(0, 5).Write(1, 5).Write(2, 5).Write(31, 5).Write(0, 4));
        // Ordered: one entry each of 31, 32 and 33 bits.
        var ordered = OggPages.WithCodebooks(_tone, 1, bits => bits.Write(CodebookSync, 24).Write(1, 16).Write(3, 24).Write(1, 1)
            .Write(30, 5).Write(1, 2).Write(1, 2).Write(1, 1).Write(0, 4));
        Assert.False(SetupHeaderFits(plain));
        Assert.False(SetupHeaderFits(ordered));
        for (var i = 0; i < 50; i++)
        {
            Assert.Null(Decode(plain));
            Assert.Null(Decode(ordered));
        }
    }

    [Theory]
    [InlineData(0xFF)] // both 32768: NVorbis alone is still at its first block ten seconds later
    [InlineData(0xE8)] // long blocks of 16384
    [InlineData(0x85)] // short blocks of 32
    [InlineData(0x89)] // short blocks (512) longer than long ones (256)
    public void Block_sizes_the_format_does_not_have_are_refused(byte sizes)
    {
        var file = (byte[])_tone.Clone();
        var header = file.AsSpan().IndexOf("vorbis"u8);
        Assert.Equal(0xAA, file[header + 28]); // the fixture's: 1024 and 1024
        file[header + 28] = sizes;
        OggPages.FixChecksums(file);
        Assert.Null(Decode(file));
    }

    [Theory]
    [InlineData(0x7FFFFFC7u, null)] // a vendor string of 2 GB
    [InlineData(null, 0x10000000u)] // 2^28 comments: an array of 2 GB
    [InlineData(null, 0xFFFFFFFFu)]
    public void A_comment_header_that_claims_more_than_it_holds_is_refused(uint? vendorLength, uint? comments)
    {
        var file = (byte[])_tone.Clone();
        var at = file.AsSpan().IndexOf("\u0003vorbis"u8) + 7;
        var vendor = BinaryPrimitives.ReadInt32LittleEndian(file.AsSpan(at));
        if (vendorLength is { } length) BinaryPrimitives.WriteUInt32LittleEndian(file.AsSpan(at), length);
        if (comments is { } count) BinaryPrimitives.WriteUInt32LittleEndian(file.AsSpan(at + 4 + vendor), count);
        OggPages.FixChecksums(file);
        Assert.Null(Decode(file));
    }

    private byte[] WithLastPosition(long position)
    {
        var file = (byte[])_tone.Clone();
        var last = OggPages.Starts(file)[^1];
        BinaryPrimitives.WriteInt64LittleEndian(file.AsSpan(last + 6), position);
        OggPages.FixChecksums(file);
        return file;
    }

    [Theory]
    [InlineData(long.MaxValue)] // NVorbis alone never comes back from this one
    [InlineData(1L << 40)]
    [InlineData(5000L)]
    public void A_last_page_that_ends_the_sound_after_its_last_block_plays_to_the_end_of_that_block(long position) =>
        Assert.Equal(4608, Decode(WithLastPosition(position))!.FrameCount); // the fixture's blocks uncut

    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    public void A_page_of_junk_in_mid_stream_does_not_stall_the_cut_at_the_end(int before)
    {
        // A page holding one packet that is no sound, put in before a page of sound with that page's own header (its
        // number and position): NVorbis gives the rest of the block before it without overlap and loses count by that
        // much, and then, cutting its last block by more than the block holds, never comes back (put in before the
        // first page of sound it does no harm). With the cut made in Bolt.Audio the sound just ends early.
        var at = OggPages.Starts(_tone)[before];
        var junk = new byte[28 + 4];
        _tone.AsSpan(at, 27).CopyTo(junk);
        junk[5] = 0; // not the last page
        junk[26] = 1; // one segment, of 4 bytes (zeros)
        junk[27] = 4;
        byte[] file = [.. _tone.AsSpan(0, at), .. junk, .. _tone.AsSpan(at)];
        OggPages.FixChecksums(file);
        var audio = Decode(file);
        Assert.True(audio is null || audio.FrameCount <= Tones.OggFrames, $"{audio?.FrameCount} frames");
    }

    [Theory]
    [InlineData(long.MinValue)]
    [InlineData(-1L)]
    [InlineData(0L)]
    [InlineData(4000L)] // before the end of the page before it (4096)
    public void A_last_page_that_ends_the_sound_before_the_page_before_it_is_bad_data_not_an_endless_loop(long position)
    {
        // NVorbis's page reader refuses the page itself: the sound ends at the page before it, or does not load.
        var audio = Decode(WithLastPosition(position));
        Assert.True(audio is null || audio.FrameCount <= 4096);
    }

    [Theory]
    [InlineData(4409L, 4409)]
    [InlineData(4300L, 4300)]
    [InlineData(4096L, 4096)]
    public void A_last_page_that_ends_the_sound_early_but_possibly_still_cuts_it_there(long position, int frames) =>
        Assert.Equal(frames, Decode(WithLastPosition(position))!.FrameCount);
}

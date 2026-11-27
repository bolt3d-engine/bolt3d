using NVorbis.Contracts;

namespace Bolt.Audio;

/// <summary>
/// Stands between NVorbis's Ogg reader and its Vorbis decoder and refuses the header packets NVorbis cannot be trusted
/// with. NVorbis sizes its tables from numbers in the comment and setup headers without checking them against anything:
/// a file of a few kilobytes can claim a codebook of 2^24 entries (about a gigabyte of tables each, and up to 256 of
/// them), a lookup table of entries times dimensions, or 2^32 comments; an "ordered" codebook whose entry counts
/// run past the end of the packet makes it loop for ever; a codeword of 32 bits or more makes it write outside its
/// tables (see <see cref="VorbisHeaders.MaxCodewordLength"/>); block sizes outside the format's stall it. Each header
/// packet is read here first, with the same steps NVorbis takes, and one that would cost more than
/// <see cref="VorbisHeaders.MaxCodebookEntries"/> or <see cref="VorbisHeaders.MaxCodebookValues"/>, or that ends
/// before its tables do, is an <see cref="InvalidDataException"/>: the file is then not a sound Bolt can decode.
/// <para>Audio packets pass untouched, but for one thing: the position the stream's last packet carries, where the
/// sound ends, is taken off it and kept in <see cref="EndPosition"/>. NVorbis cuts its last block down to that position
/// with 32-bit arithmetic on a 64-bit difference and without asking whether the block is that long: a position far
/// off (or an ordinary one after an empty or non-audio packet has made NVorbis lose count) leaves it with a block of
/// negative length, which it then tries to copy for ever. <see cref="VorbisDecoder"/> makes the cut instead.</para>
/// One instance per decoder.
/// </summary>
internal sealed class GuardedVorbisPackets(IPacketProvider inner) : IPacketProvider
{
    public bool CanSeek => inner.CanSeek;

    public int StreamSerial => inner.StreamSerial;

    public IPacket GetNextPacket() => Checked(inner.GetNextPacket());

    public IPacket PeekNextPacket() => Checked(inner.PeekNextPacket());

    public long SeekTo(long granulePos, int preRoll, GetPacketGranuleCount getPacketGranuleCount) =>
        inner.SeekTo(granulePos, preRoll, getPacketGranuleCount);

    public long GetGranuleCount() => inner.GetGranuleCount();

    /// <summary>Where the stream's last packet says the sound ends, in frames from the start of the stream (in the
    /// positions <c>StreamDecoder.SamplePosition</c> counts in); null until that packet has come by.</summary>
    public long? EndPosition { get; private set; }

    private IPacket Checked(IPacket packet)
    {
        if (packet is null) return packet!;
        if (!VorbisHeaders.Fit(packet))
            throw new InvalidDataException("a Vorbis header claims sizes Bolt does not decode, or ends before its tables do");
        if (packet.IsEndOfStream && packet.GranulePosition is { } end)
        {
            if (packet is not NVorbis.DataPacket data) throw new InvalidDataException("the last Vorbis packet cannot be changed");
            EndPosition = end;
            data.GranulePosition = null;
        }
        return packet;
    }
}

/// <summary>The checks of <see cref="GuardedVorbisPackets"/> on the three Vorbis headers.</summary>
internal static class VorbisHeaders
{
    /// <summary>The most codebook entries one setup header may declare, all its codebooks together. NVorbis keeps about
    /// 56 bytes an entry while it builds a codebook: 15 MB at this limit. Measured on 62 files made by libvorbis and
    /// by ffmpeg's own encoder (quality -1 to 10, 8 to 96 kHz, mono and stereo): at most 11,813 entries, 61,254 lookup
    /// values and codewords of 22 bits.</summary>
    internal const int MaxCodebookEntries = 1 << 18;

    /// <summary>The most lookup values (entries times dimensions, over the codebooks that have a lookup table) one
    /// setup header may declare: 4 to 12 bytes each in NVorbis, 16 to 50 MB at this limit. libvorbis itself refuses a
    /// codebook of more than about 2^24.</summary>
    internal const int MaxCodebookValues = 1 << 22;

    /// <summary>The longest codeword NVorbis can build: it has room for lengths 1 to 31. A codebook with a codeword of
    /// 32 bits (the format allows it, no encoder writes it) or more (an "ordered" codebook can count past 32) is an
    /// IndexOutOfRangeException inside NVorbis at best. At worst, measured on .NET 10.0.202 once that code has been
    /// compiled again with profile data (a few hundred opened Ogg files do it), the check that should throw is missing
    /// from the compiled code, NVorbis writes past its table and the process dies with an access violation.</summary>
    internal const int MaxCodewordLength = 31;

    /// <summary>False when NVorbis must not be given the packet: it is an identification header with block sizes the
    /// format does not have, or a comment or setup header that claims more than the limits, or more than the packet
    /// holds. Anything else (an audio packet, a header NVorbis will refuse by itself at once) is true. The packet is
    /// left rewound.</summary>
    public static bool Fit(IPacket packet) => Fit(packet, MaxCodebookEntries, MaxCodebookValues, out _, out _);

    /// <summary><see cref="Fit(IPacket)"/> with the limits given, also telling what a setup header declares.</summary>
    internal static bool Fit(IPacket packet, long maxEntries, long maxValues, out long entries, out long values)
    {
        entries = values = 0;
        var kind = packet.TryPeekBits(8, out var got);
        if (got != 8 || (kind != 1 && kind != 3 && kind != 5)) return true;
        try
        {
            var bits = new Bits(packet);
            bits.Read(8);
            foreach (var letter in "vorbis"u8)
                if (bits.Read(8) != letter) return true;
            return kind switch
            {
                1 => BlockSizesFit(ref bits),
                3 => CommentsFit(ref bits),
                _ => CodebooksFit(ref bits, maxEntries, maxValues, ref entries, ref values),
            };
        }
        finally
        {
            packet.Reset();
        }
    }

    /// <summary>The identification header: the two block sizes have to be powers of two from 64 to 8192, the short
    /// one not above the long one, as the format says. NVorbis takes any exponent up to 15 and either order, and with
    /// them does not come back from its first block within any time worth waiting for.</summary>
    private static bool BlockSizesFit(ref Bits bits)
    {
        bits.Skip(32 + 8 + 32 + 3 * 32); // version, channels, rate (both checked once the decoder is made), three bit rates
        int small = (int)bits.Read(4), large = (int)bits.Read(4);
        return !bits.Short && small >= 6 && large <= 13 && small <= large;
    }

    /// <summary>The comment header: NVorbis makes an array of as many strings as the header says, and a buffer of each
    /// string's claimed length, before it finds out whether the packet holds them. True when it does hold them all.</summary>
    private static bool CommentsFit(ref Bits bits)
    {
        bits.Skip((long)bits.Read(32) * 8); // the vendor string
        var count = bits.Read(32);
        for (ulong i = 0; i < count && !bits.Short; i++) bits.Skip((long)bits.Read(32) * 8);
        return !bits.Short;
    }

    /// <summary>The codebooks at the start of the setup header, read as NVorbis's Codebook.Init reads them.</summary>
    private static bool CodebooksFit(ref Bits bits, long maxEntries, long maxValues, ref long entriesTotal, ref long valuesTotal)
    {
        var books = (int)bits.Read(8) + 1;
        for (var book = 0; book < books; book++)
        {
            var sync = bits.Read(24);
            if (bits.Short) return false;
            if (sync != 0x564342) return true; // NVorbis refuses the header here, having made only the books counted so far
            int dimensions = (int)bits.Read(16), entries = (int)bits.Read(24);
            if (bits.Short) return false;
            entriesTotal += entries;
            if (entriesTotal > maxEntries) return false;

            if (bits.Read(1) != 0)
            {
                // Ordered: runs of entries of one length. A run longer than what is left is invalid, and only an array's
                // bounds check stops NVorbis there (not relied on: see MaxCodewordLength); runs of 0 are what it loops on
                // for ever once the packet has ended (it reads zeros from there on).
                var length = (int)bits.Read(5) + 1;
                for (var entry = 0; entry < entries; length++)
                {
                    var run = (int)bits.Read(ILog(entries - entry));
                    if (bits.Short) return false;
                    if (run > entries - entry) return false;
                    if (run > 0 && length > MaxCodewordLength) return false;
                    entry += run;
                }
            }
            else
            {
                var sparse = bits.Read(1) != 0;
                for (var entry = 0; entry < entries && !bits.Short; entry++)
                    if ((!sparse || bits.Read(1) != 0) && (int)bits.Read(5) + 1 > MaxCodewordLength) return false;
            }

            var lookup = (int)bits.Read(4);
            if (bits.Short) return false;
            if (lookup == 0) continue;
            // Kinds above 2 do not exist; NVorbis would read them as kind 2. Kind 1 without dimensions has no size.
            if (lookup > 2 || (lookup == 1 && dimensions == 0)) return false;
            valuesTotal += (long)entries * dimensions;
            if (valuesTotal > maxValues) return false;
            bits.Skip(64); // the least value and the step
            var valueBits = (int)bits.Read(4) + 1;
            bits.Read(1);
            bits.Skip((lookup == 1 ? Lookup1Values(entries, dimensions) : (long)entries * dimensions) * valueBits);
            if (bits.Short) return false;
        }
        return true;
    }

    /// <summary>How many values a lookup table of kind 1 stores: the largest whole r with r^dimensions at most entries,
    /// worked out exactly as NVorbis does, so that both read the same bits.</summary>
    private static long Lookup1Values(int entries, int dimensions)
    {
        var r = (int)Math.Floor(Math.Exp(Math.Log(entries) / dimensions));
        if (Math.Floor(Math.Pow(r + 1, dimensions)) <= entries) r++;
        return r;
    }

    /// <summary>The number of bits needed to write <paramref name="x"/> (0 for 0), Vorbis's ilog.</summary>
    private static int ILog(int x)
    {
        var bits = 0;
        for (; x > 0; x >>= 1) bits++;
        return bits;
    }

    /// <summary>Reads a packet's bits and remembers whether any read or skip went past its end (NVorbis itself gives
    /// zeros there and carries on).</summary>
    private ref struct Bits(IPacket packet)
    {
        private readonly IPacket _packet = packet;
        private bool _short;

        public readonly bool Short => _short || _packet.IsShort;

        public ulong Read(int count)
        {
            if (count == 0) return 0;
            var value = _packet.TryPeekBits(count, out var got);
            if (got < count) _short = true;
            _packet.SkipBits(count);
            return value;
        }

        public void Skip(long count)
        {
            for (; count > 0 && !Short; count -= 1 << 30) _packet.SkipBits((int)Math.Min(count, 1 << 30));
        }
    }
}

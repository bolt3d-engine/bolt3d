using System.Buffers.Binary;

namespace Bolt.Audio.Tests;

/// <summary>What the tests need of the Ogg container to make damaged and hostile files that still get past its page
/// checksums, and so reach the Vorbis decoder.</summary>
internal static class OggPages
{
    /// <summary>Writes the right checksum into every Ogg page that can still be told apart (capture pattern "OggS" and
    /// a whole page inside the file), following the page structure as it now stands.</summary>
    public static void FixChecksums(byte[] bytes)
    {
        var at = 0;
        while (at + 27 <= bytes.Length)
        {
            if (!bytes.AsSpan(at).StartsWith("OggS"u8))
            {
                at++;
                continue;
            }
            int segments = bytes[at + 26];
            if (at + 27 + segments > bytes.Length) return;
            var length = 27 + segments;
            for (var k = 0; k < segments; k++) length += bytes[at + 27 + k];
            if (at + length > bytes.Length) return;
            var page = bytes.AsSpan(at, length);
            page.Slice(22, 4).Clear();
            BinaryPrimitives.WriteUInt32LittleEndian(page.Slice(22, 4), Crc(page));
            at += length;
        }
    }

    /// <summary>Ogg's page checksum: CRC-32 with polynomial 0x04C11DB7, most significant bit first, starting at 0.</summary>
    private static uint Crc(ReadOnlySpan<byte> data)
    {
        uint crc = 0;
        foreach (var b in data)
        {
            crc ^= (uint)b << 24;
            for (var bit = 0; bit < 8; bit++) crc = (crc & 0x80000000) != 0 ? (crc << 1) ^ 0x04C11DB7 : crc << 1;
        }
        return crc;
    }

    /// <summary>Where each page of the file starts.</summary>
    public static List<int> Starts(byte[] bytes)
    {
        var starts = new List<int>();
        for (var at = 0; at + 27 <= bytes.Length;)
        {
            if (!bytes.AsSpan(at).StartsWith("OggS"u8)) break;
            starts.Add(at);
            int segments = bytes[at + 26];
            var length = 27 + segments;
            for (var k = 0; k < segments; k++) length += bytes[at + 27 + k];
            at += length;
        }
        return starts;
    }

    /// <summary>Writes bits the way Vorbis packs them: the first bit written is the lowest bit of the first byte.</summary>
    public sealed class BitWriter(byte[] into, int byteOffset)
    {
        private int _bit = byteOffset * 8;

        public BitWriter Write(ulong value, int count)
        {
            for (var i = 0; i < count; i++, _bit++)
            {
                if (((value >> i) & 1) != 0) into[_bit / 8] |= (byte)(1 << (_bit % 8));
                else into[_bit / 8] &= (byte)~(1 << (_bit % 8));
            }
            return this;
        }
    }

    /// <summary>
    /// A copy of a Vorbis file whose setup header keeps its place and size but holds what <paramref name="write"/>
    /// writes from its first codebook on (the rest of the header is zeros), with the page checksums put right. The
    /// header then claims as many codebooks as <paramref name="books"/> says.
    /// </summary>
    public static byte[] WithCodebooks(byte[] original, int books, Action<BitWriter> write)
    {
        var bytes = (byte[])original.Clone();
        var setup = bytes.AsSpan().IndexOf("\u0005vorbis"u8);
        var first = setup + 8;
        var end = first + bytes.AsSpan(first).IndexOf("OggS"u8); // the setup header is the last packet of its page
        bytes[setup + 7] = (byte)(books - 1);
        bytes.AsSpan(first, end - first).Clear();
        write(new BitWriter(bytes, first));
        FixChecksums(bytes);
        return bytes;
    }
}

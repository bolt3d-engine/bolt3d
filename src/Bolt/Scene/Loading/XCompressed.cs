using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;

namespace Bolt.Scene.Loading;

/// <summary>
/// Unpacks a compressed <c>.x</c> file (<c>tzip</c>, <c>bzip</c>), which DirectX's loader read, into its plain form
/// (<c>txt </c>, <c>bin </c>). After the 16-byte header comes a DWORD with the size of the whole file once unpacked,
/// header included, then blocks until that size is reached: a WORD unpacked size, a WORD packed size counting the
/// two-byte signature, the signature "CK", then raw deflate data (MSZIP). A block may refer back up to 32 KB into the
/// data of the blocks before it, so each block is inflated behind that data, given to the decoder as a stored block
/// whose output is skipped.
/// </summary>
/// <remarks>The output grows as blocks are unpacked, never by the size the file claims, which is checked against the
/// blocks: a damaged or hostile file is refused with an error before it allocates more than its blocks give.</remarks>
internal static class XCompressed
{
    /// <summary>The most a file may unpack to.</summary>
    public const long MaxSize = 256L << 20;

    const int HeaderSize = 16;
    const int Window = 32 * 1024;

    /// <summary>The plain file: the header with <paramref name="plainFormat"/> in place of the compressed one, then the
    /// unpacked data. Throws <see cref="XFormatException"/> naming the block or offset.</summary>
    public static byte[] Unpack(byte[] data, string plainFormat)
    {
        if (data.Length < HeaderSize + 4)
            throw Error("the unpacked size after the header is missing");
        var size = BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan(HeaderSize));
        if (size < HeaderSize || size > MaxSize)
            throw Error($"bad unpacked size {size} in the header");

        var output = new MemoryStream();
        output.Write(data, 0, 8);
        output.Write(Encoding.ASCII.GetBytes(plainFormat));
        output.Write(data, 12, 4);
        var buffer = new byte[ushort.MaxValue];
        var at = HeaderSize + 4;
        for (var block = 1; output.Length < size; block++)
        {
            if (at + 6 > data.Length)
                throw Error($"the data ends at offset {at}, before the unpacked size {size} is reached");
            var unpacked = BinaryPrimitives.ReadUInt16LittleEndian(data.AsSpan(at));
            var packed = BinaryPrimitives.ReadUInt16LittleEndian(data.AsSpan(at + 2));
            if (unpacked == 0)
                throw Error($"block {block} at offset {at} is empty");
            if (output.Length + unpacked > size)
                throw Error($"block {block} at offset {at} goes past the unpacked size {size}");
            if (packed < 2 || data[at + 4] != 'C' || data[at + 5] != 'K')
                throw Error($"block {block} at offset {at} lacks the CK signature");
            if (at + 4 + packed > data.Length)
                throw Error($"block {block} at offset {at} is cut short");

            var length = (int)output.Length;
            var start = Math.Max(HeaderSize, length - Window);
            var history = output.GetBuffer().AsSpan(start, length - start);
            Inflate(history, data.AsSpan(at + 6, packed - 2), buffer.AsSpan(0, unpacked), block, at);
            output.Write(buffer, 0, unpacked);
            at += 4 + packed;
        }
        return output.ToArray();
    }

    /// <summary>Fills <paramref name="into"/> from one block's deflate data, which may refer back into
    /// <paramref name="history"/> (at most 32 KB, so one stored block holds it).</summary>
    static void Inflate(ReadOnlySpan<byte> history, ReadOnlySpan<byte> packed, Span<byte> into, int block, int at)
    {
        var input = new MemoryStream(5 + history.Length + packed.Length);
        if (history.Length > 0)
        {
            Span<byte> stored = [0, 0, 0, 0, 0];    // BFINAL 0, BTYPE 00 (stored), then LEN and its complement
            BinaryPrimitives.WriteUInt16LittleEndian(stored[1..], (ushort)history.Length);
            BinaryPrimitives.WriteUInt16LittleEndian(stored[3..], (ushort)~history.Length);
            input.Write(stored);
            input.Write(history);
        }
        input.Write(packed);
        input.Position = 0;
        try
        {
            using var deflate = new DeflateStream(input, CompressionMode.Decompress);
            if (history.Length > 0)
                deflate.ReadExactly(new byte[history.Length]);
            deflate.ReadExactly(into);
        }
        catch (Exception e) when (e is InvalidDataException or EndOfStreamException)
        {
            throw Error($"block {block} at offset {at} has bad compressed data");
        }
    }

    static XFormatException Error(string message) => new("compressed .x file: " + message);
}

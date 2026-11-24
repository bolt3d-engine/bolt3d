using System.Buffers.Binary;

namespace Bolt.Blitz;

/// <summary>The file SaveBuffer and SaveImage write (bbgraphics.cpp saveCanvas): an uncompressed 24-bit BMP whatever the
/// file's extension. A BITMAPFILEHEADER ('BM', file size, 0, offset 54) and a BITMAPINFOHEADER (40, width, positive
/// height, 1 plane, 24 bits, every other field 0), then the rows bottom row first, each pixel blue, green, red, each row
/// padded with zeros to a multiple of 4 bytes. Byte for byte what Blitz3D 1.98 writes. Pure.</summary>
internal static class BmpWriter
{
    const int HeaderSize = 14 + 40;

    /// <summary>The BMP file of <paramref name="width"/> x <paramref name="height"/> pixels given top row first (alpha
    /// ignored).</summary>
    internal static byte[] Encode(ReadOnlySpan<Color> pixels, int width, int height)
    {
        if (width < 1 || height < 1 || pixels.Length < (long)width * height)
            throw new ArgumentException("The pixels must be width * height, both at least 1.");
        var rowSize = (width * 3 + 3) & ~3;
        var bytes = new byte[checked(HeaderSize + (long)rowSize * height)];
        var span = bytes.AsSpan();
        span[0] = (byte)'B';
        span[1] = (byte)'M';
        BinaryPrimitives.WriteInt32LittleEndian(span[2..], bytes.Length);
        BinaryPrimitives.WriteInt32LittleEndian(span[10..], HeaderSize);
        BinaryPrimitives.WriteInt32LittleEndian(span[14..], 40);
        BinaryPrimitives.WriteInt32LittleEndian(span[18..], width);
        BinaryPrimitives.WriteInt32LittleEndian(span[22..], height);
        BinaryPrimitives.WriteInt16LittleEndian(span[26..], 1);
        BinaryPrimitives.WriteInt16LittleEndian(span[28..], 24);
        var offset = HeaderSize;
        for (var y = height - 1; y >= 0; y--, offset += rowSize)
        {
            var row = pixels.Slice(y * width, width);
            var o = offset;
            foreach (var p in row)
            {
                bytes[o++] = p.B;
                bytes[o++] = p.G;
                bytes[o++] = p.R;
            }
        }
        return bytes;
    }
}

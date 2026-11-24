namespace Bolt.Blitz.Tests.Graphics;

/// <summary>The BMP SaveBuffer and SaveImage write, byte for byte against the file Blitz3D 1.98 wrote for the same pixels
/// (an oracle program wrote a 3x2 image with SaveImage to "t.png" and printed every byte with ReadByte).</summary>
public class BmpWriterTests
{
    static Color C(int rgb) => new((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb, 0x5A);   // alpha must not matter

    [Fact]
    public void A_3x2_image_is_the_bytes_Blitz3D_writes()
    {
        Color[] pixels = [C(0x112233), C(0x445566), C(0x778899), C(0xAABBCC), C(0xDDEEFF), C(0x010203)];
        const string blitz = "42 4D 4E 00 00 00 00 00 00 00 36 00 00 00 28 00 00 00 03 00 00 00 02 00 00 00 01 00 18 00 " +
            "00 00 00 00 00 00 00 00 00 00 00 00 00 00 00 00 00 00 00 00 00 00 00 00 " +
            "CC BB AA FF EE DD 03 02 01 00 00 00 33 22 11 66 55 44 99 88 77 00 00 00";
        var bytes = BmpWriter.Encode(pixels, 3, 2);
        Assert.Equal(78, bytes.Length);
        Assert.Equal(blitz, string.Join(" ", bytes.Select(b => b.ToString("X2"))));
    }

    [Theory]
    [InlineData(1, 1, 4)]
    [InlineData(4, 1, 12)]
    [InlineData(5, 3, 16)]
    public void Rows_are_padded_to_four_bytes_with_zeros(int width, int height, int rowSize)
    {
        var pixels = Enumerable.Repeat(C(0xFFFFFF), width * height).ToArray();
        var bytes = BmpWriter.Encode(pixels, width, height);
        Assert.Equal(54 + rowSize * height, bytes.Length);
        Assert.Equal(bytes.Length, BitConverter.ToInt32(bytes, 2));
        for (var y = 0; y < height; y++)
            for (var k = width * 3; k < rowSize; k++)
                Assert.Equal(0, bytes[54 + y * rowSize + k]);
    }

    [Fact]
    public void The_file_reads_back_through_the_engine_decoder()
    {
        Color[] pixels = [C(0xFF0000), C(0x00FF00), C(0x0000FF), C(0x804020)];
        var path = Path.Combine(Path.GetTempPath(), $"bolt-bmp-{Guid.NewGuid():N}.png");   // a BMP whatever the extension
        try
        {
            File.WriteAllBytes(path, BmpWriter.Encode(pixels, 2, 2));
            var back = Texture.LoadPixels(path, out var w, out var h);
            Assert.Equal((2, 2), (w, h));
            Assert.Equal(pixels.Select(p => p with { A = 255 }), back);
        }
        finally
        {
            File.Delete(path);
        }
    }
}

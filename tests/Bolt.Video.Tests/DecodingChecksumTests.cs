using System.Security.Cryptography;
using Xunit.Abstractions;

namespace Bolt.Video.Tests;

/// <summary>
/// Bolt's decoding is the same on every system, bit for bit (integer arithmetic throughout): for each clip, a SHA-256
/// over every frame's picture planes (the display area of Y, then Cb, then Cr, rows without padding) in display order,
/// and one over the RGBA of all frames. The expected values were computed on Windows x64; every system must reproduce
/// them.
/// </summary>
public class DecodingChecksumTests(ITestOutputHelper output)
{
    [Theory]
    [InlineData("ipb25.mpg",
        "a7d487557f899a03fbd1d3dbc70ad3c1f6e6c3a68d3ae9b51182151e2baee4d7",
        "e1e6a83dee788a4bce4521361960c6a868da5647da8435b0f5ea3b81eaecb9ce")]
    [InlineData("ionly.mpg",
        "c93c476b47074bd3cec77f42fb57fb60e680c50eebdfabbdf8ebe162c3623544",
        "9559dc4696fb0108998fe989af9ed9abbf52032683debc71cfccf8062fa4a7a9")]
    [InlineData("odd.mpg",
        "6d01628133a08a53b3eac72f83041a3f9202259f90f6fc9dd85bc0c17d0a38df",
        "ffaa270d7e72d4606310601ee898322fafc352ce4d425a27cf1def6f79130b4b")]
    [InlineData("sound30.mpg",
        "20de3ca4a5eb776e3ad018e5e1648ffc0a0fa4f9ed1288662317efad2f6e9330",
        "922815988c97fad77ed0bf212dabb12a8c2591b29f393701b65e48d3259aec12")]
    [InlineData("bare.m1v",
        "d3e81f09207c8d14c6ab274e51f5f4d1ec2e466c6c92830a95e723dc09b400dc",
        "f8a040e3621460d9b0e087fb2aab97804f62c9a795035981245dae83f4589128")]
    [InlineData("long.mpg",
        "5260770b0de6e5b00ead10a0fac60ee74b53da5cd96467d000c12cfc69234567",
        "5d2651d53fceeffbd95ea6e3652b01e77fe71403d818e9836862046af33dc06b")]
    public void Every_frame_decodes_to_the_same_bytes_on_every_system(string clip, string planes, string rgba)
    {
        using var planeHash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        using var rgbaHash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        foreach (var frame in ClipDecoding.Frames(clip))
        {
            int chromaWidth = (frame.Width + 1) / 2, chromaHeight = (frame.Height + 1) / 2;
            AppendRows(planeHash, frame.Y, frame.CodedWidth, frame.Width, frame.Height);
            AppendRows(planeHash, frame.Cb, frame.CodedWidth / 2, chromaWidth, chromaHeight);
            AppendRows(planeHash, frame.Cr, frame.CodedWidth / 2, chromaWidth, chromaHeight);
            var pixels = new byte[frame.Width * frame.Height * 4];
            FrameConverter.ToRgba(frame, pixels);
            rgbaHash.AppendData(pixels);
        }
        var actualPlanes = Convert.ToHexStringLower(planeHash.GetHashAndReset());
        var actualRgba = Convert.ToHexStringLower(rgbaHash.GetHashAndReset());
        output.WriteLine($"[InlineData(\"{clip}\", \"{actualPlanes}\", \"{actualRgba}\")]");
        Assert.Equal(planes, actualPlanes);
        Assert.Equal(rgba, actualRgba);
    }

    private static void AppendRows(IncrementalHash hash, byte[] plane, int stride, int width, int height)
    {
        for (var y = 0; y < height; y++) hash.AppendData(plane, y * stride, width);
    }
}

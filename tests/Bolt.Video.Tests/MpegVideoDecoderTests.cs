using Xunit.Abstractions;

namespace Bolt.Video.Tests;

public class MpegVideoDecoderTests(ITestOutputHelper output)
{
    [Theory]
    [InlineData("ipb25.mpg", 64, 48, 25.0, 25)]
    [InlineData("ionly.mpg", 64, 48, 25.0, 10)]
    [InlineData("odd.mpg", 50, 38, 25.0, 10)]
    [InlineData("sound30.mpg", 64, 48, 30.0, 30)]
    [InlineData("bare.m1v", 64, 48, 25.0, 10)]
    [InlineData("long.mpg", 64, 48, 25.0, 100)]
    public void Header_and_frame_count(string clip, int width, int height, double rate, int frames)
    {
        using (var decoding = new ClipDecoding(clip))
        {
            var decoder = decoding.Decoder;
            Assert.True(decoder.ReadHeader());
            Assert.Equal(width, decoder.Width);
            Assert.Equal(height, decoder.Height);
            Assert.Equal(rate, decoder.FrameRate);
        }
        var all = ClipDecoding.Frames(clip);
        Assert.Equal(frames, all.Count);
        foreach (var frame in all)
        {
            Assert.Equal(width, frame.Width);
            Assert.Equal(height, frame.Height);
            Assert.Equal((width + 15) & ~15, frame.CodedWidth);
            Assert.Equal((height + 15) & ~15, frame.CodedHeight);
            Assert.Equal(frame.CodedWidth * frame.CodedHeight, frame.Y.Length);
            Assert.Equal(frame.CodedWidth * frame.CodedHeight / 4, frame.Cb.Length);
            Assert.Equal(frame.CodedWidth * frame.CodedHeight / 4, frame.Cr.Length);
        }
    }

    [Theory]
    [InlineData("ipb25")]
    [InlineData("ionly")]
    [InlineData("odd")]
    [InlineData("sound30")]
    [InlineData("bare")]
    public void Frames_match_the_reference_decoding(string name)
    {
        var frames = ClipDecoding.Frames(name == "bare" ? "bare.m1v" : name + ".mpg");
        var reference = Clips.Bytes(name + ".yuv");
        var width = frames[0].Width;
        var height = frames[0].Height;
        int chromaWidth = (width + 1) / 2, chromaHeight = (height + 1) / 2;
        var frameBytes = width * height + 2 * chromaWidth * chromaHeight;
        Assert.Equal(reference.Length / frameBytes, frames.Count);

        double worstMean = 0;
        var worstMax = 0;
        long totalSum = 0, totalSamples = 0;
        for (var i = 0; i < frames.Count; i++)
        {
            var frame = frames[i];
            var at = i * frameBytes;
            var planes = new (string Name, byte[] Plane, int Stride, int Width, int Height)[]
            {
                ("Y", frame.Y, frame.CodedWidth, width, height),
                ("Cb", frame.Cb, frame.CodedWidth / 2, chromaWidth, chromaHeight),
                ("Cr", frame.Cr, frame.CodedWidth / 2, chromaWidth, chromaHeight),
            };
            foreach (var (plane, data, stride, w, h) in planes)
            {
                long sum = 0;
                var max = 0;
                for (var y = 0; y < h; y++)
                for (var x = 0; x < w; x++)
                {
                    var difference = Math.Abs(data[y * stride + x] - reference[at + y * w + x]);
                    sum += difference;
                    max = Math.Max(max, difference);
                }
                at += w * h;
                totalSum += sum;
                totalSamples += w * h;
                var mean = (double)sum / (w * h);
                worstMean = Math.Max(worstMean, mean);
                worstMax = Math.Max(worstMax, max);
                Assert.True(mean <= 1.0, $"frame {i} {plane}: mean difference {mean:F3}");
                Assert.True(max <= 16, $"frame {i} {plane}: largest difference {max}");
            }
        }
        output.WriteLine($"{name}: {frames.Count} frames, mean difference {(double)totalSum / totalSamples:F3}, " +
                         $"worst plane mean {worstMean:F3}, largest difference {worstMax}");
    }

    [Fact]
    public void Skip_then_Decode_gives_the_same_frame_as_decoding_everything()
    {
        var all = ClipDecoding.Frames("long.mpg");
        foreach (var n in new[] { 1, 2, 3, 11, 12, 13, 37, 99 })
        {
            using var decoding = new ClipDecoding("long.mpg");
            var decoder = decoding.Decoder;
            Assert.True(decoder.ReadHeader());
            for (var i = 0; i < n; i++) Assert.True(decoder.Skip(), $"skip {i} of {n}");
            Assert.Equal(n, decoder.NextFrame);
            var frame = decoder.Decode();
            Assert.NotNull(frame);
            ClipDecoding.AssertSame(all[n], frame, $"frame {n}");
        }
    }

    [Fact]
    public void JumpToIntra_resumes_on_an_intra_picture_with_the_right_index()
    {
        var all = ClipDecoding.Frames("long.mpg");
        foreach (var target in new[] { 1, 12, 13, 40, 95 })
        {
            using var decoding = new ClipDecoding("long.mpg");
            var decoder = decoding.Decoder;
            Assert.True(decoder.ReadHeader());
            Assert.True(decoder.JumpToIntra(target));
            Assert.InRange(decoder.NextFrame, target, target + 14);
            output.WriteLine($"JumpToIntra({target}): next frame {decoder.NextFrame}");
            while (true)
            {
                var index = decoder.NextFrame;
                var frame = decoder.Decode();
                if (frame is null) break;
                ClipDecoding.AssertSame(all[(int)index], frame, $"target {target}, frame {index}");
            }
            Assert.Equal(all.Count, decoder.NextFrame);
        }

        using var beyond = new ClipDecoding("long.mpg");
        Assert.True(beyond.Decoder.ReadHeader());
        Assert.False(beyond.Decoder.JumpToIntra(1000));
    }

    [Fact]
    public void Mpeg2_video_is_refused()
    {
        using var decoding = new ClipDecoding("mpeg2.mpg");
        try
        {
            Assert.False(decoding.Decoder.ReadHeader());
        }
        catch (InvalidDataException)
        {
            // Refused as it should be.
        }
    }

    [Fact]
    public void A_size_above_the_limit_is_refused_before_allocating()
    {
        using var decoding = new ClipDecoding("ipb25.mpg", maxSide: 32);
        Assert.Throws<InvalidDataException>(() => decoding.Decoder.ReadHeader());
        Assert.Equal(0, decoding.Decoder.Width);
    }

    [Fact]
    public void A_header_claiming_4095x4095_is_refused()
    {
        var data = Clips.Bytes("bare.m1v");
        data[4] = data[5] = data[6] = 0xFF;
        using var decoding = new ClipDecoding(data, maxSide: 2048);
        Assert.Throws<InvalidDataException>(() => decoding.Decoder.ReadHeader());
    }

    [Theory]
    [InlineData(0)]
    [InlineData(9)]
    public void An_illegal_frame_rate_code_is_refused(int code)
    {
        var data = Clips.Bytes("bare.m1v");
        data[7] = (byte)((data[7] & 0xF0) | code);
        using var decoding = new ClipDecoding(data);
        Assert.Throws<InvalidDataException>(() => decoding.Decoder.ReadHeader());
    }

    [Fact]
    public void Decoding_ends_with_null_and_stays_ended()
    {
        using var decoding = new ClipDecoding("ipb25.mpg");
        var decoder = decoding.Decoder;
        var count = 0;
        while (decoder.Decode() is not null) count++;
        Assert.Equal(25, count);
        Assert.Equal(25, decoder.NextFrame);
        Assert.Null(decoder.Decode());
        Assert.False(decoder.Skip());
    }

    [Fact]
    public void Every_truncation_of_ipb25_ends_or_throws_an_allowed_exception()
    {
        var data = Clips.Bytes("ipb25.m1v");
        for (var length = 0; length <= data.Length; length += 7)
        {
            using var decoding = new ClipDecoding(data[..length]);
            try
            {
                var frames = 0;
                while (decoding.Decoder.Decode() is not null) Assert.True(++frames <= 25, $"length {length}");
            }
            catch (Exception e) when (e is InvalidDataException or EndOfStreamException)
            {
                // Damaged data may show as these.
            }
        }
    }

    [Fact]
    public void Random_damage_never_hangs_or_escapes_the_allowed_exceptions()
    {
        var clean = Clips.Bytes("ipb25.m1v");
        var random = new Random(7);
        for (var round = 0; round < 200; round++)
        {
            var data = (byte[])clean.Clone();
            for (var hits = 0; hits < 8; hits++) data[random.Next(20, data.Length)] = (byte)random.Next(256);
            using var decoding = new ClipDecoding(data);
            try
            {
                var frames = 0;
                while (decoding.Decoder.Decode() is not null) Assert.True(++frames <= 1000, $"round {round}");
            }
            catch (Exception e) when (e is InvalidDataException or EndOfStreamException or IndexOutOfRangeException
                                          or ArgumentException)
            {
                // Damaged data may show as these.
            }
        }
    }
}

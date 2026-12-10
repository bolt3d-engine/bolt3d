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

    [Theory]
    [InlineData("ipb25.mpg", 12)]
    [InlineData("ionly.mpg", 1)]
    [InlineData("long.mpg", 12)]
    [InlineData("longgroup.mpg", 0)] // a single I picture
    public void LargestIntraDistance_after_decoding_everything(string clip, long expected)
    {
        using var decoding = new ClipDecoding(clip);
        var decoder = decoding.Decoder;
        Assert.Equal(0, decoder.LargestIntraDistance);
        while (decoder.Decode() is not null) { }
        Assert.Equal(expected, decoder.LargestIntraDistance);
    }

    [Fact]
    public void LargestIntraDistance_counts_pictures_passed_by_Skip_and_JumpToIntra()
    {
        using (var skipping = new ClipDecoding("long.mpg"))
        {
            var decoder = skipping.Decoder;
            Assert.True(decoder.Decode() is not null);
            Assert.Equal(0, decoder.LargestIntraDistance); // frame 0: one I picture seen
            while (decoder.NextFrame < 24) Assert.True(decoder.Skip());
            Assert.True(decoder.Decode() is not null);      // frame 24: I pictures 0, 12 and 24 were passed
            Assert.Equal(12, decoder.LargestIntraDistance);
        }
        using var jumping = new ClipDecoding("long.mpg");
        Assert.True(jumping.Decoder.ReadHeader());
        Assert.True(jumping.Decoder.JumpToIntra(40));
        Assert.Equal(48, jumping.Decoder.NextFrame);
        Assert.Equal(12, jumping.Decoder.LargestIntraDistance);
    }

    /// <summary>The edge path of motion prediction, called directly: a source block moved off each edge of the plane
    /// (and far beyond it) takes the nearest sample inside for every sample outside, and never reads outside.</summary>
    [Theory]
    [InlineData(-5, 8)]     // off the left edge
    [InlineData(21, 8)]     // off the right edge (32 - 16 + 5)
    [InlineData(8, -5)]     // off the top edge
    [InlineData(8, 21)]     // off the bottom edge
    [InlineData(-1000, 1000)]
    [InlineData(1000, -1000)]
    public void Prediction_off_an_edge_reads_clamped_samples(int sx, int sy)
    {
        const int stride = 32, height = 32, size = 16;
        var source = new byte[stride * height];
        for (var y = 0; y < height; y++)
        for (var x = 0; x < stride; x++)
            source[y * stride + x] = (byte)(x * 7 + y * 3);
        byte Clamped(int x, int y) => source[Math.Clamp(y, 0, height - 1) * stride + Math.Clamp(x, 0, stride - 1)];

        // Whole samples: a plain copy of the clamped block, here into the bottom right macroblock.
        var dest = new byte[stride * height];
        var di = 16 * stride + 16;
        MpegVideoDecoder.PredictPlaneAtEdge(source, dest, stride, height, sx, sy, di, size, 0, 0, average: false);
        for (var row = 0; row < size; row++)
        for (var x = 0; x < size; x++)
            Assert.Equal(Clamped(sx + x, sy + row), dest[di + row * stride + x]);

        // Half samples both ways, averaged with what the block holds.
        var before = (byte[])dest.Clone();
        MpegVideoDecoder.PredictPlaneAtEdge(source, dest, stride, height, sx, sy, di, size, 1, 1, average: true);
        for (var row = 0; row < size; row++)
        for (var x = 0; x < size; x++)
        {
            var value = (Clamped(sx + x, sy + row) + Clamped(sx + x + 1, sy + row) + Clamped(sx + x, sy + row + 1) +
                         Clamped(sx + x + 1, sy + row + 1) + 2) >> 2;
            var at = di + row * stride + x;
            Assert.Equal((before[at] + value + 1) >> 1, dest[at]);
        }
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

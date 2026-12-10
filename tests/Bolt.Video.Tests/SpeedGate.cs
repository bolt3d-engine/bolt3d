using System.Diagnostics;
using Xunit.Abstractions;

namespace Bolt.Video.Tests;

/// <summary>A fact that runs only when the named environment variable is set (xUnit 2 has no Assert.Skip).</summary>
internal sealed class GateFactAttribute : FactAttribute
{
    public const string Variable = "BOLT_MOVIE_GATE";

    public GateFactAttribute()
    {
        if (string.IsNullOrEmpty(Environment.GetEnvironmentVariable(Variable)))
            Skip = $"speed gate: set {Variable} to the path of the gate clip and run in Release";
    }
}

public class SpeedGate(ITestOutputHelper output)
{
    private static double Milliseconds(long ticks) => ticks * 1000.0 / Stopwatch.Frequency;

    private static double Median(Func<double> run)
    {
        var times = Enumerable.Range(0, 5).Select(_ => run()).Order().ToArray();
        return times[2];
    }

    private static double TimeOne(string path, double seconds)
    {
        using var player = MoviePlayer.Open(path)!;
        var start = Stopwatch.GetTimestamp();
        player.Advance(seconds);
        _ = player.Pixels.Length;
        return Milliseconds(Stopwatch.GetTimestamp() - start);
    }

    [GateFact]
    public void Playing_every_frame_and_jumping_are_fast_enough()
    {
        var path = Environment.GetEnvironmentVariable(GateFactAttribute.Variable)!;

        double PlayAll(out long frames)
        {
            using var player = MoviePlayer.Open(path)!;
            frames = 1;
            var start = Stopwatch.GetTimestamp();
            _ = player.Pixels.Length;
            while (player.Advance(frames / player.FrameRate))
            {
                _ = player.Pixels.Length;
                frames++;
            }
            return Milliseconds(Stopwatch.GetTimestamp() - start);
        }

        PlayAll(out _); // warm-up
        var total = PlayAll(out var count);
        var perFrame = total / count;

        // The warm-up above also covers the jump paths; the fresh opens below are what is measured.
        var advance099 = Median(() => TimeOne(path, 0.99));
        var advance5 = Median(() =>
        {
            using var player = MoviePlayer.Open(path)!;
            player.Advance(0.99);
            var start = Stopwatch.GetTimestamp();
            player.Advance(5.0);
            _ = player.Pixels.Length;
            return Milliseconds(Stopwatch.GetTimestamp() - start);
        });

        // Every frame of the clip must have been shown: the same count as a plain sequential decode.
        using (var plain = new ClipDecoding(File.ReadAllBytes(path)))
        {
            Assert.True(plain.Decoder.ReadHeader());
            long expected = 0;
            while (plain.Decoder.Decode() is not null) expected++;
            Assert.Equal(expected, count);
            output.WriteLine($"sequential decode gives {expected} frames");
        }

        output.WriteLine($"frames={count} perFrame={perFrame:F3} ms; Advance(0.99)={advance099:F3} ms; Advance(5.0) after it={advance5:F3} ms");
        Assert.True(perFrame < 4.0, $"{perFrame:F3} ms per frame");
        Assert.True(advance099 < 20.0, $"Advance(0.99) took {advance099:F3} ms");
        Assert.True(advance5 < 20.0, $"Advance(5.0) took {advance5:F3} ms");
    }
}

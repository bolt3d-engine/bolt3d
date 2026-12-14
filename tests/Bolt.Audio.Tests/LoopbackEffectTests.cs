namespace Bolt.Audio.Tests;

/// <summary>What OpenAL Soft really does with filters and reverb, rendered into memory through its loopback device
/// (ALC_SOFT_loopback): no sound card and no sound.</summary>
public sealed class LoopbackEffectTests : IDisposable
{
    private const int Rate = 44100;
    private readonly OpenAlBackend _backend = OpenAlBackend.TryOpenLoopback(Rate)
        ?? throw new InvalidOperationException("OpenAL Soft's loopback device did not open");

    public void Dispose() => _backend.Dispose();

    /// <summary>Starts a tone on a new source (or the one given).</summary>
    private int Play(double hertz, double seconds, int? on = null)
    {
        var source = on ?? _backend.CreateSource();
        var buffer = _backend.CreateBuffer(TestAudio.Tone(seconds, hertz, peak: 0.2, Rate));
        _backend.Start(source, buffer, new ChannelStart(false, Rate, 1, 0));
        return source;
    }

    /// <summary>Renders the next stretch and gives the loudness (RMS) of its left side.</summary>
    private double Render(double seconds)
    {
        var frames = (int)(seconds * Rate);
        var stereo = new short[frames * 2];
        _backend.Render(stereo);
        double sum = 0;
        for (var i = 0; i < frames; i++) sum += (double)stereo[2 * i] * stereo[2 * i];
        return Math.Sqrt(sum / frames);
    }

    private double Level(double hertz, float lowPass, float highPass)
    {
        var source = Play(hertz, 1);
        _backend.SetEffects(source, lowPass, highPass, 1);
        Render(0.2);
        var level = Render(0.3);
        _backend.Stop(source);
        Render(0.2);
        return level;
    }

    private static double Decibels(double level, double reference) => 20 * Math.Log10(Math.Max(level, 0.5) / reference);

    [Fact]
    public void The_backend_has_effects() => Assert.True(_backend.HasEffects);

    [Fact]
    public void Low_pass_turns_down_the_high_tones_and_leaves_the_low()
    {
        Assert.True(Decibels(Level(3000, 1, 0), Level(3000, 0, 0)) < -20);
        Assert.True(Decibels(Level(150, 1, 0), Level(150, 0, 0)) > -1);
    }

    [Fact]
    public void Half_a_low_pass_is_between_none_and_full()
    {
        var none = Level(3000, 0, 0);
        var half = Level(3000, 0.5f, 0);
        Assert.True(half < none * 0.6 && half > Level(3000, 1, 0) * 2, $"{none} {half}");
    }

    [Fact]
    public void High_pass_turns_down_the_low_tones_and_leaves_the_high()
    {
        Assert.True(Decibels(Level(60, 0, 1), Level(60, 0, 0)) < -20);
        Assert.True(Decibels(Level(4000, 0, 1), Level(4000, 0, 0)) > -1);
    }

    [Fact]
    public void Both_filters_leave_the_middle_more_than_the_ends()
    {
        var low = Decibels(Level(60, 1, 1), Level(60, 0, 0));
        var middle = Decibels(Level(1000, 1, 1), Level(1000, 0, 0));
        var high = Decibels(Level(8000, 1, 1), Level(8000, 0, 0));
        Assert.True(middle > low + 6 && middle > high + 6, $"{low} {middle} {high}");
    }

    /// <summary>How loud it still is a while after a short tone has ended.</summary>
    private double Tail(float send)
    {
        var source = Play(800, 0.2);
        _backend.SetEffects(source, 0, 0, send);
        Render(0.4);
        var level = Render(0.3);
        _backend.Stop(source);
        return level;
    }

    [Fact]
    public void The_world_reverb_leaves_a_tail_only_on_what_is_sent_to_it()
    {
        Assert.True(Tail(1) < 2);
        _backend.SetReverb("cave", 1);
        var full = Tail(1);
        Assert.True(full > 50, $"{full}");
        Render(4); // let the cave die away
        Assert.True(Tail(0) < full / 20);
        Render(4);
        var half = Tail(0.3f);
        Assert.True(half > 2 && half < full * 0.6, $"{half} of {full}");
    }

    [Fact]
    public void The_reverb_mix_and_turning_it_off()
    {
        _backend.SetReverb("cave", 0);
        Assert.True(Tail(1) < 2);
        _backend.SetReverb("cave", 1);
        Render(4);
        _backend.SetReverb("", 1);
        Assert.True(Tail(1) < 2);
    }

    [Fact]
    public void A_source_that_already_played_gets_a_reverb_made_later()
    {
        var source = Play(800, 0.05);
        Render(0.2);
        _backend.SetReverb("cave", 1);
        Play(800, 0.2, source);
        Render(0.4);
        Assert.True(Render(0.3) > 50);
    }

    [Fact]
    public void A_reused_source_is_clean()
    {
        var clean = Level(3000, 0, 0);
        _backend.SetReverb("cave", 0.5f);
        var source = Play(3000, 1);
        _backend.SetEffects(source, 1, 1, 0);
        Render(0.2);
        _backend.Stop(source);
        _backend.SetReverb("", 0);
        Play(3000, 1, source);
        Render(0.2);
        Assert.InRange(Render(0.3), clean * 0.9, clean * 1.1);
    }

    [Fact]
    public void Every_preset_is_taken()
    {
        foreach (var name in ReverbNames.All)
        {
            _backend.SetReverb(name, 1);
            Assert.Equal(Silk.NET.OpenAL.AudioError.NoError, _backend.TakeError());
        }
    }
}

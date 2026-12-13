namespace Bolt.Audio.Tests;

/// <summary>Filters and the world reverb as the device hands them to the backend.</summary>
public class EffectTests
{
    [Fact]
    public void A_new_channel_is_unfiltered_with_full_reverb()
    {
        var backend = TestAudio.UseNull();
        using var sound = TestAudio.Sound(1);
        var channel = sound.Play();

        Assert.Equal((0f, 0f, 1f), (channel.LowPass, channel.HighPass, channel.ReverbSend));
        var source = backend.GetSource(channel.Source);
        Assert.Equal((0f, 0f, 1f), (source.LowPass, source.HighPass, source.Reverb));
    }

    [Fact]
    public void Filters_and_reverb_send_reach_the_source()
    {
        var backend = TestAudio.UseNull();
        using var sound = TestAudio.Sound(1);
        var channel = sound.Play();

        channel.LowPass = 0.9f;
        channel.HighPass = 0.25f;
        channel.ReverbSend = 0.5f;

        var source = backend.GetSource(channel.Source);
        Assert.Equal((0.9f, 0.25f, 0.5f), (source.LowPass, source.HighPass, source.Reverb));
    }

    [Theory]
    [InlineData(-1f, 0f)]
    [InlineData(2f, 1f)]
    [InlineData(float.NaN, 0f)]
    public void Amounts_are_clamped(float given, float kept)
    {
        TestAudio.UseNull();
        using var sound = TestAudio.Sound(1);
        sound.ReverbSend = given;
        var channel = sound.Play();
        Assert.Equal(kept, sound.ReverbSend);
        channel.LowPass = given;
        channel.HighPass = given;
        channel.ReverbSend = given;
        Assert.Equal((kept, kept, kept), (channel.LowPass, channel.HighPass, channel.ReverbSend));
    }

    [Fact]
    public void A_sound_reverb_send_is_what_later_channels_start_with()
    {
        var backend = TestAudio.UseNull();
        using var sound = TestAudio.Sound(1);
        var earlier = sound.Play();
        sound.ReverbSend = 0;
        var later = sound.Play();

        Assert.Equal(1f, backend.GetSource(earlier.Source).Reverb);
        Assert.Equal(0f, later.ReverbSend);
        Assert.Equal(0f, backend.GetSource(later.Source).Reverb);
    }

    [Fact]
    public void A_reused_source_starts_unfiltered()
    {
        var backend = TestAudio.UseNull(maxSources: 1);
        using var sound = TestAudio.Sound(1);
        var first = sound.Play();
        first.LowPass = 1;
        first.HighPass = 1;
        first.ReverbSend = 0;
        first.Stop();
        var second = sound.Play();

        var source = backend.GetSource(second.Source);
        Assert.Equal((0f, 0f, 1f), (source.LowPass, source.HighPass, source.Reverb));
    }

    [Fact]
    public void Effects_on_a_finished_channel_do_nothing()
    {
        TestAudio.UseNull();
        using var sound = TestAudio.Sound(1);
        var channel = sound.Play();
        channel.Stop();
        channel.LowPass = 1;
        channel.ReverbSend = 0;
        Assert.Equal((0f, 1f), (channel.LowPass, channel.ReverbSend));
    }

    [Fact]
    public void The_world_reverb_reaches_the_backend()
    {
        var backend = TestAudio.UseNull();
        AudioDevice.Default.SetReverb("underwater", 2);
        Assert.Equal(("underwater", 1f), (backend.ReverbPreset, backend.ReverbMix));
        AudioDevice.Default.SetReverb("", 1);
        Assert.Equal("", backend.ReverbPreset);
        Assert.True(AudioDevice.Default.HasEffects);
    }

    [Theory]
    [InlineData("underwater", "underwater")]
    [InlineData("  Under Water ", "underwater")]
    [InlineData("CAVE", "cave")]
    [InlineData("hall", "concerthall")]
    [InlineData("corridor", "stonecorridor")]
    [InlineData("Stone Room", "stoneroom")]
    [InlineData("", "")]
    [InlineData("off", "")]
    [InlineData("swimming pool", null)]
    public void Reverb_names_are_read_in_any_case(string name, string? canonical) =>
        Assert.Equal(canonical, ReverbNames.Canonical(name));

    [Fact]
    public void There_are_the_26_standard_presets() => Assert.Equal(26, ReverbNames.All.Count);
}

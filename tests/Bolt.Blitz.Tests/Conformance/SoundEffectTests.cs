using System.Text;
using Bolt.Audio;

namespace Bolt.Blitz.Tests.Conformance;

/// <summary>Bolt's own sound effect commands (muffling and the world reverb), on the null audio backend. What they make
/// OpenAL do is measured in Bolt.Audio.Tests (LoopbackEffectTests).</summary>
[Collection(BlitzProgramsCollection.Name)]
public sealed class SoundEffectTests : IDisposable
{
    readonly string dir = Path.Combine(Path.GetTempPath(), "bolt-effects-" + Guid.NewGuid().ToString("N"));
    readonly NullAudioBackend backend;

    /// <summary>What the backend had been told at each Delay of the program: the first source's effects and the reverb.
    /// (At the end of a run everything is stopped and reset.)</summary>
    readonly List<(float Low, float High, float Send, string Preset, float Mix)> seen = new();

    public SoundEffectTests()
    {
        Directory.CreateDirectory(dir);
        AudioDevice.UseBackend(() => new NullAudioBackend(manualClock: true), streamThread: false);
        backend = (NullAudioBackend)AudioDevice.Default.Backend;
        File.WriteAllBytes(Tone, Wav(1));
    }

    public void Dispose()
    {
        AudioDevice.UseNullBackend();
        try { Directory.Delete(dir, true); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    string Tone => Path.Combine(dir, "tone.wav");

    static byte[] Wav(double seconds)
    {
        var data = new byte[(int)(seconds * 22050) * 2];
        using var m = new MemoryStream();
        using var w = new BinaryWriter(m);
        w.Write(Encoding.ASCII.GetBytes("RIFF")); w.Write(36 + data.Length); w.Write(Encoding.ASCII.GetBytes("WAVEfmt "));
        w.Write(16); w.Write((short)1); w.Write((short)1); w.Write(22050); w.Write(44100);
        w.Write((short)2); w.Write((short)16);
        w.Write(Encoding.ASCII.GetBytes("data")); w.Write(data.Length); w.Write(data);
        w.Flush();
        return m.ToArray();
    }

    TestHost Run(string source, bool debug = true, bool mute = false)
    {
        var host = new TestHost();
        host.Delayed += ms =>
        {
            var s = backend.SourcesCreated > 0 ? backend.GetSource(0) : null;
            seen.Add((s?.LowPass ?? 0, s?.HighPass ?? 0, s?.Reverb ?? 0, backend.ReverbPreset, backend.ReverbMix));
            backend.Advance(ms / 1000.0);
            AudioDevice.Default.PumpStreams();
        };
        BlitzProgram.LoadFromText("m.bb", source, new BlitzRunOptions { Host = host, Debug = debug, Mute = mute }).Run();
        return host;
    }

    [Fact]
    public void Filters_and_reverb_send_go_to_the_channel()
    {
        Run($"""
            s=LoadSound("{Tone}")
            c=PlaySound(s)
            Delay 10
            ChannelLowPass c,0.9
            ChannelHighPass c,0.25
            ChannelReverb c,0.5
            Delay 10
            ChannelLowPass c,7
            ChannelHighPass c,-1
            Delay 10
            """);
        Assert.Equal((0f, 0f, 1f), (seen[0].Low, seen[0].High, seen[0].Send));
        Assert.Equal((0.9f, 0.25f, 0.5f), (seen[1].Low, seen[1].High, seen[1].Send));
        Assert.Equal((1f, 0f, 0.5f), (seen[2].Low, seen[2].High, seen[2].Send));
    }

    [Fact]
    public void Music_takes_the_filters_too_and_starts_over_without_them()
    {
        Run($"""
            c=PlayMusic("{Tone}")
            ChannelLowPass c,1
            Delay 10
            PlayMusic("{Tone}")
            Delay 10
            """);
        Assert.Equal(1f, seen[0].Low);
        Assert.Equal(0f, seen[1].Low);
    }

    [Fact]
    public void SoundReverb_is_what_later_channels_start_with()
    {
        Run($"""
            s=LoadSound("{Tone}")
            SoundReverb s,0
            PlaySound(s)
            Delay 10
            SoundReverb 0,1
            """);
        Assert.Equal(0f, seen[0].Send);
    }

    [Fact]
    public void WorldReverb_sets_the_preset_and_mix_and_the_end_of_the_run_turns_it_off()
    {
        Run("""
            WorldReverb "UnderWater"
            Delay 10
            WorldReverb "hall",0.25
            Delay 10
            WorldReverb ""
            Delay 10
            WorldReverb "cave"
            Delay 10
            """);
        Assert.Equal(("underwater", 1f), (seen[0].Preset, seen[0].Mix));
        Assert.Equal(("concerthall", 0.25f), (seen[1].Preset, seen[1].Mix));
        Assert.Equal("", seen[2].Preset);
        Assert.Equal("cave", seen[3].Preset);
        Assert.Equal("", backend.ReverbPreset);
    }

    [Fact]
    public void An_unknown_reverb_name_stops_the_program_with_the_names()
    {
        var error = Assert.Throws<BlitzRuntimeException>(() => Run("WorldReverb \"bathtub\""));
        Assert.Contains("WorldReverb: there is no reverb \"bathtub\"", error.Message);
        Assert.Contains("underwater", error.Message);
    }

    [Fact]
    public void Channel_zero_and_finished_channels_are_ignored_and_other_numbers_are_an_error()
    {
        Run($"""
            ChannelLowPass 0,1
            ChannelHighPass 0,1
            ChannelReverb 0,0
            s=LoadSound("{Tone}")
            c=PlaySound(s)
            StopChannel c
            ChannelLowPass c,1
            """);
        var error = Assert.Throws<BlitzRuntimeException>(() => Run($"""
            s=LoadSound("{Tone}")
            ChannelLowPass s,1
            """));
        Assert.EndsWith("Channel does not exist", error.Message);
    }

    [Fact]
    public void A_sound_system_without_effects_warns_once_in_debug_mode()
    {
        backend.HasEffects = false;
        const string source = "WorldReverb \"cave\" : WorldReverb \"cave\",0.5 : ChannelLowPass 0,1";
        Assert.Single(Run(source).DebugLines, l => l.Contains("sound effects"));
        Assert.DoesNotContain(Run(source, debug: false).DebugLines, l => l.Contains("sound effects"));
        Assert.DoesNotContain(Run(source, mute: true).DebugLines, l => l.Contains("sound effects"));
    }
}

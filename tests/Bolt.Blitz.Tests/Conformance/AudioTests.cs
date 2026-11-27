using System.Text;
using Bolt.Audio;
using Bolt.Blitz.Oracle;

namespace Bolt.Blitz.Tests.Conformance;

/// <summary>The sound commands of bbaudio.cpp (no window needed), on <c>Bolt.Audio</c>'s null backend with a manual clock
/// that the program's Delay moves (the test host's clock and the sound clock go together), so the runs are silent and
/// deterministic. The values of <see cref="ChannelPlaying_over_time_as_Blitz3D"/> were confirmed on Blitz3D 1.98
/// (2026-11-27, through tools/BlitzOracle, with a silent WAV at volume 0) and are compared again with BOLT_ORACLE=1.
/// The rest follows bbaudio.cpp and gxaudio.cpp, or is Bolt's own check where Blitz3D has none.</summary>
[Collection(BlitzProgramsCollection.Name)]
public sealed class AudioTests : IDisposable
{
    readonly string dir = Path.Combine(Path.GetTempPath(), "bolt-audio-" + Guid.NewGuid().ToString("N"));
    readonly NullAudioBackend backend;

    public AudioTests()
    {
        Directory.CreateDirectory(dir);
        AudioDevice.UseBackend(() => new NullAudioBackend(manualClock: true), streamThread: false);
        backend = (NullAudioBackend)AudioDevice.Default.Backend;
        File.WriteAllBytes(Quiet, Wav(0.3, 22050, 1));
        File.WriteAllBytes(Stereo, Wav(0.3, 22050, 2));
        AudioProbe.Records.Clear();
        AudioProbe.Channels.Clear();
        AudioProbe.Kept.Clear();
    }

    public void Dispose()
    {
        AudioDevice.UseNullBackend();
        try { Directory.Delete(dir, true); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    string Quiet => Path.Combine(dir, "quiet.wav");
    string Stereo => Path.Combine(dir, "stereo.wav");
    string P(string name) => Path.Combine(dir, name);

    /// <summary>A silent 16-bit PCM WAV of the given length.</summary>
    static byte[] Wav(double seconds, int rate, int channels)
    {
        var data = new byte[(int)Math.Round(seconds * rate) * 2 * channels];
        using var m = new MemoryStream();
        using var w = new BinaryWriter(m);
        w.Write(Encoding.ASCII.GetBytes("RIFF")); w.Write(36 + data.Length); w.Write(Encoding.ASCII.GetBytes("WAVEfmt "));
        w.Write(16); w.Write((short)1); w.Write((short)channels); w.Write(rate); w.Write(rate * 2 * channels);
        w.Write((short)(2 * channels)); w.Write((short)16);
        w.Write(Encoding.ASCII.GetBytes("data")); w.Write(data.Length); w.Write(data);
        w.Flush();
        return m.ToArray();
    }

    /// <summary>Runs the program on a test host whose Delay moves the sound clock too; returns the host.</summary>
    TestHost RunOn(string source, bool debug = true, Action<BlitzRunOptions>? configure = null)
    {
        var host = new TestHost();
        host.Delayed += ms =>
        {
            backend.Advance(ms / 1000.0);
            AudioDevice.Default.PumpStreams();
        };
        var options = new BlitzRunOptions { Host = host, Debug = debug };
        options.Commands.Add(typeof(AudioProbe));
        configure?.Invoke(options);
        BlitzProgram.LoadFromText("m.bb", source, options).Run();
        return host;
    }

    string Output(string source) => RunOn(source).Output.ToString();

    BlitzRuntimeException Error(string source) => Assert.Throws<BlitzRuntimeException>(() => RunOn(source));

    // ---------------------------------------------------------------- against real Blitz3D

    /// <summary>ChannelPlaying right after PlaySound, while the sound plays, after its length, after StopChannel, while
    /// paused (it counts as playing), held at ChannelPitch 0 (it does not end), after FreeSound, for a looping sound, and
    /// of PlayMusic, which gives the same channel again for the same name in any case; missing files load as 0.</summary>
    [Fact]
    public void ChannelPlaying_over_time_as_Blitz3D()
    {
        var source = $"""
            Print LoadSound("{P("nope.wav")}")
            Print Load3DSound("{P("nope.wav")}")
            Print PlayMusic("{P("nope.mp3")}")
            Print PlayMusic("{P("nope.mid")}")
            Print ChannelPlaying(0)
            s=LoadSound("{Quiet}")
            Print (s<>0)
            SoundVolume s,0
            c=PlaySound(s)
            Print "a "+ChannelPlaying(c)
            Delay 50
            Print "b "+ChannelPlaying(c)
            Delay 700
            Print "c "+ChannelPlaying(c)
            c=PlaySound(s)
            StopChannel c
            Print "d "+ChannelPlaying(c)
            c=PlaySound(s)
            PauseChannel c
            Delay 700
            Print "e "+ChannelPlaying(c)
            ResumeChannel c
            Print "f "+ChannelPlaying(c)
            Delay 700
            Print "g "+ChannelPlaying(c)
            c=PlaySound(s)
            ChannelPitch c,0
            Delay 700
            Print "h "+ChannelPlaying(c)
            ChannelPitch c,22050
            Delay 700
            Print "i "+ChannelPlaying(c)
            c=PlaySound(s)
            FreeSound s
            Print "j "+ChannelPlaying(c)
            s=LoadSound("{Quiet}")
            SoundVolume s,0
            LoopSound s
            c=PlaySound(s)
            Delay 700
            Print "k "+ChannelPlaying(c)
            StopChannel c
            Print "l "+ChannelPlaying(c)
            m1=PlayMusic("{Quiet}")
            ChannelVolume m1,0
            m2=PlayMusic("{Quiet.ToUpperInvariant()}")
            ChannelVolume m2,0
            Print "m "+(m1=m2)+" "+(m1<>0)+" "+ChannelPlaying(m1)
            Delay 700
            Print "n "+ChannelPlaying(m1)
            s2=LoadSound("{Quiet}")
            SoundVolume s2,0
            SoundPitch s2,0
            c=PlaySound(s2)
            Delay 700
            Print "o "+ChannelPlaying(c)
            c=PlaySound(s2)
            c2=PlaySound(s2)
            Print "p "+(c<>c2)
            End
            """;
        var output = Output(source);
        Assert.Equal("0\n0\n0\n0\n0\n1\na 1\nb 1\nc 0\nd 0\ne 1\nf 1\ng 0\nh 1\ni 0\nj 0\nk 1\nl 0\nm 1 1 1\nn 0\no 0\np 1\n", output);
        if (Environment.GetEnvironmentVariable("BOLT_ORACLE") == "1")
        {
            Assert.True(Blitz3DOracle.IsAvailable, "BOLT_ORACLE=1 but real Blitz3D was not found.");
            Assert.Equal(output, Blitz3DOracle.Run(source));
        }
    }

    // ---------------------------------------------------------------- handle checks

    /// <summary>Every sound and channel command takes 0 silently (bbaudio.cpp: <c>if( !sound ) return;</c>), PlaySound(0)
    /// and ChannelPlaying(0) give 0.</summary>
    [Fact]
    public void Handle_0_is_ignored_everywhere() =>
        Assert.Equal("0 0\n", Output("""
            FreeSound 0 : LoopSound 0 : SoundPitch 0,100 : SoundVolume 0,1 : SoundPan 0,1
            StopChannel 0 : PauseChannel 0 : ResumeChannel 0 : ChannelPitch 0,100 : ChannelVolume 0,1 : ChannelPan 0,1
            Print PlaySound(0)+" "+ChannelPlaying(0)
            """));

    [Theory]
    [InlineData("FreeSound 99")]
    [InlineData("LoopSound 99")]
    [InlineData("SoundPitch 99,100")]
    [InlineData("SoundVolume 99,1")]
    [InlineData("SoundPan 99,1")]
    [InlineData("x=PlaySound(99)")]
    public void A_handle_that_is_no_sound_is_Sound_does_not_exist(string line) =>
        Assert.Equal("Sound does not exist", Error(line).BlitzMessage);

    [Fact]
    public void A_freed_sound_and_a_channel_passed_as_a_sound_do_not_exist()
    {
        Assert.Equal("Sound does not exist", Error($"s=LoadSound(\"{Quiet}\") : FreeSound s : FreeSound s").BlitzMessage);
        Assert.Equal("Sound does not exist", Error($"s=LoadSound(\"{Quiet}\") : c=PlaySound(s) : SoundVolume c,0").BlitzMessage);
    }

    /// <summary>Blitz3D has no check for channels (a bad handle crashes it); Bolt's always-on check says "Channel does not
    /// exist" for a handle that never was a channel, a sound handle among them.</summary>
    [Theory]
    [InlineData("StopChannel h")]
    [InlineData("PauseChannel h")]
    [InlineData("ResumeChannel h")]
    [InlineData("ChannelPitch h,100")]
    [InlineData("ChannelVolume h,1")]
    [InlineData("ChannelPan h,1")]
    [InlineData("x=ChannelPlaying(h)")]
    public void A_handle_that_never_was_a_channel_is_Channel_does_not_exist(string line)
    {
        Assert.Equal("Channel does not exist", Error($"s=LoadSound(\"{Quiet}\") : h=s\n{line}").BlitzMessage);
        Assert.Equal("Channel does not exist", Error($"h=12345\n{line}").BlitzMessage);
    }

    /// <summary>A channel whose sound ended or was freed stays a channel: every command does nothing and ChannelPlaying is
    /// 0, and it never controls a later sound (Blitz3D reuses channel objects; Bolt deliberately does not).</summary>
    [Fact]
    public void A_finished_channel_ignores_commands_and_leaves_later_sounds_alone()
    {
        var output = Output($"""
            s=LoadSound("{Quiet}")
            c=PlaySound(s)
            Delay 400
            d=PlaySound(s)
            StopChannel c : PauseChannel c : ChannelVolume c,0.5 : ChannelPitch c,0 : ChannelPan c,1 : ResumeChannel c
            Print ChannelPlaying(c)+" "+ChannelPlaying(d)
            FreeSound s
            StopChannel d : ChannelPitch d,0
            Print ChannelPlaying(d)
            """);
        Assert.Equal("0 1\n0\n", output);
    }

    // ---------------------------------------------------------------- many sounds (Review Focus 5)

    /// <summary>300 PlaySound calls in one loop: no error, at most the backend's voices are made, the oldest give way, and
    /// all have ended once the sound's length has passed.</summary>
    [Fact]
    public void Three_hundred_plays_in_a_loop()
    {
        var output = Output($"""
            s=LoadSound("{Quiet}")
            Dim c(300)
            For i=1 To 300 : c(i)=PlaySound(s) : Next
            Print ChannelPlaying(c(300))
            Delay 400
            n=0
            For i=1 To 300 : n=n+ChannelPlaying(c(i)) : Next
            Print n
            """);
        Assert.Equal("1\n0\n", output);
        Assert.True(backend.SourcesCreated <= NullAudioBackend.DefaultMaxSources);
    }

    /// <summary>Finished channels do not pile up in the handle table over a long run (they are forgotten at a later play,
    /// once their number has doubled since the last sweep), and an old handle still answers as a finished channel.</summary>
    [Fact]
    public void Finished_channel_handles_do_not_accumulate()
    {
        var output = Output($"""
            s=LoadSound("{Quiet}")
            c0=PlaySound(s)
            most=0
            For i=1 To 5000
              c=PlaySound(s)
              Delay 100
              If ProbeChannelHandles()>most Then most=ProbeChannelHandles()
            Next
            Print ChannelPlaying(c0)+" "+ChannelPlaying(c)
            StopChannel c0
            Print most
            """);
        var lines = output.Split('\n');
        Assert.Equal("0 1", lines[0]);
        Assert.InRange(int.Parse(lines[1]), 1, 70);
        Assert.InRange(backend.SourcesCreated, 1, 8);
    }

    /// <summary>ChannelPitch 0 holds the channel still and it keeps playing (confirmed above on Blitz3D); a negative pitch
    /// does the same in Bolt.</summary>
    [Fact]
    public void ChannelPitch_0_or_below_holds_the_channel() =>
        Assert.Equal("1 1\n", Output($"""
            s=LoadSound("{Quiet}")
            c=PlaySound(s) : ChannelPitch c,0
            d=PlaySound(s) : ChannelPitch d,-5
            Delay 2000
            Print ChannelPlaying(c)+" "+ChannelPlaying(d)
            """));

    // ---------------------------------------------------------------- sound settings

    [Fact]
    public void Sound_settings_reach_new_channels_and_channel_settings_reach_their_channel()
    {
        RunOn($"""
            s=LoadSound("{Quiet}")
            SoundPitch s,11025 : SoundVolume s,0.5 : SoundPan s,-0.5 : LoopSound s
            c=PlaySound(s)
            ProbeRecord c
            ChannelPitch c,44100 : ChannelVolume c,0.25 : ChannelPan c,1
            ProbeRecord c
            """);
        var (first, second) = (AudioProbe.Records[0], AudioProbe.Records[1]);
        Assert.Equal((11025, 0.5f, -0.5f, true), (first.Pitch, first.Volume, first.Pan, first.Loop));
        Assert.Equal((44100, 0.25f, 1f), (second.Pitch, second.Volume, second.Pan));
    }

    [Fact]
    public void LoadSound_keeps_stereo_and_Load3DSound_mixes_to_mono()
    {
        RunOn($"""
            a=LoadSound("{Stereo}") : b=Load3DSound("{Stereo}")
            ProbeSoundChannels a : ProbeSoundChannels b
            """);
        Assert.Equal([2, 1], AudioProbe.Channels);
    }

    // ---------------------------------------------------------------- music

    /// <summary>PlayMusic of a kind Bolt does not play (tracker music, MIDI, WMA) gives 0 with a debug warning once per
    /// extension; a missing file gives 0 silently, as in Blitz3D.</summary>
    [Fact]
    public void PlayMusic_of_an_unsupported_kind_gives_0_with_one_warning_per_extension()
    {
        foreach (var name in new[] { "a.mid", "b.mid", "c.xm", "d.wma" })
            File.WriteAllBytes(P(name), [1, 2, 3, 4]);
        var host = RunOn($"""
            Print PlayMusic("{P("a.mid")}")+" "+PlayMusic("{P("b.mid")}")+" "+PlayMusic("{P("c.xm")}")+" "+PlayMusic("{P("d.wma")}")
            Print PlayMusic("{P("missing.it")}")
            """);
        Assert.Equal("0 0 0 0\n0\n", host.Output.ToString());
        Assert.Equal(["PlayMusic cannot play .mid files in Bolt", "PlayMusic cannot play .xm files in Bolt",
            "PlayMusic cannot play .wma files in Bolt"], host.DebugLines);
        Assert.Empty(RunOn($"x=PlayMusic(\"{P("a.mid")}\")", debug: false).DebugLines);
    }

    /// <summary>Blitz3D keeps one channel per music file name (lower-cased): playing the same name again restarts it and
    /// gives the same handle (confirmed above on Blitz3D).</summary>
    [Fact]
    public void PlayMusic_again_restarts_the_same_channel()
    {
        var output = Output($"""
            m=PlayMusic("{Quiet}")
            Delay 200
            n=PlayMusic("{Quiet}")
            Delay 200
            Print (m=n)+" "+ChannelPlaying(m)
            Delay 200
            Print ChannelPlaying(m)
            """);
        Assert.Equal("1 1\n0\n", output);
    }

    [Fact]
    public void PlayCDTrack_gives_0_and_warns_that_it_has_no_effect()
    {
        var host = RunOn("Print PlayCDTrack(1)+\" \"+PlayCDTrack(2,2)");
        Assert.Equal("0 0\n", host.Output.ToString());
        Assert.Equal(["PlayCDTrack has no effect in Bolt"], host.DebugLines);
    }

    // ---------------------------------------------------------------- the run

    /// <summary>At the end of the run every sound is freed and every channel (music included) stopped; the process-wide
    /// device stays open for the next run.</summary>
    [Fact]
    public void The_end_of_the_run_frees_sounds_and_stops_channels_but_keeps_the_device()
    {
        var device = AudioDevice.Default;
        RunOn($"""
            s=LoadSound("{Quiet}") : LoopSound s : c=PlaySound(s)
            t=Load3DSound("{Stereo}")
            m=PlayMusic("{Quiet}")
            ProbeKeep c : ProbeKeep m
            """);
        Assert.Equal(0, backend.LiveBuffers);
        Assert.All(AudioProbe.Kept, channel => Assert.False(channel.IsPlaying));
        Assert.Same(device, AudioDevice.Default);
        Assert.False(device.IsClosed);
    }

    /// <summary>BlitzRunOptions.Mute mutes the device for the run and puts back what it was afterwards.</summary>
    [Fact]
    public void Mute_silences_the_run_and_is_restored_after()
    {
        AudioDevice.Default.Mute = false;
        var host = RunOn($"s=LoadSound(\"{Quiet}\") : Print ProbeMuted()", configure: o => o.Mute = true);
        Assert.Equal("1\n", host.Output.ToString());
        Assert.False(AudioDevice.Default.Mute);
        Assert.Equal("0\n", RunOn($"s=LoadSound(\"{Quiet}\") : Print ProbeMuted()").Output.ToString());
    }

    /// <summary>A run that ends by a runtime error ends its sound as any other: the sound still playing is stopped, the
    /// sounds are freed and the device's mute is put back.</summary>
    [Fact]
    public void A_run_that_ends_by_a_runtime_error_stops_its_sound_and_restores_Mute()
    {
        AudioDevice.Default.Mute = false;
        var error = Assert.Throws<BlitzRuntimeException>(() => RunOn($"""
            s=LoadSound("{Quiet}") : LoopSound s : c=PlaySound(s)
            ProbeKeep c
            Print ProbeMuted()+" "+ChannelPlaying(c)
            StopChannel 12345
            """, configure: o => o.Mute = true));
        Assert.Equal("Channel does not exist", error.BlitzMessage);
        Assert.False(Assert.Single(AudioProbe.Kept).IsPlaying);
        Assert.Equal(0, backend.LiveBuffers);
        Assert.False(AudioDevice.Default.Mute);
    }

    /// <summary>A program that uses no sound command leaves the device alone (it is not even opened for it).</summary>
    [Fact]
    public void A_program_without_sound_does_not_touch_the_device()
    {
        var opened = false;
        AudioDevice.UseBackend(() => { opened = true; return new NullAudioBackend(manualClock: true); }, streamThread: false);
        RunOn("Print 1", configure: o => o.Mute = true);
        Assert.False(opened);
    }
}

/// <summary>Probe commands for <see cref="AudioTests"/>: they look at the run's audio state from inside the program.</summary>
public static class AudioProbe
{
    internal sealed record Record(int Pitch, float Volume, float Pan, bool Loop);

    // Filled by the program as it runs (on the test's thread; the tests that use them run one at a time).
    internal static List<Record> Records { get; } = new();
    internal static List<int> Channels { get; } = new();
    internal static List<Channel> Kept { get; } = new();

    /// <summary>How many channel handles the run's handle table holds now.</summary>
    [BlitzCommand] public static int ProbeChannelHandles(BlitzRuntime runtime) => BlitzAudio.Of(runtime).ChannelHandleCount;

    [BlitzCommand] public static int ProbeMuted(BlitzRuntime runtime) => AudioDevice.Default.Mute ? 1 : 0;

    /// <summary>Records what the null backend was told for the channel's source.</summary>
    [BlitzCommand] public static void ProbeRecord(BlitzRuntime runtime, int channel)
    {
        var c = BlitzAudio.Of(runtime).Channel(channel)!;
        var source = ((NullAudioBackend)AudioDevice.Default.Backend).GetSource(c.Source);
        Records.Add(new Record(source.Pitch, source.Volume, source.Pan, source.Loop));
    }

    [BlitzCommand] public static void ProbeSoundChannels(BlitzRuntime runtime, int sound) =>
        Channels.Add(BlitzAudio.Of(runtime).Sound(sound)!.Sound.ChannelCount);

    [BlitzCommand] public static void ProbeKeep(BlitzRuntime runtime, int channel) => Kept.Add(BlitzAudio.Of(runtime).Channel(channel)!);
}

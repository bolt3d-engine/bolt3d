using Bolt.Blitz.Tests.Conformance;

namespace Bolt.Blitz.Tests.Commands;

/// <summary>Tweak, TweakInt, TweakOn and Watch from a Blitz program: Bolt's own commands for values tuned while the game
/// is made. Run on Bolt only: real Blitz3D has none of them.</summary>
[Collection(BlitzProgramsCollection.Name)]
public sealed class TweakCommandTests : IDisposable
{
    readonly string dir = Directory.CreateTempSubdirectory("bolt-tweak-cmd-").FullName;

    public void Dispose() => Directory.Delete(dir, true);

    (string Output, TestHost Host, BlitzRunOptions Options) Run(string source, Action<BlitzRunOptions>? configure = null, bool debug = true)
    {
        var host = new TestHost();
        var options = new BlitzRunOptions { Host = host, Debug = debug, WorkingDirectory = dir };
        configure?.Invoke(options);
        BlitzProgram.LoadFromText(Path.Combine(dir, "main.bb"), source, options).Run();
        return (host.Output.ToString(), host, options);
    }

    [Fact] public void Each_command_gives_its_default_without_any_source()
    {
        var (output, host, _) = Run("""
            Print Tweak("player/jump", 7.5, 2, 15)
            Print TweakInt("player/grip", 3, 0, 10)
            Print TweakOn("fx/fog", True)
            """);
        Assert.Equal("7.5\n3\n1\n", output);
        Assert.Empty(host.DebugLines);
    }

    [Fact] public void Values_come_from_tweaks_cfg_and_from_the_options()
    {
        File.WriteAllText(Path.Combine(dir, "tweaks.cfg"), "player/jump = 9\nfx/fog = off\n");
        var (output, _, options) = Run("""
            Print Tweak("player/jump", 7.5, 2, 15)
            Print TweakInt("player/grip", 3, 0, 10)
            Print TweakOn("fx/fog", True)
            """, o => o.Tweaks.Overrides["player/grip"] = "7");
        Assert.Equal("9.0\n7\n0\n", output);
        Assert.Equal([TweakSource.File, TweakSource.CommandLine, TweakSource.File], options.Tweaks.Entries.Select(e => e.Source));
    }

    [Fact] public void The_kinds_are_recorded_for_the_report()
    {
        var (_, _, options) = Run("""
            a# = Tweak("a", 1, 0, 2)
            b = TweakInt("b", 1, 0, 2)
            c = TweakOn("c", False)
            """);
        Assert.Equal([TweakKind.Float, TweakKind.Int, TweakKind.Switch], options.Tweaks.Entries.Select(e => e.Kind));
        Assert.Equal((0f, 1f), (options.Tweaks.Entries[2].Low, options.Tweaks.Entries[2].High));
    }

    [Fact] public void A_tweak_read_every_frame_follows_a_change_at_once()
    {
        // Delay stands for a frame: the overlay changes the value between two reads.
        var (output, _, _) = Run("""
            For i = 1 To 2
            	Print Tweak("speed", 1, 0, 10)
            	Delay 1
            Next
            """, o => ((TestHost)o.Host!).Delayed += _ => o.Tweaks.Set("speed", 5));
        Assert.Equal("1.0\n5.0\n", output);
    }

    [Fact] public void Warnings_go_to_the_debug_log_in_debug_mode_only()
    {
        const string source = "Print Tweak(\"jump\", 7.5, 2, 15)";
        var (_, debug, _) = Run(source, o => o.Tweaks.Overrides["jump"] = "40");
        Assert.Contains(debug.DebugLines, l => l.Contains("outside its range"));
        var (output, release, _) = Run(source, o => o.Tweaks.Overrides["jump"] = "40", debug: false);
        Assert.Equal("40.0\n", output);
        Assert.Empty(release.DebugLines);
    }

    [Fact] public void A_bad_name_stops_the_program()
    {
        var e = Assert.Throws<BlitzRuntimeException>(() => Run("x = Tweak(\"a=b\", 1, 0, 2)"));
        Assert.Contains("A tweak name cannot be empty", e.Message);
    }

    [Fact] public void Watch_records_numbers_and_text()
    {
        var (_, _, options) = Run("""
            For i = 1 To 3
            	Watch "frame", i
            Next
            Watch "state", "playing"
            Watch "speed", 2.5
            """);
        Assert.Equal([("frame", "3"), ("state", "playing"), ("speed", "2.5")], options.Tweaks.Watches.Select(w => (w.Name, w.Value)));
    }

    [Fact] public void A_program_that_never_tweaks_never_reads_tweaks_cfg()
    {
        File.WriteAllText(Path.Combine(dir, "tweaks.cfg"), "x = 1\n");
        var (_, _, options) = Run("Print 1");
        Assert.False(options.Tweaks.Started);
    }
}

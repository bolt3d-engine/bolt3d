using System.Diagnostics;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using Bolt.Audio;
using Xunit.Abstractions;
using Bolt.Testing;

namespace Bolt.Blitz.SmokeTests;

/// <summary>Fuse Alley (samples/blitz/games/fuse-alley/main.bb), the bomb maze for the local network. <c>-- autotest</c>
/// shows every screen, checks the mazes of its Data lines, then four bots play a practice match on a fixed clock. The
/// network test runs the game twice as processes of the built tool, a host and a guest on this machine: the host runs
/// the match with two bots, the guest's bot plays by sending its keys, and the guest checks its copy of the match
/// against the host's at the end of every round. Each run is in a temporary copy of the game's folder (the game keeps
/// its preferences, <c>.prefs</c>, beside itself).</summary>
[Collection(WindowCollection.Name)]
[Trait("Category", "Gpu")]
public sealed partial class FuseAlleyTests(ITestOutputHelper log) : IDisposable
{
    readonly string copy = CopyGame();

    public void Dispose()
    {
        try { Directory.Delete(copy, recursive: true); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    static string Here([CallerFilePath] string thisFile = "") => RepositoryFolders.SourceFolder(thisFile);

    static string GameFolder() => Path.GetFullPath(Path.Combine(Here(), "..", "..", "samples", "blitz", "games", "fuse-alley"));

    static string CopyGame()
    {
        var to = Path.Combine(Path.GetTempPath(), "bolt-fuse-alley-" + Guid.NewGuid().ToString("N"));
        CopyFolder(GameFolder(), to);
        return to;
    }

    static void CopyFolder(string from, string to)
    {
        Directory.CreateDirectory(to);
        foreach (var file in Directory.EnumerateFiles(from))
            if (Path.GetFileName(file) != ".prefs")
                File.Copy(file, Path.Combine(to, Path.GetFileName(file)));
        foreach (var folder in Directory.EnumerateDirectories(from))
            if (Path.GetFileName(folder) != "shots")
                CopyFolder(folder, Path.Combine(to, Path.GetFileName(folder)));
    }

    [GeneratedRegex(@"^round \d+: .*$", RegexOptions.Multiline)]
    private static partial Regex RoundLine();

    [GeneratedRegex(@"^match over: .*$", RegexOptions.Multiline)]
    private static partial Regex MatchLine();

    /// <summary>Every screen once, the four mazes read and checked, then a practice match to two wins: the bots break
    /// crates, someone wins each round that is not a draw, and the match ends.</summary>
    [Fact]
    public void Every_screen_shows_and_four_bots_play_a_practice_match()
    {
        Assert.True(Environment.GetEnvironmentVariable("BOLT_AUDIO_TESTS") == "1" || !AudioDevice.Default.IsAvailable,
            "the game would be heard: the tests' sound device is not the silent one");
        var debugLog = new StringWriter { NewLine = "\n" };
        var previous = Console.Error;
        var watch = Stopwatch.StartNew();
        WindowHost host;
        string output;
        GraphicsRun.OnGpu(() => Console.SetError(debugLog));
        try
        {
            (host, output) = GraphicsRun.RunFile(Path.Combine(copy, "main.bb"),
                o =>
                {
                    o.WorkingDirectory = copy;
                    o.CommandLine = "autotest wins 2";
                    o.Mute = true;
                    o.Control.FixedTime = true;
                },
                null);
        }
        finally
        {
            GraphicsRun.OnGpu(() => Console.SetError(previous));
        }
        log.WriteLine($"main.bb -- autotest: {watch.ElapsedMilliseconds} ms");
        log.WriteLine(output);
        Assert.Equal("", debugLog.ToString());
        Assert.True(host.EndedByEnd, "the game did not end by End");

        Assert.Contains("mazes: 4 read and checked", output);
        foreach (var screen in new[] { "menu", "settings", "how to play", "credits", "join", "lobby" })
            Assert.Contains("screen: " + screen, output);
        var rounds = RoundLine().Matches(output).Select(m => m.Value).ToList();
        Assert.True(rounds.Count >= 2, "fewer than two rounds were played");
        Assert.All(rounds, r => Assert.Matches(@", \d+ frames, [1-9]\d* crates, hash \d+$", r));
        Assert.Matches(@"match over: winner .+ \(place [1-4]\), scores", MatchLine().Match(output).Value);
        Assert.Contains("autotest done", output);
    }

    /// <summary>A host and a guest on this machine play a match to one win over the network (the net game commands on
    /// TCP, port 47790 up). Both end with exit code 0, the guest prints the same round and match lines as the host
    /// (each with the host's MatchHash, which the guest checked against its own copy), and the guest received the
    /// host's snapshots all along.</summary>
    [Fact]
    public void A_host_and_a_guest_play_a_match_over_the_network_and_agree_on_every_round()
    {
        using var hostProcess = StartBolt("run", Path.Combine(copy, "main.bb"), "--headless", "--mute", "--net-port", "47790",
            "--timeout", "240", "--", "autotest", "host", "players", "2", "bots", "2", "wins", "1", "name", "Hostess", "wait", "120");
        // The guest searches no network: it goes straight to the host's port, and tries again until the host is up.
        using var guestProcess = StartBolt("run", Path.Combine(copy, "main.bb"), "--headless", "--mute", "--timeout", "240",
            "--", "autotest", "join", "address", "127.0.0.1:47790", "name", "Visitor", "wait", "120");
        var host = Finish(hostProcess, "host");
        var guest = Finish(guestProcess, "guest");

        Assert.True(host.Exit == 0, $"the host ended with exit code {host.Exit}");
        Assert.True(guest.Exit == 0, $"the guest ended with exit code {guest.Exit}");
        Assert.Contains("joined: Visitor in place 2", host.Out);
        Assert.Contains("starting with 4 players", host.Out);

        var hostRounds = RoundLine().Matches(host.Out).Select(m => m.Value.TrimEnd()).ToList();
        var guestRounds = RoundLine().Matches(guest.Out).Select(m => m.Value.TrimEnd()).ToList();
        Assert.NotEmpty(hostRounds);
        Assert.Equal(hostRounds, guestRounds);
        Assert.DoesNotContain("this machine's copy differs", guest.Out);
        Assert.Equal(MatchLine().Match(host.Out).Value.TrimEnd(), MatchLine().Match(guest.Out).Value.TrimEnd());

        var snaps = Regex.Match(guest.Out, @"snapshots received: (\d+)");
        Assert.True(snaps.Success && int.Parse(snaps.Groups[1].Value) > 300, "the guest received few snapshots: " + snaps.Value);
    }

    sealed record Result(int Exit, string Out);

    /// <summary>The built tool, as the build of the test project says (assembly metadata "BoltCliPath").</summary>
    static string ToolPath()
    {
        var path = typeof(FuseAlleyTests).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
            .FirstOrDefault(a => a.Key == "BoltCliPath")?.Value;
        Assert.True(path is not null && File.Exists(path), $"the built tool is missing: {path}");
        return path!;
    }

    sealed class Running(Process process, Task<string> output, Task<string> error) : IDisposable
    {
        public Process Process { get; } = process;
        public Task<string> Output { get; } = output;
        public Task<string> Error { get; } = error;

        public void Dispose()
        {
            if (!Process.HasExited) Process.Kill(entireProcessTree: true);
            Process.Dispose();
        }
    }

    Running StartBolt(params string[] args)
    {
        var start = new ProcessStartInfo("dotnet")
        {
            WorkingDirectory = copy,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };
        start.ArgumentList.Add(ToolPath());
        foreach (var a in args) start.ArgumentList.Add(a);
        var process = Process.Start(start)!;
        process.StandardInput.Close();
        return new Running(process, process.StandardOutput.ReadToEndAsync(), process.StandardError.ReadToEndAsync());
    }

    Result Finish(Running run, string who)
    {
        if (!run.Process.WaitForExit(300_000)) Assert.Fail($"the {who} did not end within 300 s");
        var output = run.Output.Result.Replace("\r\n", "\n");
        var error = run.Error.Result.Replace("\r\n", "\n");
        log.WriteLine($"--- {who}, exit {run.Process.ExitCode}");
        log.WriteLine(output);
        if (error.Length > 0) log.WriteLine("stderr: " + error);
        return new Result(run.Process.ExitCode, output);
    }
}

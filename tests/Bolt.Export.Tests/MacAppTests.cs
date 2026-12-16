using System.Diagnostics;
using Bolt.Export.Packaging;
using Bolt.Export.Packaging.Mac;
using Bolt.Export.Tools;
using Xunit.Abstractions;

namespace Bolt.Export.Tests;

/// <summary>Cargo Hill exported both ways through <c>bolt export</c> (<see cref="ExportCommand"/>: the program checked and
/// printed, its media packed by its <c>export.json</c>, the project written and handed to <see cref="MacPackager"/>), each
/// once for the class. The export tools come from Bolt's own <c>export-tools</c> folder (or <c>BOLT_EXPORT_TOOLS</c>);
/// the first run on a computer fetches what is missing, as <c>bolt export --get-tools</c> does. Each build takes a minute
/// or more, so the class is marked <c>[Trait("Category", "Slow")]</c>: <c>dotnet test tests/Bolt.Export.Tests --filter
/// "Category!=Slow"</c> leaves it out, <c>--filter "Category=Slow"</c> runs only it.
/// <para>The game is exported from a copy whose <c>export.json</c> has an id of its own for each run (<see cref="Id"/>):
/// macOS keeps what it knows about an app (its saved windows, whether it crashed) by bundle id, and an app of an
/// earlier run, or of an earlier Bolt, must not change how this one starts.</para></summary>
public sealed class CargoHillApps : IDisposable
{
    public string Root { get; } = Directory.CreateTempSubdirectory("bolt-cargo-hill-").FullName;

    public static string GameFolder => Path.Combine(Repo.Root, "samples", "blitz", "games", "cargo-hill");

    /// <summary>The id the exported apps have, new for each run: "cargo-hill-" and 8 hexadecimal digits.</summary>
    public string Id { get; } = "cargo-hill-" + Guid.NewGuid().ToString("N")[..8];

    readonly Lazy<string> copy;

    public CargoHillApps() => copy = new(CopyGame);

    /// <summary>The copy of the game that is exported, with <see cref="Id"/> in its export.json.</summary>
    string CopyGame()
    {
        var folder = Path.Combine(Root, "game");
        foreach (var file in Directory.EnumerateFiles(GameFolder, "*", SearchOption.AllDirectories))
        {
            var to = Path.Combine(folder, Path.GetRelativePath(GameFolder, file));
            Directory.CreateDirectory(Path.GetDirectoryName(to)!);
            File.Copy(file, to);
        }
        var json = Path.Combine(folder, "export.json");
        var text = File.ReadAllText(json);
        Assert.Contains("\"cargo-hill-2moe\"", text);
        File.WriteAllText(json, text.Replace("\"cargo-hill-2moe\"", $"\"{Id}\""));
        return folder;
    }

    readonly Dictionary<AppKind, Task<Built>> builds = [];

    public sealed record Built(string App, TimeSpan Time, string Stdout, string Stderr);

    /// <summary>Deletes the folder, unless BOLT_TEST_KEEP=1 (to look at the apps after a run).</summary>
    public void Dispose()
    {
        if (Environment.GetEnvironmentVariable("BOLT_TEST_KEEP") == "1") return;
        try { Directory.Delete(Root, recursive: true); } catch (IOException) { }
    }

    /// <summary>The app of one kind, built on first use.</summary>
    public Task<Built> Get(AppKind kind)
    {
        lock (builds)
        {
            if (!builds.TryGetValue(kind, out var build)) builds[kind] = build = Task.Run(() => Build(kind));
            return build;
        }
    }

    static readonly SemaphoreSlim OneAtATime = new(1, 1);

    async Task<Built> Build(AppKind kind)
    {
        await OneAtATime.WaitAsync();
        try
        {
            string[] kindWords = kind == AppKind.DotnetInside ? ["--dotnet-inside"] : [];
            var (tools, toolsOut, toolsError) = Export([.. kindWords, "--get-tools"]);
            Assert.True(tools == 0, $"bolt export --get-tools: exit {tools}\n{toolsOut}\n{toolsError}");

            // A space, an accent and an apostrophe, as in a folder named "Jeux d'été": MSBuild once failed on the apostrophe.
            var output = Path.Combine(Root, (kind == AppKind.Native ? "native" : "dotnet") + " d'été");
            var clock = Stopwatch.StartNew();
            var (exit, stdout, stderr) = Export([Path.Combine(copy.Value, "main.bb"), "--out", output, .. kindWords]);
            Assert.True(exit == 0, $"bolt export: exit {exit}\n{stdout}\n{stderr}");
            var app = OperatingSystem.IsWindows() ? Path.Combine(output, "windows-" + ExportTools.ThisProcessor(), "Cargo Hill")
                : OperatingSystem.IsLinux() ? Path.Combine(output, "linux-" + ExportTools.ThisProcessor(), "Cargo Hill")
                : Path.Combine(output, "macos-" + ExportTools.ThisProcessor(), "Cargo Hill.app");
            Assert.Contains("Done          " + app, stdout);
            return new Built(app, clock.Elapsed, stdout, stderr);
        }
        finally
        {
            OneAtATime.Release();
        }
    }

    static (int Exit, string Stdout, string Stderr) Export(string[] args)
    {
        var stdout = new StringWriter();
        var stderr = new StringWriter();
        var host = new ExportHost { Interactive = false, AskGit = false };
        var exit = ExportCommand.Run(args, new StringReader(""), stdout, stderr, host);
        return (exit, stdout.ToString(), stderr.ToString());
    }
}

[Trait("Category", "Slow")]
public sealed class MacAppTests(CargoHillApps apps, ITestOutputHelper output) : IClassFixture<CargoHillApps>
{
    public static TheoryData<AppKind> Kinds => new() { AppKind.Native, AppKind.DotnetInside };

    [MacTheory, MemberData(nameof(Kinds))]
    public async Task The_app_has_its_layout_plist_icon_and_signature(AppKind kind)
    {
        var built = await apps.Get(kind);
        var app = built.App;
        output.WriteLine($"{kind}: built in {built.Time.TotalSeconds:0} s; {Size(app) / 1e6:0.0} MB, of which media {Size(Path.Combine(app, "Contents", "Resources", "game")) / 1e6:0.0} MB");
        Assert.Equal("Cargo Hill.app", Path.GetFileName(app));
        var macOS = Path.Combine(app, "Contents", "MacOS");
        var executable = Path.Combine(macOS, "Cargo Hill");
        Assert.True(MachO.IsMachO(executable));
        Assert.True(MachO.IsMachO(Path.Combine(macOS, "libopenal.dylib")));   // a file of its own, replaceable
        Assert.True(MachO.IsMachO(Path.Combine(macOS, "libglfw.3.dylib")));
        Assert.Empty(Directory.GetFiles(app, "*.pdb", SearchOption.AllDirectories));
        Assert.Empty(Directory.GetDirectories(app, "*.dSYM", SearchOption.AllDirectories));
        if (kind == AppKind.Native)
        {
            Assert.False(File.Exists(Path.Combine(macOS, "Game.dll")));
            Assert.False(File.Exists(Path.Combine(macOS, "libcoreclr.dylib")));
        }
        else
        {
            // One file: the runtime and every assembly are inside the executable, so Contents/MacOS holds only code.
            Assert.Empty(Directory.GetFiles(macOS, "*.dll"));
            var bundle = File.ReadAllBytes(executable);
            // Aether.Physics2D as the package ships it: the trimmer left it whole.
            var aether = File.ReadAllBytes(typeof(nkast.Aether.Physics2D.Dynamics.World).Assembly.Location);
            Assert.True(bundle.AsSpan().IndexOf(aether) >= 0, "Aether.Physics2D.dll is not in the app whole");
        }
        // No path of the maker's computer in the code: the repository, the temporary folder (where the project is built),
        // the home folder.
        var code = File.ReadAllBytes(executable);
        foreach (var path in new[] { Repo.Root, Path.GetTempPath().TrimEnd('/'), Path.GetFullPath(Path.GetTempPath()).TrimEnd('/'),
                     "/private" + Path.GetTempPath().TrimEnd('/'), Environment.GetFolderPath(Environment.SpecialFolder.UserProfile) })
            foreach (var encoding in new System.Text.Encoding[] { System.Text.Encoding.UTF8, System.Text.Encoding.Unicode })
                Assert.True(code.AsSpan().IndexOf(encoding.GetBytes(path)) < 0, $"{path} is in the executable");
        output.WriteLine("Contents/MacOS: " + string.Join(", ", Directory.GetFileSystemEntries(macOS).Select(Path.GetFileName).Order()));

        var resources = Path.Combine(app, "Contents", "Resources");
        Assert.True(File.Exists(Path.Combine(resources, "game", "credits.txt")));
        Assert.True(File.Exists(Path.Combine(resources, "game", "media", "engine", "engine.wav")));
        Assert.Empty(Directory.GetFiles(Path.Combine(resources, "game"), "*.bb", SearchOption.AllDirectories));
        Assert.False(File.Exists(Path.Combine(resources, "game", "settings.cfg")));   // export.json leaves it out
        Assert.Contains("Apache License", File.ReadAllText(Path.Combine(resources, "LICENSES.txt")));
        Assert.True(MacPackager.IsOurs(app));
        var icns = File.ReadAllBytes(Path.Combine(resources, "icon.icns"));
        Assert.Equal("icns"u8.ToArray(), icns[..4]);
        Assert.True(icns.Length > 10_000);

        var plist = MacPackagerTests.Plist(Path.Combine(app, "Contents", "Info.plist"));
        Assert.Equal("bolt3d." + apps.Id, plist.GetProperty("CFBundleIdentifier").GetString());   // the id in export.json
        Assert.Equal("Cargo Hill", plist.GetProperty("CFBundleName").GetString());
        Assert.Equal("Cargo Hill", plist.GetProperty("CFBundleExecutable").GetString());
        Assert.Equal("1.0", plist.GetProperty("CFBundleShortVersionString").GetString());
        Assert.Equal("icon", plist.GetProperty("CFBundleIconFile").GetString());
        Assert.Equal("APPL", plist.GetProperty("CFBundlePackageType").GetString());
        Assert.True(plist.GetProperty("NSHighResolutionCapable").GetBoolean());
        output.WriteLine("LSMinimumSystemVersion " + plist.GetProperty("LSMinimumSystemVersion").GetString());

        await ToolProcess.RunCheckedAsync("codesign", ["--verify", "--strict", "--deep", "--verbose=2", app], "verify", CancellationToken.None);
        var details = await ToolProcess.RunCheckedAsync("codesign", ["-dv", app], "codesign -dv", CancellationToken.None);
        Assert.Contains("Signature=adhoc", details);
        Assert.Contains("Identifier=bolt3d." + apps.Id, details);
        Assert.Contains(ExportCommand.UnsignedNote, built.Stdout);
    }

    [MacTheory, MemberData(nameof(Kinds))]
    public async Task The_app_runs_the_self_test_as_bolt_run_does(AppKind kind)
    {
        var built = await apps.Get(kind);
        var expected = await Reference.Value;
        var ran = await Run(Path.Combine(built.App, "Contents", "MacOS", "Cargo Hill"), ["autotest"],
            new() { ["BOLT_MUTE"] = "1", ["BOLT_WINDOWED"] = "1", ["BOLT_SAVES"] = Path.Combine(apps.Root, "saves-" + kind) });
        output.WriteLine($"bolt run --release: {expected.Total.TotalSeconds:0.00} s, first line at {expected.FirstLine.TotalSeconds:0.00} s");
        output.WriteLine($"{kind}: {ran.Total.TotalSeconds:0.00} s, first line at {ran.FirstLine.TotalSeconds:0.00} s");
        output.WriteLine(ran.Output);
        Assert.Equal(0, ran.ExitCode);
        Assert.Contains("autotest done: 8 of 8 delivered", ran.Output);
        Assert.Equal(expected.Output, ran.Output);
        // AppKit's own word that it ignores the saved state of the windows (MacRestoration): a launch after a crash
        // cannot stop on the alert "quit unexpectedly while reopening windows".
        Assert.Contains("ApplePersistenceIgnoreState", ran.Errors);
    }

    /// <summary>The app signed again under the hardened runtime (ad hoc, as <c>--sign -</c>), as <c>--sign</c> does with
    /// the maker's certificate: it still starts (with .NET inside, through the JIT entitlement).</summary>
    [MacTheory, MemberData(nameof(Kinds))]
    public async Task Under_the_hardened_runtime_the_app_still_starts(AppKind kind)
    {
        var built = await apps.Get(kind);
        var copy = Path.Combine(apps.Root, "hardened-" + kind, "Cargo Hill.app");
        Directory.CreateDirectory(Path.GetDirectoryName(copy)!);
        await ToolProcess.RunCheckedAsync("ditto", [built.App, copy], "ditto", CancellationToken.None);
        await MacPackager.SignAsync(copy, "Cargo Hill", kind, "-", apps.Root, CancellationToken.None);
        var details = await ToolProcess.RunCheckedAsync("codesign", ["-dv", copy], "codesign -dv", CancellationToken.None);
        Assert.Contains("runtime", details);
        var ran = await Run(Path.Combine(copy, "Contents", "MacOS", "Cargo Hill"), ["autotest", "quick", "level", "1"],
            new() { ["BOLT_MUTE"] = "1", ["BOLT_WINDOWED"] = "1", ["BOLT_SAVES"] = Path.Combine(apps.Root, "saves-hardened-" + kind) });
        Assert.Equal(0, ran.ExitCode);
        Assert.Contains("level 1 opened", ran.Output);
    }

    /// <summary>With an identity from the keychain in BOLT_TEST_SIGN_IDENTITY (codesign may ask to use the key), the app is
    /// signed with it; skipped otherwise.</summary>
    [MacFact]
    public async Task With_the_makers_identity_the_app_is_signed_with_it()
    {
        if (Environment.GetEnvironmentVariable("BOLT_TEST_SIGN_IDENTITY") is not { Length: > 0 } identity) return;
        var built = await apps.Get(AppKind.Native);
        var copy = Path.Combine(apps.Root, "signed", "Cargo Hill.app");
        Directory.CreateDirectory(Path.GetDirectoryName(copy)!);
        await ToolProcess.RunCheckedAsync("ditto", [built.App, copy], "ditto", CancellationToken.None);
        await MacPackager.SignAsync(copy, "Cargo Hill", AppKind.Native, identity, apps.Root, CancellationToken.None);
        var details = await ToolProcess.RunCheckedAsync("codesign", ["-dv", copy], "codesign -dv", CancellationToken.None);
        Assert.Contains("Authority=", details);
    }

    // ----- running -----

    internal static readonly Lazy<Task<Ran>> Reference = new(() => Run(BoltCli(),
        ["run", Path.Combine(CargoHillApps.GameFolder, "main.bb"), "--release", "--mute", "--windowed", "--no-wait", "--", "autotest"], []));

    /// <summary>The bolt command built beside this test project (the project references it).</summary>
    static string BoltCli()
    {
        var configuration = AppContext.BaseDirectory.Contains($"{Path.DirectorySeparatorChar}Release{Path.DirectorySeparatorChar}", StringComparison.Ordinal) ? "Release" : "Debug";
        return Path.Combine(Repo.Root, "tools", "Bolt.Cli", "bin", configuration, "net10.0", OperatingSystem.IsWindows() ? "Bolt.Cli.exe" : "Bolt.Cli");
    }

    internal sealed record Ran(int ExitCode, string Output, TimeSpan FirstLine, TimeSpan Total, string Errors = "");

    internal static async Task<Ran> Run(string file, string[] arguments, Dictionary<string, string> environment)
    {
        var start = new ProcessStartInfo(file)
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            RedirectStandardInput = true,
            UseShellExecute = false,
        };
        foreach (var argument in arguments) start.ArgumentList.Add(argument);
        foreach (var (name, value) in environment) start.Environment[name] = value;
        var lines = new List<string>();
        TimeSpan? first = null;
        var clock = Stopwatch.StartNew();
        using var process = new Process { StartInfo = start };
        process.OutputDataReceived += (_, e) =>
        {
            if (e.Data is null) return;
            lock (lines)
            {
                first ??= clock.Elapsed;
                lines.Add(e.Data);
            }
        };
        var errors = new List<string>();
        process.ErrorDataReceived += (_, e) =>
        {
            if (e.Data is null) return;
            lock (errors) errors.Add(e.Data);
        };
        process.Start();
        process.StandardInput.Close();
        process.BeginOutputReadLine();
        process.BeginErrorReadLine();
        using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(3));
        try { await process.WaitForExitAsync(timeout.Token); }
        catch (OperationCanceledException)
        {
            process.Kill(entireProcessTree: true);
            throw new TimeoutException(Path.GetFileName(file) + " did not end within 3 minutes");
        }
        process.WaitForExit();
        lock (lines) lock (errors)
            return new Ran(process.ExitCode, string.Join("\n", lines), first ?? clock.Elapsed, clock.Elapsed, string.Join("\n", errors));
    }

    internal static long Size(string folder) => Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories).Sum(f => new FileInfo(f).Length);
}

using System.Diagnostics;
using Bolt.Export.Packaging;
using Bolt.Export.Packaging.Mac;
using Xunit.Abstractions;

namespace Bolt.Export.Tests;

/// <summary>Cargo Hill printed into an export project by hand (the printed game, a <c>Program.cs</c> that runs it with the
/// media in the app's <c>Contents/Resources/game</c>, the media, an icon) and packed by <see cref="MacPackager"/> both
/// ways, each once for the class. Each build takes a minute or more, so the class is marked
/// <c>[Trait("Category", "Slow")]</c>: <c>dotnet test tests/Bolt.Export.Tests --filter "Category!=Slow"</c> leaves it out,
/// <c>--filter "Category=Slow"</c> runs only it.</summary>
public sealed class CargoHillApps : IDisposable
{
    /// <summary>The temporary folder by its real path (/private/var, not the link /var): MSBuild resolves a project
    /// reference's own references against the real path, and the reference to the repository's Bolt.Blitz is absolute.</summary>
    public string Root { get; } = RealPath(Directory.CreateTempSubdirectory("bolt-cargo-hill-").FullName);

    static string RealPath(string path) =>
        path.StartsWith("/var/", StringComparison.Ordinal) && Directory.Exists("/private/var") ? "/private" + path : path;
    public ExportProject Project { get; }
    public static string GameFolder => Path.Combine(Repo.Root, "samples", "blitz", "games", "cargo-hill");

    readonly Dictionary<ExportKind, Task<Built>> builds = [];

    public sealed record Built(string App, TimeSpan Time, IReadOnlyList<string> Log);

    public CargoHillApps()
    {
        var folder = Path.Combine(Root, "project");
        Directory.CreateDirectory(folder);
        var printed = BlitzPrinter.PrintFile(Path.Combine(GameFolder, "main.bb"));
        File.WriteAllText(Path.Combine(folder, "Game.cs"), printed.Code);
        File.WriteAllText(Path.Combine(folder, "Program.cs"), ProgramCs);
        File.WriteAllText(Path.Combine(folder, "Game.csproj"), GameCsproj(Path.Combine(Repo.Root, "src", "Bolt.Blitz", "Bolt.Blitz.csproj")));
        File.WriteAllText(Path.Combine(folder, "LICENSES.txt"), "Bolt3D: Apache-2.0\n");
        File.Copy(Path.Combine(GameFolder, "media", "physics-assets", "crate.png"), Path.Combine(folder, "icon.png"));
        CopyMedia(GameFolder, Path.Combine(folder, "game"));
        Project = new ExportProject(folder, new ExportSettings("cargo-hill", "Cargo Hill", "1.0"));
    }

    /// <summary>Deletes the folder, unless BOLT_TEST_KEEP=1 (to look at the apps after a run).</summary>
    public void Dispose()
    {
        if (Environment.GetEnvironmentVariable("BOLT_TEST_KEEP") == "1") return;
        try { Directory.Delete(Root, recursive: true); } catch (IOException) { }
    }

    /// <summary>The app of one kind, built on first use.</summary>
    public Task<Built> Get(ExportKind kind)
    {
        lock (builds)
        {
            if (!builds.TryGetValue(kind, out var build)) builds[kind] = build = Build(kind);
            return build;
        }
    }

    async Task<Built> Build(ExportKind kind)
    {
        var log = new List<string>();
        var clock = Stopwatch.StartNew();
        var request = new ExportRequest(kind, null, Path.Combine(Root, kind == ExportKind.Native ? "native" : "dotnet"));
        var app = await new MacPackager().PackageAsync(Project, request, new Collect(log), CancellationToken.None);
        return new Built(app, clock.Elapsed, log);
    }

    sealed class Collect(List<string> lines) : IProgress<string>
    {
        public void Report(string value) { lock (lines) lines.Add(value); }
    }

    /// <summary>The game's folder without its programs, saves and screenshots, as the export packs it.</summary>
    static void CopyMedia(string from, string to)
    {
        foreach (var file in Directory.EnumerateFiles(from, "*", SearchOption.AllDirectories))
        {
            var relative = Path.GetRelativePath(from, file);
            if (relative.EndsWith(".bb", StringComparison.OrdinalIgnoreCase) || relative.EndsWith(".cfg", StringComparison.OrdinalIgnoreCase)
                || relative.StartsWith("shots", StringComparison.Ordinal) || Path.GetFileName(relative).StartsWith('.')) continue;
            var target = Path.Combine(to, relative);
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(file, target);
        }
    }

    /// <summary>A stand-in for the export's start-up (ExportedGame.Run): the printed program in a window, its media in the
    /// app's Resources, release mode, the transcript on standard output, BOLT_MUTE and BOLT_WINDOWED as the design names
    /// them.</summary>
    const string ProgramCs = """
        using Bolt.Blitz;

        var folder = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "..", "Resources", "game"));
        var options = new BlitzRunOptions
        {
            Debug = false,
            CommandLine = string.Join(" ", args),
            WorkingDirectory = folder,
            Mute = Environment.GetEnvironmentVariable("BOLT_MUTE") == "1",
            Fullscreen = Environment.GetEnvironmentVariable("BOLT_WINDOWED") == "1" ? FullscreenChoice.Never : FullscreenChoice.Program,
        };
        using var host = new WindowHost(options) { Transcript = Console.Out, WaitAtEnd = false };
        options.Host = host;
        try
        {
            BoltGame.Game.Program().Run(options);
            return 0;
        }
        catch (BlitzRuntimeException e)
        {
            Console.Error.WriteLine(e.Message);
            return 2;
        }
        finally
        {
            Console.Out.Flush();
        }

        """;

    static string GameCsproj(string blitz) => $"""
        <Project Sdk="Microsoft.NET.Sdk">
          <PropertyGroup>
            <OutputType>Exe</OutputType>
            <TargetFramework>net10.0</TargetFramework>
            <AssemblyName>Game</AssemblyName>
            <ImplicitUsings>enable</ImplicitUsings>
            <Nullable>disable</Nullable>
            <InvariantGlobalization>true</InvariantGlobalization>
          </PropertyGroup>
          <ItemGroup>
            <ProjectReference Include="{blitz}" />
          </ItemGroup>
        </Project>

        """;
}

[Trait("Category", "Slow")]
public sealed class MacAppTests(CargoHillApps apps, ITestOutputHelper output) : IClassFixture<CargoHillApps>
{
    public static TheoryData<ExportKind> Kinds => new() { ExportKind.Native, ExportKind.DotnetInside };

    [MacTheory, MemberData(nameof(Kinds))]
    public async Task The_app_has_its_layout_plist_icon_and_signature(ExportKind kind)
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
        if (kind == ExportKind.Native)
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
        output.WriteLine("Contents/MacOS: " + string.Join(", ", Directory.GetFileSystemEntries(macOS).Select(Path.GetFileName).Order()));

        var resources = Path.Combine(app, "Contents", "Resources");
        Assert.True(File.Exists(Path.Combine(resources, "game", "credits.txt")));
        Assert.True(File.Exists(Path.Combine(resources, "game", "media", "engine", "engine.wav")));
        Assert.Empty(Directory.GetFiles(Path.Combine(resources, "game"), "*.bb", SearchOption.AllDirectories));
        Assert.Equal("Bolt3D: Apache-2.0\n", File.ReadAllText(Path.Combine(resources, "LICENSES.txt")));
        Assert.True(MacPackager.IsOurs(app));
        var icns = File.ReadAllBytes(Path.Combine(resources, "icon.icns"));
        Assert.Equal("icns"u8.ToArray(), icns[..4]);
        Assert.True(icns.Length > 10_000);

        var plist = MacPackagerTests.Plist(Path.Combine(app, "Contents", "Info.plist"));
        Assert.Equal("bolt3d.cargo-hill", plist.GetProperty("CFBundleIdentifier").GetString());
        Assert.Equal("Cargo Hill", plist.GetProperty("CFBundleName").GetString());
        Assert.Equal("Cargo Hill", plist.GetProperty("CFBundleExecutable").GetString());
        Assert.Equal("1.0", plist.GetProperty("CFBundleShortVersionString").GetString());
        Assert.Equal("icon", plist.GetProperty("CFBundleIconFile").GetString());
        Assert.Equal("APPL", plist.GetProperty("CFBundlePackageType").GetString());
        Assert.True(plist.GetProperty("NSHighResolutionCapable").GetBoolean());
        output.WriteLine("LSMinimumSystemVersion " + plist.GetProperty("LSMinimumSystemVersion").GetString());

        await Tool.RunAsync("codesign", ["--verify", "--strict", "--deep", "--verbose=2", app], "verify", CancellationToken.None);
        var details = await Tool.RunAsync("codesign", ["-dv", app], "codesign -dv", CancellationToken.None);
        Assert.Contains("Signature=adhoc", details);
        Assert.Contains("Identifier=bolt3d.cargo-hill", details);
        Assert.Contains(MacPackager.UnsignedNote, built.Log);
    }

    [MacTheory, MemberData(nameof(Kinds))]
    public async Task The_app_runs_the_self_test_as_bolt_run_does(ExportKind kind)
    {
        var built = await apps.Get(kind);
        var expected = await Reference.Value;
        var ran = await Run(Path.Combine(built.App, "Contents", "MacOS", "Cargo Hill"), ["autotest"],
            new() { ["BOLT_MUTE"] = "1", ["BOLT_WINDOWED"] = "1" });
        output.WriteLine($"bolt run --release: {expected.Total.TotalSeconds:0.00} s, first line at {expected.FirstLine.TotalSeconds:0.00} s");
        output.WriteLine($"{kind}: {ran.Total.TotalSeconds:0.00} s, first line at {ran.FirstLine.TotalSeconds:0.00} s");
        output.WriteLine(ran.Output);
        Assert.Equal(0, ran.ExitCode);
        Assert.Contains("autotest done: 8 of 8 delivered", ran.Output);
        Assert.Equal(expected.Output, ran.Output);
    }

    /// <summary>The app signed again under the hardened runtime (ad hoc, as <c>--sign -</c>), as <c>--sign</c> does with
    /// the maker's certificate: it still starts (with .NET inside, through the JIT entitlement).</summary>
    [MacTheory, MemberData(nameof(Kinds))]
    public async Task Under_the_hardened_runtime_the_app_still_starts(ExportKind kind)
    {
        var built = await apps.Get(kind);
        var copy = Path.Combine(apps.Root, "hardened-" + kind, "Cargo Hill.app");
        Directory.CreateDirectory(Path.GetDirectoryName(copy)!);
        await Tool.RunAsync("ditto", [built.App, copy], "ditto", CancellationToken.None);
        await MacPackager.SignAsync(copy, "Cargo Hill", kind, "-", apps.Root, CancellationToken.None);
        var details = await Tool.RunAsync("codesign", ["-dv", copy], "codesign -dv", CancellationToken.None);
        Assert.Contains("runtime", details);
        var ran = await Run(Path.Combine(copy, "Contents", "MacOS", "Cargo Hill"), ["autotest", "quick", "level", "1"],
            new() { ["BOLT_MUTE"] = "1", ["BOLT_WINDOWED"] = "1" });
        Assert.Equal(0, ran.ExitCode);
        Assert.Contains("level 1 opened", ran.Output);
    }

    /// <summary>With an identity from the keychain in BOLT_TEST_SIGN_IDENTITY (codesign may ask to use the key), the app is
    /// signed with it; skipped otherwise.</summary>
    [MacFact]
    public async Task With_the_makers_identity_the_app_is_signed_with_it()
    {
        if (Environment.GetEnvironmentVariable("BOLT_TEST_SIGN_IDENTITY") is not { Length: > 0 } identity) return;
        var built = await apps.Get(ExportKind.Native);
        var copy = Path.Combine(apps.Root, "signed", "Cargo Hill.app");
        Directory.CreateDirectory(Path.GetDirectoryName(copy)!);
        await Tool.RunAsync("ditto", [built.App, copy], "ditto", CancellationToken.None);
        await MacPackager.SignAsync(copy, "Cargo Hill", ExportKind.Native, identity, apps.Root, CancellationToken.None);
        var details = await Tool.RunAsync("codesign", ["-dv", copy], "codesign -dv", CancellationToken.None);
        Assert.Contains("Authority=", details);
    }

    // ----- running -----

    static readonly Lazy<Task<Ran>> Reference = new(() => Run(Tool.Dotnet(),
        [BoltCli(), "run", Path.Combine(CargoHillApps.GameFolder, "main.bb"), "--release", "--mute", "--windowed", "--no-wait", "--", "autotest"], []));

    /// <summary>The bolt command built beside this test project (the project references it).</summary>
    static string BoltCli()
    {
        var configuration = AppContext.BaseDirectory.Contains($"{Path.DirectorySeparatorChar}Release{Path.DirectorySeparatorChar}", StringComparison.Ordinal) ? "Release" : "Debug";
        return Path.Combine(Repo.Root, "tools", "Bolt.Cli", "bin", configuration, "net10.0", "Bolt.Cli.dll");
    }

    sealed record Ran(int ExitCode, string Output, TimeSpan FirstLine, TimeSpan Total);

    static async Task<Ran> Run(string file, string[] arguments, Dictionary<string, string> environment)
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
        process.ErrorDataReceived += (_, _) => { };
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
        lock (lines) return new Ran(process.ExitCode, string.Join("\n", lines), first ?? clock.Elapsed, clock.Elapsed);
    }

    static long Size(string folder) => Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories).Sum(f => new FileInfo(f).Length);
}

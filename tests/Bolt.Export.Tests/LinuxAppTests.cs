using Bolt.Export.Packaging;
using Bolt.Export.Packaging.Linux;
using Xunit.Abstractions;

namespace Bolt.Export.Tests;

/// <summary>Cargo Hill exported on Linux in both kinds, for real (minutes: the apps are built once and shared by the
/// class): the folder's layout, and the self-test run as <c>bolt run --release</c> runs it. Native apps need a C compiler
/// (clang or gcc) and the zlib development files. Marked <c>[Trait("Category", "Slow")]</c> like the Mac's and Windows'.</summary>
[Trait("Category", "Slow")]
[System.Runtime.Versioning.UnsupportedOSPlatform("windows")]
public sealed class LinuxAppTests(CargoHillApps apps, ITestOutputHelper output) : IClassFixture<CargoHillApps>
{
    public static TheoryData<AppKind> Kinds => new() { AppKind.Native, AppKind.DotnetInside };

    [LinuxTheory, MemberData(nameof(Kinds))]
    public async Task The_app_has_its_layout_icon_and_desktop_file(AppKind kind)
    {
        var built = await apps.Get(kind);
        var app = built.App;
        output.WriteLine($"{kind}: built in {built.Time.TotalSeconds:0} s; {MacAppTests.Size(app) / 1e6:0.0} MB, of which media {MacAppTests.Size(Path.Combine(app, "game")) / 1e6:0.0} MB");
        output.WriteLine("files: " + string.Join(", ", Directory.GetFileSystemEntries(app).Select(Path.GetFileName).Order()));
        Assert.Equal("Cargo Hill", Path.GetFileName(app));
        var program = Path.Combine(app, "cargo-hill");
        Assert.True(File.Exists(program));
        Assert.True(File.GetUnixFileMode(program).HasFlag(UnixFileMode.UserExecute));
        Assert.True(File.Exists(Path.Combine(app, "libglfw.so.3")));
        Assert.True(File.Exists(Path.Combine(app, "libopenal.so")));   // a file of its own, replaceable
        Assert.False(File.Exists(Path.Combine(app, "Game")));
        Assert.Empty(Directory.GetFiles(app, "*.dbg", SearchOption.AllDirectories));
        Assert.Empty(Directory.GetFiles(app, "*.pdb", SearchOption.AllDirectories));
        Assert.Empty(Directory.GetFiles(app, "*.so").Select(Path.GetFileName).Except(["libglfw.so.3", "libopenal.so"]));
        Assert.Single(Directory.GetFileSystemEntries(Path.GetDirectoryName(app)!));   // no staging folder left beside it

        var code = File.ReadAllBytes(program);
        Assert.Equal("\u007fELF"u8.ToArray(), code[..4]);
        // Not plain /tmp: the .NET runtime carries "/tmp/coredump.%p" itself; the export's own work folder is what must not leak.
        foreach (var path in new[] { Repo.Root, Path.Combine(Path.GetTempPath(), "bolt-export-"), Environment.GetFolderPath(Environment.SpecialFolder.UserProfile) })
            Assert.True(code.AsSpan().IndexOf(System.Text.Encoding.UTF8.GetBytes(path)) < 0, $"{path} is in the program");

        Assert.True(File.Exists(Path.Combine(app, "cargo-hill.png")));
        var desktop = File.ReadAllText(Path.Combine(app, "cargo-hill.desktop"));
        Assert.Contains("\nName=Cargo Hill\n", desktop);
        Assert.Contains("exec ./cargo-hill", desktop);
        Assert.True(File.Exists(Path.Combine(app, "game", "credits.txt")));
        Assert.True(File.Exists(Path.Combine(app, "game", "media", "engine", "engine.wav")));
        Assert.Empty(Directory.GetFiles(Path.Combine(app, "game"), "*.bb", SearchOption.AllDirectories));
        Assert.Contains("Apache License", File.ReadAllText(Path.Combine(app, "LICENSES.txt")));
        Assert.True(LinuxPackager.IsOurs(app));
        Assert.Contains(kind == AppKind.Native ? "native, linux-" : ".NET inside, linux-", File.ReadAllText(Path.Combine(app, LinuxPackager.MarkerName)));
    }

    /// <summary>The app run from another folder than its own, as the desktop file or a shortcut may start it: it finds its
    /// media beside its program and prints what <c>bolt run --release</c> prints. Needs a display (a desktop, or Xvfb).</summary>
    [LinuxTheory, MemberData(nameof(Kinds))]
    public async Task The_app_runs_the_self_test_as_bolt_run_does(AppKind kind)
    {
        var built = await apps.Get(kind);
        var expected = await MacAppTests.Reference.Value;
        var ran = await MacAppTests.Run(Path.Combine(built.App, "cargo-hill"), ["autotest"],
            new() { ["BOLT_MUTE"] = "1", ["BOLT_WINDOWED"] = "1", ["BOLT_SAVES"] = Path.Combine(apps.Root, "saves-" + kind) });
        output.WriteLine($"bolt run --release: {expected.Total.TotalSeconds:0.00} s; {kind}: {ran.Total.TotalSeconds:0.00} s");
        output.WriteLine(ran.Output);
        Assert.Equal(0, ran.ExitCode);
        Assert.Contains("autotest done: 8 of 8 delivered", ran.Output);
        Assert.Equal(expected.Output, ran.Output);
    }

    /// <summary>Started with no display server at all (as over SSH), the app says so plainly and ends with 69, as
    /// <c>bolt run</c> does, instead of an internal error; it writes no <c>last-error.txt</c>.</summary>
    [LinuxTheory, MemberData(nameof(Kinds))]
    public async Task The_app_without_a_display_says_so_and_exits_69(AppKind kind)
    {
        var built = await apps.Get(kind);
        var saves = Path.Combine(apps.Root, "saves-nodisplay-" + kind);
        var start = new System.Diagnostics.ProcessStartInfo(Path.Combine(built.App, "cargo-hill"))
        {
            RedirectStandardOutput = true, RedirectStandardError = true, RedirectStandardInput = true, UseShellExecute = false,
        };
        start.ArgumentList.Add("autotest");
        foreach (var name in new[] { "DISPLAY", "WAYLAND_DISPLAY", "XDG_RUNTIME_DIR" }) start.Environment.Remove(name);
        start.Environment["BOLT_MUTE"] = "1";
        start.Environment["BOLT_SAVES"] = saves;
        using var process = System.Diagnostics.Process.Start(start)!;
        process.StandardInput.Close();
        var errors = process.StandardError.ReadToEndAsync();
        _ = process.StandardOutput.ReadToEndAsync();
        using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(1));
        await process.WaitForExitAsync(timeout.Token);
        output.WriteLine(await errors);
        Assert.Equal(69, process.ExitCode);
        // libwayland may write its own line first ("error: XDG_RUNTIME_DIR is invalid or not set in the environment.").
        Assert.Contains((await errors).Split('\n'), line => line.StartsWith("Bolt: no display to open a window on.", StringComparison.Ordinal));
        Assert.DoesNotContain("internal error", await errors);
        Assert.False(File.Exists(Path.Combine(saves, "last-error.txt")));
    }
}

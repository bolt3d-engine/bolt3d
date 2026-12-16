using System.Buffers.Binary;
using System.Diagnostics;
using Bolt.Export.Packaging;
using Bolt.Export.Packaging.Windows;
using Xunit.Abstractions;

namespace Bolt.Export.Tests;

/// <summary>Cargo Hill exported both ways through <c>bolt export</c> on Windows (<see cref="CargoHillApps"/>), each once for
/// the class: the folder's layout, the executable's version information, icon and subsystem, and the self-test run as
/// <c>bolt run --release</c> runs it. Native apps need Visual Studio's C++ tools. Marked <c>[Trait("Category", "Slow")]</c>
/// as <see cref="MacAppTests"/> is.</summary>
[Trait("Category", "Slow")]
public sealed class WindowsAppTests(CargoHillApps apps, ITestOutputHelper output) : IClassFixture<CargoHillApps>
{
    public static TheoryData<AppKind> Kinds => new() { AppKind.Native, AppKind.DotnetInside };

    [WindowsTheory, MemberData(nameof(Kinds))]
    public async Task The_app_has_its_layout_version_icon_and_no_console(AppKind kind)
    {
        var built = await apps.Get(kind);
        var app = built.App;
        output.WriteLine($"{kind}: built in {built.Time.TotalSeconds:0} s; {MacAppTests.Size(app) / 1e6:0.0} MB, of which media {MacAppTests.Size(Path.Combine(app, "game")) / 1e6:0.0} MB");
        output.WriteLine("files: " + string.Join(", ", Directory.GetFileSystemEntries(app).Select(Path.GetFileName).Order()));
        Assert.Equal("Cargo Hill", Path.GetFileName(app));
        var executable = Path.Combine(app, "Cargo Hill.exe");
        Assert.True(File.Exists(executable));
        Assert.True(File.Exists(Path.Combine(app, "glfw3.dll")));
        Assert.True(File.Exists(Path.Combine(app, "soft_oal.dll")));   // a file of its own, replaceable
        Assert.Empty(Directory.GetFiles(app, "*.pdb", SearchOption.AllDirectories));
        Assert.False(File.Exists(Path.Combine(app, "Game.exe")));
        Assert.Empty(Directory.GetFiles(app, "*.dll").Select(Path.GetFileName).Except(["glfw3.dll", "soft_oal.dll"]));
        Assert.Empty(Directory.GetDirectories(app, ".bolt-export-*"));
        Assert.Single(Directory.GetFileSystemEntries(Path.GetDirectoryName(app)!));   // no staging folder left beside it

        var code = File.ReadAllBytes(executable);
        Assert.Equal(2, Subsystem(code));   // a Windows program: no console window opens beside the game
        var version = FileVersionInfo.GetVersionInfo(executable);
        Assert.Equal("Cargo Hill", version.ProductName);
        Assert.Equal("Cargo Hill", version.FileDescription);
        Assert.Equal("1.0", version.ProductVersion?.Split('+')[0]);
        Assert.Equal("Cargo Hill", version.CompanyName);
        Assert.Equal("Copyright © Cargo Hill", version.LegalCopyright);
        Assert.Equal("Cargo Hill.dll", version.OriginalFilename);
        // The icon is in the executable (Bolt's: export.json names none), its largest picture byte for byte.
        var icon = WindowsIcon.Make(File.ReadAllBytes(DefaultIcon()));
        Assert.True(code.AsSpan().IndexOf(Largest(icon)) >= 0, "the icon is not in the executable");

        // No path of the maker's computer in the code.
        foreach (var path in new[] { Repo.Root, Path.GetTempPath().TrimEnd('\\'), Environment.GetFolderPath(Environment.SpecialFolder.UserProfile) })
            foreach (var encoding in new System.Text.Encoding[] { System.Text.Encoding.UTF8, System.Text.Encoding.Unicode })
                Assert.True(code.AsSpan().IndexOf(encoding.GetBytes(path)) < 0, $"{path} is in the executable");

        Assert.True(File.Exists(Path.Combine(app, "game", "credits.txt")));
        Assert.True(File.Exists(Path.Combine(app, "game", "media", "engine", "engine.wav")));
        Assert.Empty(Directory.GetFiles(Path.Combine(app, "game"), "*.bb", SearchOption.AllDirectories));
        Assert.False(File.Exists(Path.Combine(app, "game", "settings.cfg")));   // export.json leaves it out
        Assert.Contains("Apache License", File.ReadAllText(Path.Combine(app, "LICENSES.txt")));
        Assert.True(WindowsPackager.IsOurs(app));
        Assert.Contains(kind == AppKind.Native ? "native, win-" : ".NET inside, win-", File.ReadAllText(Path.Combine(app, WindowsPackager.MarkerName)));
        Assert.Contains("Not signed: Windows may show a SmartScreen warning", built.Stdout);
    }

    /// <summary>The app run from another folder than its own (the test's), as a shortcut may start it: it finds its media
    /// beside its executable and prints what <c>bolt run --release</c> prints.</summary>
    [WindowsTheory, MemberData(nameof(Kinds))]
    public async Task The_app_runs_the_self_test_as_bolt_run_does(AppKind kind)
    {
        var built = await apps.Get(kind);
        var expected = await MacAppTests.Reference.Value;
        var ran = await MacAppTests.Run(Path.Combine(built.App, "Cargo Hill.exe"), ["autotest"],
            new() { ["BOLT_MUTE"] = "1", ["BOLT_WINDOWED"] = "1", ["BOLT_SAVES"] = Path.Combine(apps.Root, "saves-" + kind) });
        output.WriteLine($"bolt run --release: {expected.Total.TotalSeconds:0.00} s, first line at {expected.FirstLine.TotalSeconds:0.00} s");
        output.WriteLine($"{kind}: {ran.Total.TotalSeconds:0.00} s, first line at {ran.FirstLine.TotalSeconds:0.00} s");
        output.WriteLine(ran.Output);
        Assert.Equal(0, ran.ExitCode);
        Assert.Contains("autotest done: 8 of 8 delivered", ran.Output);
        Assert.Equal(expected.Output, ran.Output);
    }

    /// <summary>The subsystem in a PE file's optional header: 2 for a Windows program, 3 for a console one.</summary>
    static int Subsystem(byte[] pe)
    {
        var header = BinaryPrimitives.ReadInt32LittleEndian(pe.AsSpan(0x3C));
        Assert.Equal("PE\0\0"u8.ToArray(), pe[header..(header + 4)]);
        return BinaryPrimitives.ReadUInt16LittleEndian(pe.AsSpan(header + 24 + 68));
    }

    /// <summary>The bytes of the last (256 pixel) picture of an icon file.</summary>
    static byte[] Largest(byte[] ico)
    {
        var count = BinaryPrimitives.ReadUInt16LittleEndian(ico.AsSpan(4));
        var entry = ico.AsSpan(6 + 16 * (count - 1), 16);
        var length = (int)BinaryPrimitives.ReadUInt32LittleEndian(entry[8..]);
        var offset = (int)BinaryPrimitives.ReadUInt32LittleEndian(entry[12..]);
        return ico[offset..(offset + length)];
    }

    /// <summary>Bolt's own icon, which an app without one of its own gets.</summary>
    static string DefaultIcon() => Path.Combine(Repo.Root, "tools", "Bolt.Ide", "Assets", "bolt3d.png");
}

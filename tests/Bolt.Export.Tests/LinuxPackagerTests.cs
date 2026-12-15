using Bolt.Export.Packaging;
using Bolt.Export.Packaging.Linux;
using Bolt.Export.Tools;

namespace Bolt.Export.Tests;

/// <summary>A fact that runs only on Linux.</summary>
public sealed class LinuxFactAttribute : FactAttribute
{
    public LinuxFactAttribute() { if (!OperatingSystem.IsLinux()) Skip = "needs Linux"; }
}

/// <summary>A theory that runs only on Linux.</summary>
public sealed class LinuxTheoryAttribute : TheoryAttribute
{
    public LinuxTheoryAttribute() { if (!OperatingSystem.IsLinux()) Skip = "needs Linux"; }
}

/// <summary>The Linux packager's own parts, and replacing a result, with a stand-in for <c>dotnet publish</c> (a shell
/// script that puts a small program where the publish would): seconds, not minutes. The real builds are in
/// <see cref="LinuxAppTests"/>.</summary>
[System.Runtime.Versioning.UnsupportedOSPlatform("windows")]
public sealed class LinuxPackagerTests : IDisposable
{
    readonly string root = Directory.CreateTempSubdirectory("bolt-linux-").FullName;

    public void Dispose()
    {
        try { Directory.Delete(root, recursive: true); } catch (IOException) { }
    }

    static readonly ExportSettings Settings = new() { Id = "cargo-hill", Name = "Cargo Hill", Version = "1.2" };

    [Fact] public void Names_Linux_takes()
    {
        Assert.Equal("Cargo Hill", LinuxPackager.FolderName("Cargo Hill"));
        Assert.Equal("A-B: C?D*", LinuxPackager.FolderName(" ..A/B: C?D* "));
        Assert.Equal("Café", LinuxPackager.FolderName("Café"));
        Assert.Equal("Game", LinuxPackager.FolderName(" .. "));
        Assert.Equal("cargo-hill", LinuxPackager.ProgramName("Cargo Hill"));
        Assert.Equal("cafe-2", LinuxPackager.ProgramName("Café 2"));
    }

    [Fact] public void Runtime_identifiers()
    {
        Assert.Equal("linux-x64", LinuxPackager.RuntimeIdentifier("x64"));
        Assert.Equal("linux-arm64", LinuxPackager.RuntimeIdentifier("ARM64"));
        Assert.StartsWith("linux-", LinuxPackager.RuntimeIdentifier(null));
        Assert.Equal(ExportException.Usage, Assert.Throws<ExportException>(() => LinuxPackager.RuntimeIdentifier("ppc")).ExitCode);
    }

    [Fact] public void The_desktop_file_starts_the_program_beside_it()
    {
        var entry = LinuxPackager.DesktopEntry(Settings with { Name = "Fish\\Chips\nTwo" }, "fish-chips-two");
        Assert.StartsWith("[Desktop Entry]\n", entry);
        Assert.Contains("\nType=Application\n", entry);
        Assert.Contains("\nName=Fish\\\\Chips\\nTwo\n", entry);
        Assert.Contains("\nExec=sh -c 'cd \"$(dirname \"$1\")\" && exec ./fish-chips-two' sh %k\n", entry);
        Assert.Contains("\nIcon=fish-chips-two\n", entry);
        Assert.Contains("\nCategories=Game;\n", entry);
        Assert.DoesNotContain("\r", entry);
    }

    [Fact] public void The_marker_says_what_made_the_app() =>
        Assert.StartsWith("Made by Bolt3D's export (bolt export): Cargo Hill 1.2, native, linux-x64.\n",
            LinuxPackager.Marker(Settings, AppKind.Native, "linux-x64"));

    [Fact] public void Native_apps_take_clang_or_gcc_and_need_zlib()
    {
        Assert.True(ExportTools.LinuxCompilerFound((program, _) => program == "clang" ? "clang 19" : null));
        Assert.True(ExportTools.LinuxCompilerFound((program, _) => program == "gcc" ? "gcc 16" : null));
        Assert.False(ExportTools.LinuxCompilerFound((_, _) => null));
        Assert.True(ExportTools.LinuxZlibFound(path => path == "/usr/include/zlib.h"));
        Assert.False(ExportTools.LinuxZlibFound(_ => false));
    }

    [Fact] public void Paths_reach_MSBuild_escaped() =>
        Assert.Equal("/home/o%27brien/out/pub",
            AppPublish.PublishArguments("Game.csproj", AppKind.Native, "linux-x64", "/home/o'brien/out/pub", root) is var a ? a[a.IndexOf("-o") + 1] : "");

    // ----- replacing, with a stand-in for dotnet publish -----

    /// <summary>A "dotnet" that, for <c>publish</c>, puts a small shell program at <c>-o</c>'s Game with a symbols file and
    /// a library beside it, or fails as a compile error does.</summary>
    string FakeDotnet(bool fails)
    {
        var script = Path.Combine(root, fails ? "dotnet-fails" : "dotnet-ok");
        File.WriteAllText(script, fails
            ? "#!/bin/sh\necho 'Game.cs(1,1): error CS1002: ; expected'\nexit 1\n"
            : "#!/bin/sh\nwhile [ $# -gt 0 ]; do [ \"$1\" = -o ] && out=\"$2\"; shift; done\n" +
              "out=$(printf '%s' \"$out\" | sed \"s/%27/'/g\")\nmkdir -p \"$out\"\nprintf '#!/bin/sh\\necho hello\\n' > \"$out/Game\"\n" +
              "echo dbg > \"$out/Game.dbg\"\necho lib > \"$out/libglfw.so.3\"\n");
        File.SetUnixFileMode(script, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        return script;
    }

    ExportProject Project(string dotnet = "dotnet")
    {
        var folder = Path.Combine(root, "project");
        Directory.CreateDirectory(Path.Combine(folder, "game", "media"));
        File.WriteAllText(Path.Combine(folder, "Game.csproj"), "<Project />");
        File.WriteAllText(Path.Combine(folder, "game", "media", "level.txt"), "1");
        File.WriteAllText(Path.Combine(folder, "LICENSES.txt"), "licences");
        File.WriteAllBytes(Path.Combine(folder, "icon.png"), [137, 80, 78, 71]);
        return new ExportProject
        {
            Folder = folder, Settings = Settings, Dotnet = dotnet, SdkVersion = "10.0.300",
            PackagesFolder = Path.Combine(root, "packages"), Environment = new Dictionary<string, string>(),
        };
    }

    ExportRequest Request(string outFolder = "out") => new() { Kind = AppKind.Native, Processor = "x64", OutputFolder = Path.Combine(root, outFolder) };

    Task<string> Package(string dotnet, string outFolder = "out") =>
        new LinuxPackager().PackageAsync(Project(dotnet), Request(outFolder), new Progress<string>(), CancellationToken.None);

    [LinuxFact] public void This_system_has_the_Linux_packager() =>
        Assert.IsType<LinuxPackager>(AppPackagers.ForThisSystem());

    [LinuxFact] public async Task A_new_app_has_its_parts()
    {
        var app = await Package(FakeDotnet(fails: false), "out d'été");
        Assert.Equal(Path.Combine(root, "out d'été", "linux-x64", "Cargo Hill"), app);
        var program = Path.Combine(app, "cargo-hill");
        Assert.True(File.Exists(program));
        Assert.True(File.GetUnixFileMode(program).HasFlag(UnixFileMode.UserExecute));
        Assert.False(File.Exists(Path.Combine(app, "Game")));
        Assert.False(File.Exists(Path.Combine(app, "Game.dbg")));
        Assert.True(File.Exists(Path.Combine(app, "libglfw.so.3")));
        Assert.Equal("1", File.ReadAllText(Path.Combine(app, "game", "media", "level.txt")));
        Assert.Equal("licences", File.ReadAllText(Path.Combine(app, "LICENSES.txt")));
        Assert.True(File.Exists(Path.Combine(app, "cargo-hill.png")));
        Assert.Contains("exec ./cargo-hill", File.ReadAllText(Path.Combine(app, "cargo-hill.desktop")));
        Assert.True(LinuxPackager.IsOurs(app));
        Assert.Single(Directory.GetFileSystemEntries(Path.GetDirectoryName(app)!));   // no staging folder left
    }

    [LinuxFact] public async Task A_failed_build_keeps_the_old_app_and_leaves_no_new_folder()
    {
        var app = await Package(FakeDotnet(fails: false));
        File.WriteAllText(Path.Combine(app, "old.txt"), "old");
        await Assert.ThrowsAsync<ExportException>(() => Package(FakeDotnet(fails: true)));
        Assert.Equal("old", File.ReadAllText(Path.Combine(app, "old.txt")));

        await Assert.ThrowsAsync<ExportException>(() => Package(FakeDotnet(fails: true), "fresh"));
        Assert.False(Directory.Exists(Path.Combine(root, "fresh", "linux-x64")));
    }

    [LinuxFact] public async Task A_folder_Bolt_did_not_make_is_never_replaced()
    {
        var theirs = Path.Combine(root, "out", "linux-x64", "Cargo Hill");
        Directory.CreateDirectory(theirs);
        File.WriteAllText(Path.Combine(theirs, "mine.txt"), "mine");
        var refused = await Assert.ThrowsAsync<ExportException>(() => Package(FakeDotnet(fails: false)));
        Assert.Contains("was not made by Bolt", refused.Message);
        Assert.Equal("mine", File.ReadAllText(Path.Combine(theirs, "mine.txt")));
    }
}

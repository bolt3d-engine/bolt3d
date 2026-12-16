using System.Buffers.Binary;
using Bolt.Export.Packaging;
using Bolt.Export.Packaging.Windows;

namespace Bolt.Export.Tests;

/// <summary>A fact that runs only on Windows.</summary>
public sealed class WindowsFactAttribute : FactAttribute
{
    public WindowsFactAttribute() { if (!OperatingSystem.IsWindows()) Skip = "needs Windows"; }
}

/// <summary>The Windows packager's own parts, and replacing a result, with a stand-in for <c>dotnet publish</c> (a batch
/// file that puts a small executable where the publish would): seconds, not minutes. The real builds are in
/// <see cref="WindowsAppTests"/>.</summary>
public sealed class WindowsPackagerTests : IDisposable
{
    readonly string root = Directory.CreateTempSubdirectory("bolt-win-").FullName;

    public void Dispose()
    {
        try { Directory.Delete(root, recursive: true); } catch (IOException) { }
    }

    static readonly ExportSettings Settings = new() { Id = "cargo-hill", Name = "Cargo Hill", Version = "1.2" };

    [Theory]
    [InlineData("Cargo Hill", "Cargo Hill")]
    [InlineData("Game v2.1_b", "Game v2.1_b")]
    [InlineData("Bob's Game", "Game")]
    [InlineData("A, B; C=D", "Game")]
    [InlineData("What? Why", "What- Why")]
    public void The_assembly_is_named_like_the_executable_when_that_is_safe(string name, string expected)
    {
        Assert.Equal(expected, WindowsPackager.AssemblyName(name));
        var arguments = WindowsPackager.PublishArguments("Game.csproj", AppKind.Native, "win-x64", "pub", "root", null, WindowsPackager.AssemblyName(name));
        Assert.Equal(expected != "Game", arguments.Any(a => a.StartsWith("-p:AssemblyName=", StringComparison.Ordinal)));
    }

    [Fact] public void Names_Windows_takes()
    {
        Assert.Equal("Cargo Hill", WindowsPackager.FileName("Cargo Hill"));
        Assert.Equal("A-B- C-D-", WindowsPackager.FileName(" ..A/B: C?D* "));
        Assert.Equal("Fish -Chips-", WindowsPackager.FileName("Fish <Chips>"));
        Assert.Equal("Last", WindowsPackager.FileName("Last... "));
        Assert.Equal("Game", WindowsPackager.FileName("..."));
        Assert.Equal("con-game", WindowsPackager.FileName("con"));
        Assert.Equal("Aux-game.v2", WindowsPackager.FileName("Aux.v2"));
        Assert.Equal("Console", WindowsPackager.FileName("Console"));
        Assert.Equal("Café", WindowsPackager.FileName("Café"));
    }

    [Fact] public void Runtime_identifiers()
    {
        Assert.Equal("win-x64", WindowsPackager.RuntimeIdentifier("x64"));
        Assert.Equal("win-arm64", WindowsPackager.RuntimeIdentifier("ARM64"));
        Assert.StartsWith("win-", WindowsPackager.RuntimeIdentifier(null));
        Assert.Equal(ExportException.Usage, Assert.Throws<ExportException>(() => WindowsPackager.RuntimeIdentifier("ppc")).ExitCode);
    }

    [Fact] public void Publish_settings_are_a_Windows_program_with_the_icon()
    {
        var native = WindowsPackager.PublishArguments("Game.csproj", AppKind.Native, "win-x64", "pub", root, @"C:\x\icon.ico");
        Assert.Contains("-p:PublishAot=true", native);
        Assert.Contains("-p:OutputType=WinExe", native);
        Assert.Contains(@"-p:ApplicationIcon=C:\x\icon.ico", native);
        Assert.Equal("win-x64", native[native.IndexOf("-r") + 1]);

        var inside = WindowsPackager.PublishArguments("Game.csproj", AppKind.DotnetInside, "win-arm64", "pub", root, null);
        Assert.Contains("-p:PublishSingleFile=true", inside);
        Assert.Contains("-p:OutputType=WinExe", inside);
        Assert.DoesNotContain(inside, a => a.StartsWith("-p:ApplicationIcon", StringComparison.Ordinal));
    }

    [Fact] public void Paths_reach_MSBuild_escaped_so_an_apostrophe_cannot_break_the_publish()
    {
        Assert.Equal(@"C:\Jeux d%27été\50%25 off%3B %24x %40y", AppPublish.MsBuildEscape(@"C:\Jeux d'été\50% off; $x @y"));
        var arguments = WindowsPackager.PublishArguments("Game.csproj", AppKind.DotnetInside, "win-x64", @"C:\Jeux d'été\pub", root, @"C:\O'Brien\icon.ico");
        Assert.Equal(@"C:\Jeux d%27été\pub", arguments[arguments.IndexOf("-o") + 1]);
        Assert.Contains(@"-p:ApplicationIcon=C:\O%27Brien\icon.ico", arguments);
    }

    [Fact] public void A_failed_export_removes_the_system_folder_only_if_it_made_it_and_it_is_empty()
    {
        var made = Path.Combine(root, "made");
        Directory.CreateDirectory(made);
        AppPublish.RemoveIfMadeAndEmpty(made, made: true);
        Assert.False(Directory.Exists(made));

        var there = Path.Combine(root, "there");
        Directory.CreateDirectory(there);
        AppPublish.RemoveIfMadeAndEmpty(there, made: false);
        Assert.True(Directory.Exists(there));

        var full = Path.Combine(root, "full");
        Directory.CreateDirectory(Path.Combine(full, "Old Game"));
        AppPublish.RemoveIfMadeAndEmpty(full, made: true);
        Assert.True(Directory.Exists(Path.Combine(full, "Old Game")));
    }

    [Fact] public void The_marker_says_what_made_the_app() =>
        Assert.StartsWith("Made by Bolt3D's export (bolt export): Cargo Hill 1.2, native, win-x64.\r\n",
            WindowsPackager.Marker(Settings, AppKind.Native, "win-x64"));

    [WindowsFact] public void The_build_finds_vswhere_on_its_path()
    {
        var installer = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Microsoft Visual Studio", "Installer");
        var environment = WindowsPackager.BuildEnvironment(Project());
        Assert.Equal("0", environment["DOTNET_CLI_USE_MSBUILD_SERVER"]);
        if (Directory.Exists(installer)) Assert.StartsWith(installer + ";", environment["PATH"]);
        else Assert.False(environment.ContainsKey("PATH"));
    }

    // ----- the icon -----

    static byte[] Png(string name) => File.ReadAllBytes(Path.Combine(Repo.Root, "samples", "blitz", "games", "cargo-hill", "media", "physics-assets", name));

    [Fact] public void The_icon_has_every_size_as_a_32_bit_bitmap()
    {
        var ico = WindowsIcon.Make(Png("crate.png"));
        Assert.Equal(0, BinaryPrimitives.ReadUInt16LittleEndian(ico));
        Assert.Equal(1, BinaryPrimitives.ReadUInt16LittleEndian(ico.AsSpan(2)));
        var count = BinaryPrimitives.ReadUInt16LittleEndian(ico.AsSpan(4));
        Assert.Equal(WindowsIcon.Sizes.Length, count);
        for (var i = 0; i < count; i++)
        {
            var entry = ico.AsSpan(6 + 16 * i, 16);
            var size = entry[0] == 0 ? 256 : entry[0];
            Assert.Equal(WindowsIcon.Sizes[i], size);
            Assert.Equal(32, BinaryPrimitives.ReadUInt16LittleEndian(entry[6..]));
            var length = (int)BinaryPrimitives.ReadUInt32LittleEndian(entry[8..]);
            var offset = (int)BinaryPrimitives.ReadUInt32LittleEndian(entry[12..]);
            Assert.True(offset + length <= ico.Length);
            var bitmap = ico.AsSpan(offset, length);
            Assert.Equal(40u, BinaryPrimitives.ReadUInt32LittleEndian(bitmap));
            Assert.Equal(size, BinaryPrimitives.ReadInt32LittleEndian(bitmap[4..]));
            Assert.Equal(size * 2, BinaryPrimitives.ReadInt32LittleEndian(bitmap[8..]));
            Assert.Equal(40 + size * size * 4 + (size + 31) / 32 * 4 * size, length);
        }
    }

    [Fact] public void Scaling_averages_by_alpha_and_keeps_transparent_edges_clean()
    {
        // 2x2: one opaque red pixel, three transparent white ones; at 1x1 the colour is red, a quarter opaque.
        byte[] picture = [255, 0, 0, 255, 255, 255, 255, 0, 255, 255, 255, 0, 255, 255, 255, 0];
        Assert.Equal(new byte[] { 255, 0, 0, 64 }, WindowsIcon.Scale(picture, 2, 1));
        // At the same size the picture stays, but a fully transparent pixel has no colour.
        Assert.Equal(new byte[] { 255, 0, 0, 255, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 }, WindowsIcon.Scale(picture, 2, 2));
        // Larger: pixels repeated.
        Assert.Equal(new byte[] { 255, 0, 0, 255, 255, 0, 0, 255 }, WindowsIcon.Scale(picture, 2, 4)[..8]);
    }

    [Fact] public void A_picture_that_is_not_a_PNG_is_refused() =>
        Assert.ThrowsAny<Exception>(() => WindowsIcon.Make("not a picture"u8.ToArray()));

    // ----- replacing, with a stand-in for dotnet publish -----

    /// <summary>A "dotnet" that, for <c>publish</c>, puts a copy of Windows' whoami.exe at <c>-o</c>'s Game.exe (or the assembly name given) with a
    /// symbols file and a library beside it, or fails as a compile error does.</summary>
    string FakeDotnet(bool fails)
    {
        var script = Path.Combine(root, fails ? "dotnet-fails.cmd" : "dotnet-ok.cmd");
        File.WriteAllText(script, fails
            ? "@echo off\r\necho Game.cs(1,1): error CS1002: ; expected\r\nexit /b 1\r\n"
            : "@echo off\r\nset \"exe=Game\"\r\n:loop\r\nif \"%~1\"==\"\" goto done\r\nif \"%~1\"==\"-o\" set \"out=%~2\"\r\nset \"a=%~1\"\r\nif \"%a:~0,16%\"==\"-p:AssemblyName=\" set \"exe=%a:~16%\"\r\nshift\r\ngoto loop\r\n:done\r\n" +
              "mkdir \"%out%\"\r\ncopy /y \"%SystemRoot%\\System32\\whoami.exe\" \"%out%\\%exe%.exe\" >nul\r\n" +
              "echo lib> \"%out%\\Game.pdb\"\r\necho dll> \"%out%\\glfw3.dll\"\r\n");
        return script;
    }

    ExportProject Project(string dotnet = "dotnet")
    {
        var folder = Path.Combine(root, "project");
        Directory.CreateDirectory(Path.Combine(folder, "game", "media"));
        File.WriteAllText(Path.Combine(folder, "Game.csproj"), "<Project />");
        File.WriteAllText(Path.Combine(folder, "game", "media", "level.txt"), "1");
        File.WriteAllText(Path.Combine(folder, "LICENSES.txt"), "licences");
        File.WriteAllBytes(Path.Combine(folder, "icon.png"), Png("crate.png"));
        return new ExportProject
        {
            Folder = folder, Settings = Settings, Dotnet = dotnet, SdkVersion = "10.0.300",
            PackagesFolder = Path.Combine(root, "packages"), Environment = new Dictionary<string, string>(),
        };
    }

    ExportRequest Request() => new() { Kind = AppKind.Native, Processor = "x64", OutputFolder = Path.Combine(root, "out") };

    /// <summary>The folder the packager puts the app in, inside --out.</summary>
    string Out => Path.Combine(root, "out", "windows-x64");

    Task<string> Package(string dotnet, List<string>? log = null) =>
        new WindowsPackager().PackageAsync(Project(dotnet), Request(), new Collect(log ?? []), CancellationToken.None);

    sealed class Collect(List<string> lines) : IProgress<string>
    {
        public void Report(string value) { lock (lines) lines.Add(value); }
    }

    [WindowsFact] public void This_system_has_the_Windows_packager() =>
        Assert.IsType<WindowsPackager>(AppPackagers.ForThisSystem());

    [WindowsFact] public async Task A_new_app_has_its_parts()
    {
        var log = new List<string>();
        var app = await Package(FakeDotnet(fails: false), log);
        Assert.Equal(Path.Combine(Out, "Cargo Hill"), app);
        Assert.True(File.Exists(Path.Combine(app, "Cargo Hill.exe")));
        Assert.False(File.Exists(Path.Combine(app, "Game.exe")));
        Assert.False(File.Exists(Path.Combine(app, "Game.pdb")));
        Assert.True(File.Exists(Path.Combine(app, "glfw3.dll")));
        Assert.Equal("1", File.ReadAllText(Path.Combine(app, "game", "media", "level.txt")));
        Assert.Equal("licences", File.ReadAllText(Path.Combine(app, "LICENSES.txt")));
        Assert.True(WindowsPackager.IsOurs(app));
        Assert.Contains("dotnet publish, native, win-x64", log);
        Assert.Single(Directory.GetFileSystemEntries(Out));   // no staging folder left
    }

    [WindowsFact] public async Task An_app_Bolt_made_is_replaced()
    {
        var dotnet = FakeDotnet(fails: false);
        var app = await Package(dotnet);
        var old = Path.Combine(app, "old.txt");
        File.WriteAllText(old, "old");
        Assert.Equal(app, await Package(dotnet));
        Assert.False(File.Exists(old));
        Assert.True(WindowsPackager.IsOurs(app));
        Assert.Single(Directory.GetFileSystemEntries(Out));
    }

    [WindowsFact] public async Task A_folder_without_the_marker_is_left_alone()
    {
        var app = WindowsPackager.AppPath(Project(), Request());
        var mine = Path.Combine(app, "mine.txt");
        Directory.CreateDirectory(app);
        File.WriteAllText(mine, "the maker's own");
        var e = await Assert.ThrowsAsync<ExportException>(() => Package(FakeDotnet(fails: false)));
        Assert.Contains("was not made by Bolt", e.Message);
        Assert.Equal(ExportException.ProgramProblem, e.ExitCode);
        Assert.Equal("the maker's own", File.ReadAllText(mine));
        Assert.Single(Directory.GetFileSystemEntries(Out));
    }

    [WindowsFact] public async Task A_file_in_the_apps_place_is_left_alone()
    {
        var app = WindowsPackager.AppPath(Project(), Request());
        Directory.CreateDirectory(Path.GetDirectoryName(app)!);
        File.WriteAllText(app, "a file");
        await Assert.ThrowsAsync<ExportException>(() => Package(FakeDotnet(fails: false)));
        Assert.Equal("a file", File.ReadAllText(app));
    }

    [WindowsFact] public async Task A_failed_publish_leaves_the_old_app()
    {
        var app = await Package(FakeDotnet(fails: false));
        var old = Path.Combine(app, "old.txt");
        File.WriteAllText(old, "old");
        var e = await Assert.ThrowsAsync<ExportException>(() => Package(FakeDotnet(fails: true)));
        Assert.StartsWith("dotnet publish failed", e.Message);
        Assert.Contains("error CS1002", e.Message);
        Assert.Equal(ExportException.ToolFailed, e.ExitCode);
        Assert.Equal("old", File.ReadAllText(old));
        Assert.True(File.Exists(Path.Combine(app, "Cargo Hill.exe")));
        Assert.Single(Directory.GetFileSystemEntries(Out));
    }

    [WindowsFact] public async Task A_running_app_is_not_replaced_and_the_export_says_why()
    {
        var dotnet = FakeDotnet(fails: false);
        var app = await Package(dotnet);
        var old = Path.Combine(app, "old.txt");
        File.WriteAllText(old, "old");
        ExportException e;
        using (File.Open(Path.Combine(app, "Cargo Hill.exe"), FileMode.Open, FileAccess.Read, FileShare.Read))   // as a running game holds it
            e = await Assert.ThrowsAsync<ExportException>(() => Package(dotnet));
        Assert.Contains("If the game is running, close it", e.Message);
        Assert.Equal(ExportException.ProgramProblem, e.ExitCode);
        Assert.Equal("old", File.ReadAllText(old));
        Assert.Single(Directory.GetFileSystemEntries(Out));
    }

    [WindowsFact] public async Task A_missing_tool_is_named()
    {
        var e = await Assert.ThrowsAsync<ExportException>(() => Package(Path.Combine(root, "no-such-dotnet.exe")));
        Assert.Contains("no-such-dotnet", e.Message);
        Assert.Equal(ExportException.ToolFailed, e.ExitCode);
        Assert.False(Directory.Exists(WindowsPackager.AppPath(Project(), Request())));
    }
}

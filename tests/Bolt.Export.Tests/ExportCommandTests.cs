using Bolt.Export.Packaging;

namespace Bolt.Export.Tests;

/// <summary><c>bolt export</c>'s options, messages and exit codes, with a fake SDK, installer and packager.</summary>
public class ExportCommandTests
{
    static string Game(TempFolder folder, string source = "Print \"hi\"\nEnd\n")
    {
        folder.File("media/ship.png", "png");
        return folder.File("main.bb", source);
    }

    [Theory]
    [InlineData(new string[0], "needs a .bb file")]
    [InlineData(new[] { "a.bb", "b.bb" }, "more than one file")]
    [InlineData(new[] { "a.bb", "--frobnicate" }, "unknown option '--frobnicate'")]
    [InlineData(new[] { "a.bb", "--processor" }, "--processor needs x64 or arm64")]
    [InlineData(new[] { "a.bb", "--processor", "mips" }, "--processor needs x64 or arm64")]
    [InlineData(new[] { "a.bb", "--out" }, "--out needs a folder")]
    [InlineData(new[] { "a.bb", "--sign" }, "--sign needs")]
    [InlineData(new[] { "a.bb", "--list", "--get-tools" }, "cannot be used together")]
    [InlineData(new[] { "a.bb", "--list", "--keep-code" }, "--list builds nothing")]
    [InlineData(new[] { "a.bb", "--", "autotest" }, "'--' is for 'run'")]
    public void Bad_options_exit_with_64_and_say_why(string[] args, string message)
    {
        using var run = new ExportRun();
        Assert.Equal(64, run.Run(args));
        Assert.Contains(message, run.Stderr);
        Assert.Contains("bolt export <file.bb>", run.Stderr);
    }

    [Fact]
    public void Options_are_parsed()
    {
        var a = ExportArguments.Parse(["game.bb", "--dotnet-inside", "--processor", "x64", "--out", "dist", "--sign", "Me",
            "--allow-large", "--keep-code"]);
        Assert.Null(a.Error);
        Assert.Equal(("game.bb", true, "x64", "dist", "Me", true, true, false, false),
            (a.File, a.DotnetInside, a.Processor, a.Out, a.Sign, a.AllowLarge, a.KeepCode, a.List, a.GetTools));
        Assert.True(ExportArguments.Parse(["--get-tools"]).GetTools);
        Assert.Null(ExportArguments.Parse(["--get-tools"]).Error);
        Assert.True(ExportArguments.Parse(["x.bb", "--help"]).Help);
    }

    [Fact]
    public void Help_exits_with_0()
    {
        using var run = new ExportRun();
        Assert.Equal(0, run.Run("--help"));
        Assert.Contains("--dotnet-inside", run.Stdout);
    }

    [Fact]
    public void A_missing_file_exits_with_1()
    {
        using var run = new ExportRun();
        using var folder = new TempFolder();
        Assert.Equal(1, run.Run(Path.Combine(folder.Path, "nothing.bb")));
        Assert.Contains("file not found", run.Stderr);
    }

    [Fact]
    public void A_compile_error_exits_with_1()
    {
        using var run = new ExportRun();
        using var folder = new TempFolder();
        var main = Game(folder, "Print (\n");
        Assert.Equal(1, run.Run(main, "--dotnet-inside"));
        Assert.Contains("main.bb(", run.Stderr);
        Assert.False(File.Exists(Path.Combine(folder.Path, ExportJson.FileName)));
    }

    [Fact]
    public void The_first_export_writes_export_json_and_the_next_keeps_its_id()
    {
        using var run = new ExportRun().WithPackages();
        using var folder = new TempFolder();
        var main = Game(folder);
        Assert.Equal(0, run.Run(main, "--dotnet-inside"));
        var settingsFile = Path.Combine(folder.Path, ExportJson.FileName);
        Assert.Contains("wrote export.json", run.Stdout);
        var first = ExportJson.Read(settingsFile);
        Assert.Equal(Path.GetFileName(folder.Path), first.Settings.Name);
        Assert.StartsWith(ExportJson.Slug(first.Settings.Name) + "-", first.Settings.Id);
        Assert.Equal("1.0", first.Settings.Version);

        Assert.Equal(0, run.Run(main, "--dotnet-inside"));
        Assert.DoesNotContain("wrote export.json", run.Stdout);
        Assert.Equal(first.Settings.Id, ExportJson.Read(settingsFile).Settings.Id);
        Assert.Equal(first.Settings.Id, run.Packager.Project!.Settings.Id);
    }

    [Fact]
    public void A_wrong_export_json_stops_the_export_and_is_named()
    {
        using var run = new ExportRun().WithPackages();
        using var folder = new TempFolder();
        var main = Game(folder);
        folder.File(ExportJson.FileName, """{ "program": "main.bb", "id": "x-1", "name": "X", "version": "1.0", "colour": "red" }""");
        Assert.Equal(1, run.Run(main, "--dotnet-inside"));
        Assert.Contains("unknown entry \"colour\"", run.Stderr);
        Assert.Null(run.Packager.Project);
    }

    [Fact]
    public void Another_program_in_the_same_folder_is_refused()
    {
        using var run = new ExportRun().WithPackages();
        using var folder = new TempFolder();
        var main = Game(folder);
        var other = folder.File("other.bb", "End\n");
        Assert.Equal(0, run.Run(main, "--dotnet-inside"));
        Assert.Equal(1, run.Run(other, "--dotnet-inside"));
        Assert.Contains("is for main.bb, not other.bb", run.Stderr);
    }

    [Fact]
    public void List_names_each_file_and_builds_nothing()
    {
        using var run = new ExportRun();
        using var folder = new TempFolder();
        var main = Game(folder);
        Assert.Equal(0, run.Run(main, "--list"));
        Assert.Contains("Checking      ok", run.Stdout);
        Assert.Contains("Packing       1 file, 3 bytes of media", run.Stdout);
        Assert.Contains("  media/ship.png  (3 bytes)", run.Stdout);
        Assert.Null(run.Packager.Project);
        Assert.Empty(run.Installer.Calls);
        Assert.False(File.Exists(Path.Combine(folder.Path, ExportJson.FileName)));
    }

    [Fact]
    public void Missing_commands_are_listed_as_check_lists_them()
    {
        using var run = new ExportRun();
        using var folder = new TempFolder();
        var main = Game(folder, "If False Then CallDLL \"a\", \"b\"\nEnd\n");
        Assert.Equal(0, run.Run(main, "--list"));
        Assert.Contains("missing: CallDLL", run.Stdout);
    }

    [Fact]
    public void A_fixed_path_outside_the_folder_is_warned_with_file_and_line()
    {
        using var run = new ExportRun();
        using var folder = new TempFolder();
        var main = Game(folder, "a$ = \"x\" + \"/\" + \"y\"\nimg = LoadImage(\"../shared/ship.png\") ; \"/not/this\"\nEnd\n");
        Assert.Equal(0, run.Run(main, "--list"));
        Assert.Contains("main.bb(2): \"../shared/ship.png\"", run.Stderr);
        Assert.DoesNotContain("/not/this", run.Stderr);
        Assert.DoesNotContain("main.bb(1)", run.Stderr);
    }

    [Fact]
    public void Missing_tools_with_nobody_to_ask_exit_with_3_naming_get_tools()
    {
        using var run = new ExportRun { SdkRoots = [] };
        using var folder = new TempFolder();
        Assert.Equal(3, run.Run(Game(folder), "--dotnet-inside"));
        Assert.Contains("Microsoft's .NET 10.0 SDK", run.Stdout);
        Assert.Contains("bolt export --get-tools --dotnet-inside", run.Stderr);
        Assert.Empty(run.Installer.Calls);
        Assert.Null(run.Packager.Project);
    }

    [Fact]
    public void Missing_packages_alone_are_asked_for_too()
    {
        using var run = new ExportRun();
        using var folder = new TempFolder();
        Assert.Equal(3, run.Run(Game(folder), "--dotnet-inside"));
        Assert.DoesNotContain("SDK (about", run.Stdout);
        Assert.Contains("packages for", run.Stdout);
        Assert.Empty(run.Installer.Calls);
    }

    [Fact]
    public void A_no_downloads_nothing_and_exits_with_3()
    {
        using var run = new ExportRun { SdkRoots = [], Interactive = true, Answer = "n" };
        using var folder = new TempFolder();
        Assert.Equal(3, run.Run(Game(folder), "--dotnet-inside"));
        Assert.Contains("Download them now? [y/N]", run.Stdout);
        Assert.Contains("Nothing was downloaded", run.Stderr);
        Assert.Empty(run.Installer.Calls);
    }

    [Fact]
    public void A_yes_downloads_the_sdk_and_packages_into_the_tools_folder_and_exports()
    {
        using var run = new ExportRun { Interactive = true, Answer = "y" };
        run.SdkRoots = [Path.Combine(run.Tools.Path, "dotnet")];
        using var folder = new TempFolder();
        Assert.Equal(0, run.Run(Game(folder), "--dotnet-inside", "--processor", "x64"));
        Assert.Equal(["sdk " + Tools.ExportTools.ThisProcessor(), "packages 10.0.301 DotnetInside " + Runtime("x64")], run.Installer.Calls);
        Assert.Equal("10.0.301", run.Packager.Project!.SdkVersion);
        Assert.Equal(Path.Combine(run.Tools.Path, "dotnet", OperatingSystem.IsWindows() ? "dotnet.exe" : "dotnet"), run.Packager.Project.Dotnet);
        Assert.Equal(Path.Combine(run.Tools.Path, "packages"), run.Packager.Project.Environment["NUGET_PACKAGES"]);

        // Fetched once: the next export asks nothing.
        run.Interactive = false;
        Assert.Equal(0, run.Run(Path.Combine(folder.Path, "main.bb"), "--dotnet-inside", "--processor", "x64"));
        Assert.Equal(2, run.Installer.Calls.Count);
    }

    [Fact]
    public void Get_tools_is_the_yes_and_builds_nothing()
    {
        using var run = new ExportRun();
        Assert.Equal(0, run.Run("--get-tools", "--dotnet-inside"));
        Assert.Equal(["packages 10.0.300 DotnetInside " + Runtime(Tools.ExportTools.ThisProcessor())], run.Installer.Calls);
        Assert.Contains("ready", run.Stdout);
        Assert.Null(run.Packager.Project);
        Assert.Equal(0, run.Run("--get-tools", "--dotnet-inside"));
        Assert.Single(run.Installer.Calls);   // everything is there: nothing more to fetch
        Assert.Contains("ready", run.Stdout);
    }

    [Fact]
    public void Native_without_the_linker_says_how_to_get_it_and_names_dotnet_inside()
    {
        using var run = new ExportRun { LinkerFound = false }.WithPackages();
        using var folder = new TempFolder();
        Assert.Equal(3, run.Run(Game(folder)));
        Assert.Contains("xcode-select --install", run.Stderr);
        Assert.Contains("--dotnet-inside", run.Stderr);
        Assert.Null(run.Packager.Project);   // never switches kind by itself
    }

    [Fact]
    public void Plain_export_is_native()
    {
        using var run = new ExportRun().WithPackages();
        using var folder = new TempFolder();
        Assert.Equal(0, run.Run(Game(folder)));
        Assert.Equal(AppKind.Native, run.Packager.Request!.Kind);
        Assert.Equal(Tools.ExportTools.ThisProcessor(), run.Packager.Request.Processor);
        Assert.Contains(", native, ", run.Stdout);
    }

    [Fact]
    public void The_packager_gets_the_project_and_the_request()
    {
        using var run = new ExportRun().WithPackages();
        using var folder = new TempFolder();
        var main = Game(folder);
        var output = Path.Combine(folder.Path, "dist");
        var args = new List<string> { main, "--dotnet-inside", "--out", output };
        if (OperatingSystem.IsMacOS()) args.AddRange(["--sign", "Developer ID Application: Me"]);
        Assert.Equal(0, run.Run([.. args]));
        var request = run.Packager.Request!;
        Assert.Equal(AppKind.DotnetInside, request.Kind);
        Assert.Equal(output, request.OutputFolder);
        if (OperatingSystem.IsMacOS()) Assert.Equal("Developer ID Application: Me", request.SignIdentity);
        Assert.Equal(["Game.cs", "Game.csproj", "LICENSES.txt", "Program.cs", "game/media/ship.png", "icon.png"],
            run.Packager.ProjectFiles.Order(StringComparer.Ordinal));
        Assert.False(Directory.Exists(run.Packager.Project!.Folder));   // the working folder is gone afterwards
        Assert.Contains("Done          ", run.Stdout);
        Assert.False(Directory.Exists(Path.Combine(output, "code")));
    }

    [Fact]
    public void LICENSES_names_the_GUI_font_and_its_licence()
    {
        var licences = ExportedLicences();
        Assert.Contains("Inter", licences);
        Assert.Contains("Copyright (c) 2016 The Inter Project Authors", licences);
        Assert.Contains("SIL Open Font License", licences);
        Assert.Contains("SIL OPEN FONT LICENSE Version 1.1", licences);
    }

    [Fact]
    public void LICENSES_names_ProggyClean()
    {
        var licences = ExportedLicences();
        Assert.Contains("ProggyClean", licences);
        Assert.Contains("Copyright (c) 2004, 2005 Tristan Grimmer", licences);
    }

    // The LICENSES.txt of a game's exported project, as the packager sees it.
    static string ExportedLicences()
    {
        string? licences = null;
        using var run = new ExportRun
        {
            Packager = new FakePackager((project, _) =>
            {
                licences = File.ReadAllText(Path.Combine(project.Folder, ExportProject.LicensesFileName));
                return project.Folder;
            }),
        }.WithPackages();
        using var folder = new TempFolder();
        Assert.Equal(0, run.Run(Game(folder), "--dotnet-inside", "--out", Path.Combine(folder.Path, "dist")));
        return licences!;
    }

    [Fact]
    public void Keep_code_keeps_the_project_in_the_result_folder_even_when_packaging_fails()
    {
        using var run = new ExportRun { Packager = new FakePackager((_, _) => throw new ExportException("no packager")) }.WithPackages();
        using var folder = new TempFolder();
        Assert.Equal(3, run.Run(Game(folder), "--dotnet-inside", "--keep-code"));
        Assert.Contains("bolt: no packager", run.Stderr);
        var code = Path.Combine(folder.Path, "export", "code");
        Assert.True(File.Exists(Path.Combine(code, "Game.csproj")));
        Assert.True(File.Exists(Path.Combine(code, "game", "media", "ship.png")));
    }

    [Fact]
    public void Until_a_packager_is_built_the_export_stops_with_3()
    {
        using var run = new ExportRun { Packager = null! }.WithPackages();
        run.Packager = new FakePackager((p, r) => new UnbuiltPackager().PackageAsync(p, r, new Progress<string>(), default).GetAwaiter().GetResult());
        using var folder = new TempFolder();
        Assert.Equal(3, run.Run(Game(folder), "--dotnet-inside"));
        Assert.Contains("not built yet", run.Stderr);
    }

    [Fact]
    public void A_fault_in_bolt_exits_with_70()
    {
        using var run = new ExportRun { Packager = new FakePackager((_, _) => throw new InvalidOperationException("oops")) }.WithPackages();
        using var folder = new TempFolder();
        Assert.Equal(70, run.Run(Game(folder), "--dotnet-inside"));
        Assert.Contains("internal error: InvalidOperationException: oops", run.Stderr);
        Assert.Contains("BOLT_TRACE=1", run.Stderr);
    }

    [Fact]
    public void A_home_folder_is_refused()
    {
        using var run = new ExportRun().WithPackages();
        using var folder = new TempFolder();
        run.Home = folder.Path;
        Assert.Equal(1, run.Run(Game(folder), "--list"));
        Assert.Contains("your home folder", run.Stderr);
    }

    static string Runtime(string processor) =>
        new ExportRequest { Kind = AppKind.DotnetInside, Processor = processor, OutputFolder = "" }.RuntimeIdentifier;
}

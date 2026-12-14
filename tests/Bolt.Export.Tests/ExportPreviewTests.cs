using Bolt.Export.Packaging;
using Bolt.Export.Tools;

namespace Bolt.Export.Tests;

/// <summary>The IDE's export window reads what <c>bolt export</c> would do, without building or writing anything.</summary>
public class ExportPreviewTests
{
    static ExportHost Host(ExportRun run, bool linker = true, IAppPackager? packager = null, string? home = null) => new()
    {
        ToolsFolder = run.Tools.Path,
        SdkRoots = run.SdkRoots,
        NativeLinker = () => (linker, "Xcode's command line tools", "Install them with: xcode-select --install"),
        Packager = packager ?? new FakePackager(),
        HomeFolder = home,
        AskGit = false,
        Processor = "arm64",
    };

    [Fact]
    public void Without_export_json_it_shows_what_the_first_export_would_write_and_writes_nothing()
    {
        using var folder = new TempFolder();
        using var run = new ExportRun();
        var main = folder.File("Rocket Race/main.bb", "Print 1");
        folder.File("Rocket Race/media/ship.png", "png!");
        var preview = ExportPreview.Read(main, Host(run));
        Assert.False(preview.SettingsExist);
        Assert.Null(preview.SettingsProblem);
        Assert.Equal(("Rocket Race", "1.0", "main.bb"), (preview.Settings.Settings.Name, preview.Settings.Settings.Version, preview.Settings.Program));
        Assert.Equal(["media/ship.png"], preview.Pack!.Files.Select(f => f.Name));
        Assert.False(File.Exists(Path.Combine(folder.Path, "Rocket Race", ExportJson.FileName)));
        Assert.True(preview.Supported);
    }

    [Fact]
    public void A_wrong_export_json_is_named_in_the_commands_own_words()
    {
        using var folder = new TempFolder();
        using var run = new ExportRun();
        var main = folder.File("g/main.bb", "Print 1");
        folder.File("g/export.json", """{ "program": "main.bb", "id": "a", "name": "A", "version": "one" }""");
        var preview = ExportPreview.Read(main, Host(run));
        Assert.True(preview.SettingsExist);
        Assert.Contains("\"version\" must be", preview.SettingsProblem);
    }

    [Fact]
    public void Export_json_for_another_program_and_a_missing_icon_are_problems()
    {
        using var folder = new TempFolder();
        using var run = new ExportRun();
        var main = folder.File("g/main.bb", "Print 1");
        folder.File("g/export.json", """{ "program": "other.bb", "id": "a", "name": "A", "version": "1.0" }""");
        Assert.Contains("one folder holds one game", ExportPreview.Read(main, Host(run)).SettingsProblem);
        folder.File("g/export.json", """{ "program": "main.bb", "id": "a", "name": "A", "version": "1.0", "icon": "icon.png" }""");
        Assert.Contains("icon.png named in export.json is missing", ExportPreview.Read(main, Host(run)).SettingsProblem);
    }

    [Fact]
    public void A_program_in_the_home_folder_cannot_be_packed()
    {
        using var folder = new TempFolder();
        using var run = new ExportRun();
        var main = folder.File("main.bb", "Print 1");
        var preview = ExportPreview.Read(main, Host(run, home: folder.Path));
        Assert.Null(preview.Pack);
        Assert.Contains("your home folder", preview.PackProblem);
    }

    [Fact]
    public void Files_that_look_like_saves_are_warned_about()
    {
        using var folder = new TempFolder();
        using var run = new ExportRun();
        var main = folder.File("g/main.bb", "Print 1");
        folder.File("g/progress.cfg", "level 3");
        var preview = ExportPreview.Read(main, Host(run));
        Assert.Contains(preview.Pack!.Warnings, w => w.Contains("progress.cfg") && w.Contains("exclude"));
    }

    [Fact]
    public void Tools_say_what_would_be_downloaded_for_each_kind()
    {
        using var folder = new TempFolder();
        using var run = new ExportRun();
        var main = folder.File("g/main.bb", "Print 1");
        var none = ExportPreview.Read(main, Host(run));
        var runtime = new ExportRequest { Kind = AppKind.Native, Processor = "arm64", OutputFolder = "" }.RuntimeIdentifier;   // osx-arm64, win-arm64, linux-arm64
        Assert.Contains("packages for " + runtime, none.Downloads[AppKind.Native]);
        Assert.Contains(".NET runtime packages", none.Downloads[AppKind.DotnetInside]);
        Assert.DoesNotContain(".NET 10.0 SDK", none.Downloads[AppKind.Native]);   // the fake SDK is there

        run.SdkRoots = [];
        Assert.Contains("Microsoft's .NET 10.0 SDK", ExportPreview.Read(main, Host(run)).Downloads[AppKind.DotnetInside]);

        run.SdkRoots = [FakeSdk.Make(Path.Combine(run.Tools.Path, "fake-dotnet"), "10.0.300")];
        run.WithPackages();
        var ready = ExportPreview.Read(main, Host(run, linker: false));
        Assert.True(ready.ToolsReady(AppKind.Native) && ready.ToolsReady(AppKind.DotnetInside));
        Assert.False(ready.Linker.Found);
    }

    [Fact]
    public void A_system_without_a_packager_is_not_supported()
    {
        using var folder = new TempFolder();
        using var run = new ExportRun();
        var main = folder.File("g/main.bb", "Print 1");
        Assert.False(ExportPreview.Read(main, Host(run, packager: new UnbuiltPackager())).Supported);
    }

    [Fact]
    public void Saving_the_shown_entries_keeps_the_id_and_the_rest()
    {
        using var folder = new TempFolder();
        var file = new ExportFile("main.bb",
            new ExportSettings { Id = "rocket-7f3a", Name = "Rocket", Version = "1.0", Fullscreen = "never", Refresh = 0 }, null, ["shots"]);
        ExportJson.Save(folder.Path, ExportJson.WithShown(file, " Rocket Race ", "1.2", "art/icon.png"));
        var back = ExportJson.Read(Path.Combine(folder.Path, ExportJson.FileName));
        Assert.Equal(("rocket-7f3a", "Rocket Race", "1.2", "art/icon.png", "never", 0),
            (back.Settings.Id, back.Settings.Name, back.Settings.Version, back.Icon, back.Settings.Fullscreen, back.Settings.Refresh));
        Assert.Equal(["shots"], back.Exclude);
    }

    [Theory]
    [InlineData("", "The name is empty.")]
    [InlineData("   ", "The name is empty.")]
    [InlineData("A\tB", "The name must not have control characters.")]
    [InlineData("Ракета", null)]
    public void Names_are_checked_as_export_json_checks_them(string name, string? problem) =>
        Assert.Equal(problem, ExportJson.NameProblem(name));

    [Theory]
    [InlineData("1.0", true)]
    [InlineData("2.1.3", true)]
    [InlineData("one", false)]
    [InlineData("", false)]
    [InlineData("1.", false)]
    public void Versions_are_checked_as_export_json_checks_them(string version, bool good) =>
        Assert.Equal(good, ExportJson.VersionProblem(version) is null);
}

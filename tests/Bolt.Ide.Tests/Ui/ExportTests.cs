namespace Bolt.Ide.Tests.Ui;

// Usings inside the namespace: see TestApp.cs.
using Avalonia.Headless.XUnit;
using Bolt.Export;
using Bolt.Export.Packaging;
using Bolt.Ide.Core;

/// <summary>Export hosts for the IDE's tests: nothing on the computer is asked, downloaded or built.</summary>
static class TestExport
{
    sealed class NoPackager : IAppPackager
    {
        public Task<string> PackageAsync(ExportProject project, ExportRequest request, IProgress<string> log, CancellationToken ct) =>
            throw new InvalidOperationException("The IDE's tests never build.");
    }

    /// <summary>Tools in <paramref name="tools"/> (none there unless a test puts them), the linker as told, this
    /// system supported unless told otherwise.</summary>
    public static ExportHost Host(string tools, bool linker = true, bool supported = true) => new()
    {
        ToolsFolder = tools,
        SdkRoots = [],
        NativeLinker = () => (linker, "Xcode's command line tools", "Install them with: xcode-select --install"),
        Packager = supported ? new NoPackager() : new UnbuiltPackager(),
        AskGit = false,
        Processor = "arm64",
    };
}

/// <summary>File > Export…: the window's questions answered by <see cref="FakeDialogs"/>, <c>bolt export</c> by
/// <see cref="FakeLauncher"/>.</summary>
public class ExportTests
{
    static (MainWindow Window, FakeLauncher Launcher) Open(TestIde ide, Func<IReadOnlyList<string>, FakeRun>? make = null, ExportHost? host = null)
    {
        var launcher = new FakeLauncher { MakeExport = make };
        var window = ide.Show(ide.NewServices(Settings.Load(ide.SettingsPath), launcher: launcher, exportHost: host));
        return (window, launcher);
    }

    static ExportChoice Keep(ExportPreview p, bool dotnetInside = false, bool getTools = false) =>
        new(p.Settings.Settings.Name, p.Settings.Settings.Version, p.Settings.Icon, dotnetInside, getTools);

    static FakeRun Done(string line) => new() { Script = [("Checking      ok", false), (line, false)] };

    [AvaloniaFact]
    public async Task Export_saves_first_writes_export_json_and_runs_bolt_export_on_the_program()
    {
        using var ide = new TestIde();
        var main = ide.WriteFile("Rocket Race/main.bb", "Print 1\r\n");
        var (window, launcher) = Open(ide, _ => Done("Done          export/macos-arm64/Rocket.app (24 MB)"));
        var tab = (await window.Documents.Open(main))!;
        tab.Editor.Document.Insert(0, "; changed\r\n");
        ide.Dialogs.ExportAnswers.Enqueue(p => Keep(p) with { Name = "Rocket", Version = "1.2" });

        var end = await window.Runner.ExportActive();

        Assert.Equal(RunEnd.Ended, end);
        Assert.StartsWith("; changed", ide.ReadFile("Rocket Race/main.bb"));
        var shown = Assert.Single(ide.Dialogs.ExportShown);
        Assert.Equal(("Rocket Race", false), (shown.Settings.Settings.Name, shown.SettingsExist));
        var saved = ExportJson.Read(Path.Combine(ide.Folder, "Rocket Race", ExportJson.FileName));
        Assert.Equal(("Rocket", "1.2", shown.Settings.Settings.Id), (saved.Settings.Name, saved.Settings.Version, saved.Settings.Id));
        var run = Assert.Single(launcher.Runs);
        Assert.Equal(["export", main], run.Arguments);
        Assert.Equal(Path.GetDirectoryName(main), run.Folder);
        Assert.Equal([Path.Combine(ide.Folder, "Rocket Race", "export", "macos-arm64", "Rocket.app")], ide.Dialogs.Exported);
        Assert.Contains(window.OutputPane.Lines, l => l.Text == "Export finished.");
    }

    [AvaloniaFact]
    public async Task An_app_with_dotnet_inside_adds_the_option()
    {
        using var ide = new TestIde();
        var main = ide.WriteFile("g/main.bb", "Print 1\r\n");
        var (window, launcher) = Open(ide);
        await window.Documents.Open(main);
        ide.Dialogs.ExportAnswers.Enqueue(p => Keep(p, dotnetInside: true));

        await window.Runner.ExportActive();

        Assert.Equal(["export", main, "--dotnet-inside"], Assert.Single(launcher.Runs).Arguments);
        Assert.Empty(ide.Dialogs.Exported);    // no Done line: nothing to show
    }

    [AvaloniaFact]
    public async Task An_included_file_exports_the_program_that_includes_it()
    {
        using var ide = new TestIde();
        var main = ide.WriteFile("g/main.bb", "Include \"src/game.bb\"\r\n");
        var included = ide.WriteFile("g/src/game.bb", "Print 1\r\n");
        var (window, launcher) = Open(ide);
        await window.Documents.Open(main);
        await window.Documents.Open(included);
        ide.Dialogs.ExportAnswers.Enqueue(p => Keep(p));

        await window.Runner.ExportActive();

        Assert.Equal(main, Assert.Single(ide.Dialogs.ExportShown).Program);
        Assert.Equal(["export", main], Assert.Single(launcher.Runs).Arguments);
    }

    [AvaloniaFact]
    public async Task Download_gets_the_tools_and_opens_the_window_again()
    {
        using var ide = new TestIde();
        var main = ide.WriteFile("g/main.bb", "Print 1\r\n");
        var (window, launcher) = Open(ide);
        await window.Documents.Open(main);
        ide.Dialogs.ExportAnswers.Enqueue(p =>
        {
            Assert.False(p.ToolsReady(AppKind.Native));
            return Keep(p, getTools: true);
        });
        ide.Dialogs.ExportAnswers.Enqueue(_ => null);    // Cancel the second time

        await window.Runner.ExportActive();

        Assert.Equal(["export", "--get-tools"], Assert.Single(launcher.Runs).Arguments);
        Assert.Equal(2, ide.Dialogs.ExportShown.Count);
        Assert.False(File.Exists(Path.Combine(ide.Folder, "g", ExportJson.FileName)));
        Assert.False(window.Runner.IsRunning);
    }

    [AvaloniaFact]
    public async Task Cancel_runs_nothing_and_writes_nothing()
    {
        using var ide = new TestIde();
        var main = ide.WriteFile("g/main.bb", "Print 1\r\n");
        var (window, launcher) = Open(ide);
        await window.Documents.Open(main);
        ide.Dialogs.ExportAnswers.Enqueue(_ => null);

        Assert.Null(await window.Runner.ExportActive());

        Assert.Empty(launcher.Runs);
        Assert.False(File.Exists(Path.Combine(ide.Folder, "g", ExportJson.FileName)));
        Assert.False(window.Runner.IsRunning);
    }

    [AvaloniaFact]
    public async Task An_untitled_tab_and_a_built_in_example_are_refused_with_a_message()
    {
        using var ide = new TestIde();
        var example = Path.GetFullPath(ide.WriteFile("examples/hello.bb", "Print 1\r\n"));
        var launcher = new FakeLauncher();
        var window = ide.Show(ide.NewServices(Settings.Load(ide.SettingsPath), launcher: launcher, examplesFolder: Path.Combine(ide.Folder, "examples")));

        Assert.Null(await window.Runner.ExportActive());    // the untitled tab
        await window.Documents.Open(example, builtInExample: true);
        Assert.Null(await window.Runner.ExportActive());

        Assert.Equal(2, ide.Dialogs.Messages.Count);
        Assert.Contains("Save the program first", ide.Dialogs.Messages[0]);
        Assert.Contains("Save a copy to edit", ide.Dialogs.Messages[1]);
        Assert.Empty(ide.Dialogs.ExportShown);
        Assert.Empty(launcher.Runs);
    }

    [AvaloniaFact]
    public async Task A_wrong_export_json_is_said_and_the_window_does_not_open()
    {
        using var ide = new TestIde();
        var main = ide.WriteFile("g/main.bb", "Print 1\r\n");
        ide.WriteFile("g/export.json", """{ "program": "main.bb", "id": "a", "name": "A", "version": "one" }""");
        var (window, launcher) = Open(ide);
        await window.Documents.Open(main);

        Assert.Null(await window.Runner.ExportActive());

        Assert.Contains("\"version\" must be", Assert.Single(ide.Dialogs.Messages));
        Assert.Empty(ide.Dialogs.ExportShown);
        Assert.Empty(launcher.Runs);
    }

    [AvaloniaFact]
    public async Task Stop_ends_the_export()
    {
        using var ide = new TestIde();
        var main = ide.WriteFile("g/main.bb", "Print 1\r\n");
        var hold = new TaskCompletionSource();
        var (window, launcher) = Open(ide, _ => new FakeRun { Hold = hold });
        await window.Documents.Open(main);
        ide.Dialogs.ExportAnswers.Enqueue(p => Keep(p));

        var export = window.Runner.ExportActive();
        while (launcher.Runs.Count == 0 || !launcher.Runs[0].Started)
            await Task.Delay(10);
        Assert.True(window.Runner.IsRunning);
        window.Runner.Stop();

        Assert.Equal(RunEnd.Stopped, await export);
        Assert.True(launcher.Runs[0].StopCalled);
        Assert.Contains(window.OutputPane.Lines, l => l.Text == "Export stopped.");
        Assert.Empty(ide.Dialogs.Exported);
    }

    /// <summary>A preview of <c>g/main.bb</c> in the test's folder, with the tools as given.</summary>
    static ExportPreview Preview(TestIde ide, bool linker = true, bool supported = true, bool tools = false, string? extra = null)
    {
        var main = ide.WriteFile("g/main.bb", "Print 1\r\n");
        ide.WriteFile("g/media/ship.png", "png");
        if (extra is not null) ide.WriteFile("g/" + extra, "x");
        var toolsFolder = Path.Combine(ide.Folder, ".export-tools");
        var host = TestExport.Host(toolsFolder, linker, supported);
        if (tools)
        {
            var root = Path.Combine(ide.Folder, "fake-dotnet");
            Directory.CreateDirectory(Path.Combine(root, "sdk", "10.0.300"));
            File.WriteAllText(Path.Combine(root, "sdk", "10.0.300", "dotnet.dll"), "");
            File.WriteAllText(Path.Combine(root, OperatingSystem.IsWindows() ? "dotnet.exe" : "dotnet"), "");
            foreach (var kind in (AppKind[])[AppKind.Native, AppKind.DotnetInside])
            {
                var runtime = new ExportRequest { Kind = kind, Processor = "arm64", OutputFolder = "" }.RuntimeIdentifier;
                var marker = Bolt.Export.Tools.ExportTools.PackagesMarker(toolsFolder, "10.0.300", kind, runtime);
                Directory.CreateDirectory(Path.GetDirectoryName(marker)!);
                File.WriteAllText(marker, "");
            }
            host = new ExportHost
            {
                ToolsFolder = host.ToolsFolder, SdkRoots = [root], NativeLinker = host.NativeLinker, Packager = host.Packager,
                AskGit = false, Processor = "arm64",
            };
        }
        return ExportPreview.Read(main, host);
    }

    [AvaloniaFact]
    public void The_window_shows_the_program_files_and_a_native_app_by_default()
    {
        using var ide = new TestIde();
        var preview = Preview(ide, tools: true, extra: "progress.cfg");
        var window = ExportWindow.Build(preview, out var parts);
        window.Show();
        Assert.Equal("Export g", window.Title);
        Assert.Equal(("g", "1.0", ""), (parts.Name.Text, parts.Version.Text, parts.Icon.Text));
        Assert.True(parts.Native.IsChecked);
        Assert.Contains("found", parts.Linker.Text);
        Assert.StartsWith("Files to pack: 2,", parts.Files.Text);
        Assert.Equal(("Export", true, false), (parts.Go.Content, parts.Go.IsEnabled, parts.Problem.IsVisible));
        window.Close();
    }

    [AvaloniaFact]
    public async Task A_wrong_name_version_or_icon_turns_export_off_with_the_reason_and_export_closes_with_the_entries()
    {
        using var ide = new TestIde();
        var owner = new Avalonia.Controls.Window();
        owner.Show();
        var window = ExportWindow.Build(Preview(ide, tools: true), out var parts);
        var shown = window.ShowDialog<ExportChoice?>(owner);
        parts.Name.Text = "  ";
        Assert.Equal((false, "The name is empty."), (parts.Go.IsEnabled, parts.Problem.Text));
        parts.Name.Text = " Rocket ";
        parts.Version.Text = "one";
        Assert.False(parts.Go.IsEnabled);
        Assert.Contains("numbers with dots", parts.Problem.Text);
        parts.Version.Text = "2.0";
        parts.Icon.Text = "../icon.png";
        Assert.Contains("program's folder or below", parts.Problem.Text);
        parts.Icon.Text = "media/missing.png";
        Assert.Contains("There is no media/missing.png", parts.Problem.Text);
        parts.Icon.Text = "media/ship.png";
        Assert.True(parts.Go.IsEnabled);

        parts.Go.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Avalonia.Controls.Button.ClickEvent));

        Assert.Equal(new ExportChoice("Rocket", "2.0", "media/ship.png", DotnetInside: false, GetTools: false), await shown);
        owner.Close();
    }

    [AvaloniaFact]
    public void Without_the_linker_the_app_with_dotnet_inside_is_chosen_and_native_is_refused()
    {
        using var ide = new TestIde();
        var window = ExportWindow.Build(Preview(ide, linker: false, tools: true), out var parts);
        window.Show();
        Assert.True(parts.Dotnet.IsChecked);
        Assert.Contains("not found. Install them with: xcode-select --install", parts.Linker.Text);
        Assert.True(parts.Go.IsEnabled);
        parts.Native.IsChecked = true;
        Assert.False(parts.Go.IsEnabled);
        Assert.Contains("Native apps need Xcode's command line tools", parts.Problem.Text);
        window.Close();
    }

    [AvaloniaFact]
    public void Missing_tools_turn_export_into_download()
    {
        using var ide = new TestIde();
        var window = ExportWindow.Build(Preview(ide), out var parts);
        window.Show();
        Assert.Equal("Download", parts.Go.Content);
        Assert.True(parts.Download.IsVisible);
        Assert.Contains("Microsoft's .NET 10.0 SDK", parts.Download.Text);
        window.Close();
    }

    [AvaloniaFact]
    public void A_system_without_export_says_so_and_exports_nothing()
    {
        using var ide = new TestIde();
        var window = ExportWindow.Build(Preview(ide, supported: false, tools: true), out var parts);
        window.Show();
        Assert.False(parts.Go.IsEnabled);
        Assert.Contains("works on macOS and Windows for now", parts.Problem.Text);
        window.Close();
    }

    [Theory]
    [InlineData("Done          export/macos-arm64/Cargo Hill.app (24 MB)", "/g/export/macos-arm64/Cargo Hill.app")]
    [InlineData("Done          /apps/Cargo Hill.app (1.2 GB)", "/apps/Cargo Hill.app")]
    [InlineData("Packing       2 files", null)]
    public void The_result_is_read_from_the_done_line(string line, string? result) =>
        Assert.Equal(result is null ? null : Path.GetFullPath(result), RunController.Result(["Checking      ok", line], Path.GetFullPath("/g")));
}

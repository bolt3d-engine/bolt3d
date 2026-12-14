namespace Bolt.Ide.Tests.Ui;

using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Styling;
using Bolt.Ide.Core;
using AvaloniaWindow = Avalonia.Controls.Window;

/// <summary>Pictures of the IDE window, a help page and the export window, in both themes, for the look reports. Does nothing unless the
/// environment variable BOLT_IDE_PICTURES names the folder to write them to.</summary>
public class PictureTests
{
    [AvaloniaFact]
    public void Pictures()
    {
        var folder = Environment.GetEnvironmentVariable("BOLT_IDE_PICTURES");
        if (string.IsNullOrWhiteSpace(folder))
            return;
        Directory.CreateDirectory(folder);

        var root = RepositoryRoot();
        var helpFolder = Path.Combine(root, "docs", "help");
        var examplesFolder = Path.Combine(root, "samples", "blitz");
        var catalog = CommandCatalog.Default;

        foreach (var (variant, name) in new[] { (ThemeVariant.Light, "light"), (ThemeVariant.Dark, "dark") })
        {
            Application.Current!.RequestedThemeVariant = variant;

            using var ide = new TestIde();
            var examples = ExamplesList.Load(Path.Combine(helpFolder, "examples.md"), examplesFolder);
            var baseServices = ide.NewServices(Settings.Load(ide.SettingsPath), examples);
            baseServices.Settings.Theme = variant == ThemeVariant.Dark ? "Dark" : "Light";    // a window applies its theme
            var services = new IdeServices
            {
                Settings = baseServices.Settings,
                SettingsPath = baseServices.SettingsPath,
                Catalog = catalog,
                Help = new HelpLibrary(helpFolder, examplesFolder, catalog),
                Examples = examples,
                Dialogs = baseServices.Dialogs,
                Launcher = baseServices.Launcher,
                ExecutablePath = baseServices.ExecutablePath,
                ExecutablePrefixArgs = baseServices.ExecutablePrefixArgs,
                ExamplesFolder = examplesFolder,
                HelpFolder = helpFolder,
            };

            var window = new MainWindow(services) { Width = 1280, Height = 800 };
            window.Show();
            TestIde.Pump();
            window.OpenDocument(Path.Combine(examplesFolder, "tutorials", "05-first-3d", "main.bb")).GetAwaiter().GetResult();
            TestIde.Pump();
            var tab = window.Documents.Active!;
            var line = tab.Editor.Document.Lines.First(l => tab.Editor.Document.GetText(l).Contains("CreateCamera"));
            tab.Editor.TextArea.Caret.Offset = line.Offset + 2;
            window.HelpPane.Show("command:LightShadows");
            TestIde.Pump();
            Save(window, Path.Combine(folder, $"window-{name}.png"));

            var game = Path.Combine(root, "samples", "blitz", "games", "cargo-hill");
            ide.Dialogs.FolderAnswers.Enqueue(game);
            window.OpenFolder().GetAwaiter().GetResult();
            window.ProjectPane.Select(Directory.GetFiles(Path.Combine(game, "media"), "*", SearchOption.AllDirectories).Order().First());
            Save(window, Path.Combine(folder, $"project-{name}.png"));
            window.ProjectPane.Stop();
            window.ProgramModel.Stop();

            var owner = new MainWindow(services);
            var helpWindow = new AvaloniaWindow { Width = 900, Height = 1000, Content = new HelpPane(owner) };
            helpWindow.Show();
            TestIde.Pump();
            ((HelpPane)helpWindow.Content).Show("command:CreateGlow");
            TestIde.Pump();
            Save(helpWindow, Path.Combine(folder, $"help-{name}.png"));
            owner.ProgramModel.Stop();

            // File > Export… on Cargo Hill, as this computer would show it.
            var export = ExportWindow.Build(Bolt.Export.ExportPreview.Read(Path.Combine(game, "main.bb")), out _);
            export.Show();
            TestIde.Pump();
            Save(export, Path.Combine(folder, $"export-{name}.png"));
            export.Close();
        }
    }

    /// <summary>Writes the last rendered frame of <paramref name="window"/> to <paramref name="file"/> as a PNG.</summary>
    public static void Save(TopLevel window, string file)
    {
        TestIde.Pump();
        using var frame = window.CaptureRenderedFrame() ?? throw new InvalidOperationException("Nothing was rendered.");
        frame.Save(file);
    }

    internal static string RepositoryRoot()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir != null; dir = dir.Parent)
            if (File.Exists(Path.Combine(dir.FullName, "Bolt.sln")) || Directory.Exists(Path.Combine(dir.FullName, ".git")) || File.Exists(Path.Combine(dir.FullName, ".git")))
                return dir.FullName;
        throw new InvalidOperationException("Repository root not found.");
    }
}

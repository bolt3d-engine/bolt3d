namespace Bolt.Ide;

using Bolt.Ide.Core;

/// <summary>What a main window works with. One per window; tests construct their own over temp folders.</summary>
public sealed class IdeServices
{
    public required Settings Settings { get; init; }
    public required string SettingsPath { get; init; }
    public required CommandCatalog Catalog { get; init; }
    public required HelpLibrary Help { get; init; }
    public required IReadOnlyList<ExampleEntry> Examples { get; init; }
    public required IDialogs Dialogs { get; init; }

    /// <summary>How to start <c>Bolt.Ide run …</c>: this executable, and the arguments that go before <c>run</c>
    /// (the application's dll when it was started as <c>dotnet Bolt.Ide.dll</c>).</summary>
    public required string ExecutablePath { get; init; }
    public required IReadOnlyList<string> ExecutablePrefixArgs { get; init; }

    /// <summary>How programs are started; null: <see cref="ProgramLauncher"/> over the executable above. Tests put a
    /// scripted one here.</summary>
    public IProgramLauncher? Launcher { get; init; }

    /// <summary>What File > Export…'s window reads the tools and files with; null: this computer's. Tests put fakes here.</summary>
    public Bolt.Export.ExportHost? ExportHost { get; init; }

    /// <summary>The folder of the built-in examples: a file inside it opens read-only. Null: there is none.</summary>
    public string? ExamplesFolder { get; init; }

    /// <summary>The help's folder: its <c>media</c> and <c>sprites</c> are what the code on its pages loads. Null: there
    /// is none.</summary>
    public string? HelpFolder { get; init; }

    /// <summary>Where the project pane's deleted files go.</summary>
    public ITrash Trash { get; init; } = new SystemTrash();

    /// <summary>The look: colours and styles from help.css, and what was wrong with the file, if anything.</summary>
    public AppLook Look { get; init; } = AppLook.Current;

    /// <summary>The user's settings; help, examples, their list and the look from the copies beside the application
    /// (<c>help/</c>, <c>examples/</c>, <c>help/examples.md</c>, <c>help/help.css</c>); the real dialogs.</summary>
    public static IdeServices CreateDefault()
    {
        var baseFolder = AppContext.BaseDirectory;
        var helpFolder = Path.Combine(baseFolder, "help");
        var examplesFolder = Path.Combine(baseFolder, "examples");
        var catalog = CommandCatalog.Default;
        var settingsPath = Settings.DefaultPath;
        var sheet = StyleSheet.Load(Path.Combine(helpFolder, "help.css"), out var problem);

        var processPath = Environment.ProcessPath ?? Path.Combine(baseFolder, "Bolt.Ide");
        var startedByDotnet = string.Equals(Path.GetFileNameWithoutExtension(processPath), "dotnet", StringComparison.OrdinalIgnoreCase);
        return new IdeServices
        {
            Settings = Settings.Load(settingsPath),
            SettingsPath = settingsPath,
            Catalog = catalog,
            Help = new HelpLibrary(helpFolder, examplesFolder, catalog),
            Examples = ExamplesList.Load(Path.Combine(helpFolder, "examples.md"), examplesFolder),
            Dialogs = new WindowDialogs(),
            ExecutablePath = processPath,
            ExamplesFolder = examplesFolder,
            HelpFolder = helpFolder,
            Look = new AppLook(sheet, problem),
            ExecutablePrefixArgs = startedByDotnet ? [Path.Combine(baseFolder, "Bolt.Ide.dll")] : [],
        };
    }
}

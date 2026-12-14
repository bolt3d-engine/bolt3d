using Avalonia;
using Avalonia.Headless;

[assembly: AvaloniaTestApplication(typeof(Bolt.Ide.Tests.Ui.TestAppBuilder))]

namespace Bolt.Ide.Tests.Ui;

// Usings inside the namespace: Bolt.Ide.Tests is nested in the engine's namespace Bolt, whose Window, Key, Color… would
// otherwise be found before Avalonia's (see Bolt.Ide/Program.cs).
using Avalonia.Input;
using Avalonia.Threading;
using Bolt.Ide.Core;

/// <summary>The headless application: Bolt.Ide's own App (so its styles and theme), drawn with Skia off screen.</summary>
public static class TestAppBuilder
{
    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<App>()
            .UseSkia()
            .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false })
            .WithInterFont();
}

/// <summary>Dialogs that answer from queues. A dialog asked with an empty queue fails the test.</summary>
public sealed class FakeDialogs : IDialogs
{
    public Queue<string?> OpenAnswers { get; } = new();
    public Queue<string?> SaveAnswers { get; } = new();
    public Queue<SaveChoice> SaveChangesAnswers { get; } = new();

    /// <summary>File names <see cref="AskSaveChanges"/> was asked about, in order.</summary>
    public List<string> SaveChangesAsked { get; } = [];
    public List<string> SaveSuggestions { get; } = [];
    public List<string> Messages { get; } = [];

    public Task<string?> OpenFile() => Task.FromResult(Next(OpenAnswers, nameof(OpenFile)));

    public Task<string?> SaveFile(string suggestedName)
    {
        SaveSuggestions.Add(suggestedName);
        return Task.FromResult(Next(SaveAnswers, nameof(SaveFile)));
    }

    public Task<SaveChoice> AskSaveChanges(string fileName)
    {
        SaveChangesAsked.Add(fileName);
        return Task.FromResult(Next(SaveChangesAnswers, nameof(AskSaveChanges)));
    }

    public Task Message(string text)
    {
        Messages.Add(text);
        return Task.CompletedTask;
    }

    public Queue<string?> FolderAnswers { get; } = new();

    /// <summary>What is typed as a name. One that the dialog would refuse fails the test; null cancels.</summary>
    public Queue<string?> NameAnswers { get; } = new();
    public Queue<bool> ConfirmAnswers { get; } = new();
    public Queue<ReplaceChoice> ReplaceAnswers { get; } = new();

    /// <summary>The texts of the name questions and confirmations, and the files asked about, in order.</summary>
    public List<string> Asked { get; } = [];

    public Task<string?> OpenFolder(string title) => Task.FromResult(Next(FolderAnswers, nameof(OpenFolder)));

    public Task<string?> AskName(string title, string initial, Func<string, string?> problem)
    {
        Asked.Add(title);
        var name = Next(NameAnswers, nameof(AskName));
        if (name is not null && problem(name) is { } found)
            throw new InvalidOperationException($"The name {name} is refused: {found}");
        return Task.FromResult(name);
    }

    public Task<bool> Confirm(string text, string action)
    {
        Asked.Add(text);
        return Task.FromResult(Next(ConfirmAnswers, nameof(Confirm)));
    }

    public Task<ReplaceChoice> AskReplace(string fileName, string folderName)
    {
        Asked.Add($"{fileName} in {folderName}");
        return Task.FromResult(Next(ReplaceAnswers, nameof(AskReplace)));
    }

    /// <summary>How the export window answers, given what it shows; null cancels.</summary>
    public Queue<Func<Bolt.Export.ExportPreview, ExportChoice?>> ExportAnswers { get; } = new();

    /// <summary>What the export windows showed, and the results said to be exported, in order.</summary>
    public List<Bolt.Export.ExportPreview> ExportShown { get; } = [];
    public List<string> Exported { get; } = [];

    public Task<ExportChoice?> AskExport(Bolt.Export.ExportPreview preview)
    {
        ExportShown.Add(preview);
        return Task.FromResult(Next(ExportAnswers, nameof(AskExport))(preview));
    }

    public Task ShowExported(string result)
    {
        Exported.Add(result);
        return Task.CompletedTask;
    }

    static T Next<T>(Queue<T> answers, string dialog) =>
        answers.Count > 0 ? answers.Dequeue() : throw new InvalidOperationException($"No answer queued for {dialog}.");
}

/// <summary>A trash that is a folder of the test: nothing reaches the system's own.</summary>
public sealed class FakeTrash(string folder) : ITrash
{
    public string Name => "Trash";

    /// <summary>When set, the trash refuses with this message.</summary>
    public string? Refusal { get; set; }

    public void Move(string path)
    {
        if (Refusal is not null)
            throw new IOException(Refusal);
        Directory.CreateDirectory(folder);
        Directory.Move(path, Path.Combine(folder, Path.GetFileName(path)));    // moves a file too
    }
}

/// <summary>One IDE under test: a temp folder for files and settings, fake dialogs, and helpers that show a
/// <see cref="MainWindow"/> and drive it through headless key and text input. Dispose deletes the folder and closes
/// </summary>
public sealed class TestIde : IDisposable
{
    public TestIde()
    {
        Folder = Path.Combine(Path.GetTempPath(), "bolt-ide-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Folder);
        Dialogs = new FakeDialogs();
        Trash = new FakeTrash(Path.Combine(Folder, ".trash"));
        Services = NewServices(Settings.Load(SettingsPath));
    }

    public string Folder { get; }
    public FakeDialogs Dialogs { get; }
    public FakeTrash Trash { get; }
    public IdeServices Services { get; }
    public string SettingsPath => Path.Combine(Folder, "ide.json");

    /// <summary>Services over this folder's settings file, no help or examples content, <see cref="Dialogs"/>, and the
    /// look given (<see cref="AppLook.Current"/> when none).</summary>
    public IdeServices NewServices(Settings settings, IReadOnlyList<ExampleEntry>? examples = null,
        IProgramLauncher? launcher = null, string? examplesFolder = null, AppLook? look = null, string? helpFolder = null,
        Bolt.Export.ExportHost? exportHost = null) => new()
    {
        Look = look ?? AppLook.Current,
        Settings = settings,
        SettingsPath = SettingsPath,
        Catalog = CommandCatalog.Default,
        Help = new HelpLibrary(null, null, CommandCatalog.Default),
        Examples = examples ?? [],
        Dialogs = Dialogs,
        Trash = Trash,
        ExecutablePath = "Bolt.Ide",
        ExecutablePrefixArgs = [],
        Launcher = launcher ?? new FakeLauncher(),   // never a real program: its window would stay open after the tests
        ExamplesFolder = examplesFolder,
        HelpFolder = helpFolder,
        ExportHost = exportHost ?? TestExport.Host(Path.Combine(Folder, ".export-tools")),
    };

    /// <summary>Writes <paramref name="text"/> as Latin-1 to a file in the folder; returns its full path.</summary>
    public string WriteFile(string name, string text)
    {
        var path = Path.Combine(Folder, name.Replace('/', Path.DirectorySeparatorChar));
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllBytes(path, System.Text.Encoding.Latin1.GetBytes(text));
        return path;
    }

    public string ReadFile(string name) => System.Text.Encoding.Latin1.GetString(File.ReadAllBytes(Path.Combine(Folder, name)));

    /// <summary>Shows a main window (headless: nothing appears on screen) over <see cref="Services"/>, or over the
    /// services given.</summary>
    public MainWindow Show(IdeServices? services = null)
    {
        var window = new MainWindow(services ?? Services);
        shown.Add(window);
        window.Show();
        Pump();
        return window;
    }

    readonly List<MainWindow> shown = [];

    /// <summary>Puts the keyboard focus in the active tab's editor.</summary>
    public static void FocusEditor(MainWindow window)
    {
        var tab = window.Documents.Active ?? throw new InvalidOperationException("No active tab.");
        Pump();
        tab.Editor.TextArea.Focus();
        Pump();
    }

    /// <summary>Types into the focused control as a user would: each character is a text input event, except '\n',
    /// which is the Enter key.</summary>
    public static void Type(MainWindow window, string text)
    {
        foreach (var c in text)
        {
            if (c == '\n')
                Press(window, Key.Enter);
            else
                window.KeyTextInput(c.ToString());
        }
        Pump();
    }

    /// <summary>The modifier of the IDE's shortcuts: Cmd on macOS, Ctrl elsewhere.</summary>
    public static RawInputModifiers Cmd => OperatingSystem.IsMacOS() ? RawInputModifiers.Meta : RawInputModifiers.Control;

    /// <summary>Presses and releases a key, with modifiers.</summary>
    public static void Press(MainWindow window, Key key, RawInputModifiers modifiers = RawInputModifiers.None)
    {
        window.KeyPress(key, modifiers, PhysicalKey.None, null);
        window.KeyRelease(key, modifiers, PhysicalKey.None, null);
        Pump();
    }

    /// <summary>Runs everything queued on the UI thread (posted work, async continuations, layout).</summary>
    public static void Pump() => Dispatcher.UIThread.RunJobs();

    /// <summary>Windows still open are left to the headless session, which ends with the test; their compile checks are
    /// stopped first, so that none finishes inside the next test (each test has its own Avalonia services).</summary>
    public void Dispose()
    {
        foreach (var window in shown)
        {
            window.ProjectPane.Stop();
            window.ProgramModel.Stop();
        }
        try { Directory.Delete(Folder, recursive: true); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }
}

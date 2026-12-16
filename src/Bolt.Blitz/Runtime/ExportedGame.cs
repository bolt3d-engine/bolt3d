using System.Globalization;
using System.Text;

namespace Bolt.Blitz;

/// <summary>What an exported game was exported with: its <c>export.json</c>, as the printed code writes it.</summary>
public sealed class ExportedGameSettings
{
    /// <summary>Names the save folder; letters, digits and <c>-</c>.</summary>
    public required string Id { get; init; }
    public required string Name { get; init; }
    public required string Version { get; init; }

    /// <summary><see cref="BlitzRunOptions.Compatibility3D"/>; false is <c>bolt run --no-compat-3d</c>.</summary>
    public bool Compat3D { get; init; } = true;

    /// <summary><see cref="BlitzRunOptions.PixelLighting"/> (<c>bolt run --pixel-lighting</c>).</summary>
    public bool PixelLighting { get; init; }

    /// <summary>"program" (the program decides), "always" (<c>--fullscreen</c>) or "never" (<c>--windowed</c>).</summary>
    public string Fullscreen { get; init; } = "program";

    /// <summary><see cref="BlitzRunOptions.RefreshRate"/>: 0 to 1000, 0 follows the monitor (<c>--refresh</c>).</summary>
    public int Refresh { get; init; } = 60;
}

/// <summary>How an exported game starts: the <c>Main</c> of the printed project calls <see cref="Run"/>. The program runs
/// as <c>bolt run --release --no-wait</c> runs it, with the settings it was exported with, from the packed <c>game</c>
/// folder, saving in the player's save folder; a runtime error is shown in the window ("The game stopped") until a key
/// is pressed and written to <c>last-error.txt</c> in the save folder. Runtime half only: nothing here needs code generation.</summary>
public static class ExportedGame
{
    internal const int ExitOk = 0, ExitRuntimeError = 2, ExitInternalError = 70;

    /// <summary>After "no display to open a window on": what a player can do about it.</summary>
    internal const string NoDisplayAdvice =
        "Start the game from a desktop session (a logged-in user; on Linux one that sets DISPLAY or WAYLAND_DISPLAY), " +
        "not from a service or a plain SSH session.";

    /// <summary>The file a runtime error is written to, in the save folder.</summary>
    internal const string ErrorFile = "last-error.txt";

    const int MaxRefresh = 1000;

    /// <summary>Runs the game once and gives the process's exit code: when it ended (End, the end of the program or the
    /// window closed), the code the program set with ExitCode, else 0; 2 after a runtime error, whatever the program set;
    /// 69 when there is no display to open the window on (<see cref="NoDisplay"/>); 70 after a fault of Bolt's own.</summary>
    /// <param name="args">The words after the app's name: the program's <c>CommandLine()</c>, joined by single spaces.</param>
    public static int Run(PrintedProgram program, ExportedGameSettings settings, string[] args) =>
        Run(program, settings, args, ExportedGameLaunch.FromProcess());

    internal static int Run(PrintedProgram program, ExportedGameSettings settings, string[] args, ExportedGameLaunch launch)
    {
        string? saveFolder = null;
        WindowHost? ownWindow = null;
        try
        {
            ArgumentNullException.ThrowIfNull(program);
            ArgumentNullException.ThrowIfNull(args);
            var fullscreen = Check(settings);
            saveFolder = SaveFolder(settings.Id, launch.Platform, launch.Environment, launch.Home);
            var gameFolder = GameFolder(launch.BaseDirectory, launch.Platform);
            var windowed = launch.Environment("BOLT_WINDOWED") == "1";
            if (launch.SetProcessDirectory && Directory.Exists(gameFolder))
                Directory.SetCurrentDirectory(gameFolder);

            var options = new BlitzRunOptions
            {
                Debug = false,
                CommandLine = string.Join(' ', args),
                WorkingDirectory = gameFolder,
                SaveFolder = saveFolder,
                RefreshRate = settings.Refresh,
                Fullscreen = windowed ? FullscreenChoice.Never : fullscreen,
                Compatibility3D = settings.Compat3D,
                PixelLighting = settings.PixelLighting,
                Mute = launch.Environment("BOLT_MUTE") == "1",
            };
            var host = launch.HostFactory?.Invoke(options) ?? (ownWindow = new WindowHost(options));
            var errorWritten = false;
            if (host is WindowHost window)
            {
                window.Transcript ??= launch.Out;
                window.WaitAtEnd = false;
                if (!windowed)
                    window.ErrorScreen = e =>
                    {
                        // Written before the screen waits, so that it is there however the player leaves.
                        WriteErrorFile(saveFolder, settings, ErrorLines(e), launch.Now());
                        errorWritten = true;
                        return [.. ErrorLines(e), "", "Press a key to close."];
                    };
            }
            options.Host = host;
            try
            {
                program.Run(options);
                return options.Control.ExitCode ?? ExitOk;
            }
            catch (BlitzRuntimeException e)
            {
                launch.Error.WriteLine(e.Message);
                if (!errorWritten)
                    WriteErrorFile(saveFolder, settings, ErrorLines(e), launch.Now());
                return ExitRuntimeError;
            }
        }
        catch (Exception e) when (NoDisplay.Means(e))
        {
            // Not a fault of the game or of Bolt, so no last-error.txt: started where no window can open (over SSH, say).
            launch.Error.WriteLine("Bolt: " + NoDisplay.Message + ". " + NoDisplayAdvice);
            launch.Error.WriteLine("  (" + e.Message + ")");
            return NoDisplay.ExitCode;
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            launch.Error.WriteLine($"Bolt: internal error: {e.GetType().Name}: {e.Message}");
            if (saveFolder is not null)
                WriteErrorFile(saveFolder, settings, ["Bolt failed", e.ToString()], launch.Now());
            return ExitInternalError;
        }
        finally
        {
            ownWindow?.Dispose();
            try { launch.Out.Flush(); }
            catch (Exception e) when (e is IOException or ObjectDisposedException) { }
        }
    }

    /// <summary>The settings checked; the fullscreen choice they name. A wrong setting is a fault of the export.</summary>
    static FullscreenChoice Check(ExportedGameSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        if (string.IsNullOrEmpty(settings.Id) || !settings.Id.All(c => char.IsAsciiLetterOrDigit(c) || c == '-'))
            throw new ArgumentException($"The game's id '{settings.Id}' must be letters, digits and '-'.", nameof(settings));
        if (settings.Refresh is < 0 or > MaxRefresh)
            throw new ArgumentException($"The game's refresh rate {settings.Refresh} is not from 0 to {MaxRefresh}.", nameof(settings));
        return settings.Fullscreen switch
        {
            "program" => FullscreenChoice.Program,
            "always" => FullscreenChoice.Always,
            "never" => FullscreenChoice.Never,
            _ => throw new ArgumentException($"The game's fullscreen setting '{settings.Fullscreen}' is not program, always or never.", nameof(settings)),
        };
    }

    /// <summary>The packed <c>game</c> folder: <c>Contents/Resources/game</c> of a Mac app whose program is in
    /// <c>Contents/MacOS</c>; <c>game</c> beside the program otherwise (Windows, Linux, a Mac program outside an app).</summary>
    /// <param name="baseDirectory">The program's folder (<see cref="AppContext.BaseDirectory"/>).</param>
    internal static string GameFolder(string baseDirectory, GamePlatform platform)
    {
        var folder = Path.TrimEndingDirectorySeparator(Path.GetFullPath(baseDirectory));
        if (platform == GamePlatform.MacOS && Path.GetFileName(folder) == "MacOS"
            && Path.GetDirectoryName(folder) is { } contents && Path.GetFileName(contents) == "Contents")
            return Path.Combine(contents, "Resources", "game");
        return Path.Combine(folder, "game");
    }

    /// <summary>The player's save folder for the game <paramref name="id"/>: <c>BOLT_SAVES</c> when it is set; else
    /// <c>~/Library/Application Support/&lt;id&gt;</c> on macOS, <c>%APPDATA%\&lt;id&gt;</c> on Windows,
    /// <c>$XDG_DATA_HOME/&lt;id&gt;</c> (when set to a full path) or <c>~/.local/share/&lt;id&gt;</c> on Linux. Not made here.</summary>
    /// <param name="environment">Reads an environment variable.</param>
    /// <param name="home">The player's home folder.</param>
    internal static string SaveFolder(string id, GamePlatform platform, Func<string, string?> environment, string home)
    {
        if (environment("BOLT_SAVES") is { Length: > 0 } saves)
            return Path.GetFullPath(saves);
        return platform switch
        {
            GamePlatform.MacOS => Path.Combine(home, "Library", "Application Support", id),
            GamePlatform.Windows => Path.Combine(environment("APPDATA") is { Length: > 0 } appData
                ? appData : Path.Combine(home, "AppData", "Roaming"), id),
            _ => Path.Combine(environment("XDG_DATA_HOME") is { Length: > 0 } data && Path.IsPathRooted(data)
                ? data : Path.Combine(home, ".local", "share"), id),
        };
    }

    /// <summary>What the error screen and <c>last-error.txt</c> say: "The game stopped", the message, and the file and line
    /// when they are known.</summary>
    internal static string[] ErrorLines(BlitzRuntimeException e) =>
        e.Position is { } p ? ["The game stopped", "", e.BlitzMessage, $"{p.File}, line {p.Line}"] : ["The game stopped", "", e.BlitzMessage];

    /// <summary>Writes <c>last-error.txt</c> in the save folder (made if needed): the lines, then the game, its version and
    /// the time. A file that cannot be written is let go: the error itself is what matters.</summary>
    static void WriteErrorFile(string saveFolder, ExportedGameSettings settings, IEnumerable<string> lines, DateTime now)
    {
        try
        {
            Directory.CreateDirectory(saveFolder);
            var text = new StringBuilder();
            foreach (var line in lines)
                text.Append(line).Append('\n');
            text.Append('\n').Append(settings.Name).Append(' ').Append(settings.Version).Append(", ")
                .Append(now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)).Append('\n');
            File.WriteAllText(Path.Combine(saveFolder, ErrorFile), text.ToString());
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or NotSupportedException or ArgumentException)
        {
        }
    }
}

/// <summary>The systems an exported game runs on, for its folders.</summary>
internal enum GamePlatform { MacOS, Windows, Linux }

/// <summary>What <see cref="ExportedGame.Run(PrintedProgram, ExportedGameSettings, string[])"/> takes from the process:
/// tests give their own.</summary>
internal sealed class ExportedGameLaunch
{
    /// <summary>The program's folder (<see cref="AppContext.BaseDirectory"/>).</summary>
    public required string BaseDirectory { get; init; }
    public required GamePlatform Platform { get; init; }
    public required Func<string, string?> Environment { get; init; }

    /// <summary>The player's home folder.</summary>
    public required string Home { get; init; }

    /// <summary>Receives a copy of Print, Write and Input.</summary>
    public required TextWriter Out { get; init; }
    public required TextWriter Error { get; init; }

    /// <summary>Makes the host from the run's options; null, or null from it: a <see cref="WindowHost"/> of the game's
    /// own. A <see cref="WindowHost"/> it gives is set up as the game's own is, and not disposed.</summary>
    public Func<BlitzRunOptions, IBlitzHost?>? HostFactory { get; init; }

    public Func<DateTime> Now { get; init; } = () => DateTime.Now;

    /// <summary>Whether the process's current directory moves to the game folder too (a game started from Finder starts in /).</summary>
    public bool SetProcessDirectory { get; init; }

    internal static ExportedGameLaunch FromProcess() => new()
    {
        BaseDirectory = AppContext.BaseDirectory,
        Platform = OperatingSystem.IsMacOS() ? GamePlatform.MacOS : OperatingSystem.IsWindows() ? GamePlatform.Windows : GamePlatform.Linux,
        Environment = System.Environment.GetEnvironmentVariable,
        Home = System.Environment.GetFolderPath(System.Environment.SpecialFolder.UserProfile),
        Out = new QuietWriter(Console.Out),
        Error = new QuietWriter(Console.Error),
        SetProcessDirectory = true,
    };
}

/// <summary>A writer that stops writing, without an error, once its stream fails: standard output of a game started
/// from a desktop may be closed or lead nowhere.</summary>
internal sealed class QuietWriter(TextWriter inner) : TextWriter
{
    bool broken;

    public override Encoding Encoding => inner.Encoding;

    public override void Write(char value) => Guard(() => inner.Write(value));
    public override void Write(string? value) => Guard(() => inner.Write(value));
    public override void Write(char[] buffer, int index, int count) => Guard(() => inner.Write(buffer, index, count));
    public override void Flush() => Guard(inner.Flush);

    void Guard(Action write)
    {
        if (broken)
            return;
        try { write(); }
        catch (Exception e) when (e is IOException or ObjectDisposedException) { broken = true; }
    }
}

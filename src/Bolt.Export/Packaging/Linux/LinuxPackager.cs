using System.Text;
using Bolt.Export.Tools;

namespace Bolt.Export.Packaging.Linux;

/// <summary>Makes a Linux app, a folder with the game's program, from an export project, on Linux.
///
/// <para>Builds with <c>dotnet publish</c> with the settings every system shares (<see cref="AppPublish.PublishArguments"/>;
/// invariant globalisation, so the app needs no ICU). <c>linux-x64</c>, or <c>linux-arm64</c> for <c>arm64</c>.</para>
///
/// <para>The app is <c>&lt;out&gt;/linux-x64/&lt;name&gt;/</c>: the program <c>&lt;id-name&gt;</c> (the game's name as
/// letters, digits and <c>-</c>: <c>cargo-hill</c>), the native libraries beside it (<c>libglfw.so.3</c>, and OpenAL Soft's
/// <c>libopenal.so</c>, which a player can replace), <c>game/</c> (the media; the game finds it beside its program),
/// the icon <c>&lt;id-name&gt;.png</c>, a <c>&lt;id-name&gt;.desktop</c> file that starts the program from wherever the
/// folder is, <c>LICENSES.txt</c> and the marker <see cref="MarkerName"/>. With .NET inside the runtime and every
/// assembly are inside the program (single-file publish).</para>
///
/// <para>Native apps need <c>clang</c> and the zlib development package (<see cref="ExportTools.NativeLinker"/>). A native
/// app runs on the Linux version it was built on or a newer one (its C library), so release builds are made on the oldest
/// system to be supported.</para>
///
/// <para>Replacing: as on macOS and Windows, the app is built in a hidden folder beside the result and swapped in only
/// when finished; an existing result is replaced only if it has the marker.</para></summary>
public sealed class LinuxPackager : IAppPackager
{
    /// <summary>The file in the app's folder that says Bolt made it: an export replaces only an app that has it.</summary>
    public const string MarkerName = "made-with-bolt.txt";

    /// <summary>The runtime identifier for a processor name (<c>x64</c>, <c>arm64</c>; null for this computer's).</summary>
    public static string RuntimeIdentifier(string? processor) => (processor?.ToLowerInvariant() ?? ExportTools.ThisProcessor()) switch
    {
        "x64" => "linux-x64",
        "arm64" => "linux-arm64",
        var other => throw new ExportException($"No processor \"{other}\" on Linux: x64 or arm64.", ExportException.Usage),
    };

    /// <summary>The folder inside <c>--out</c> for one processor: <c>linux-x64</c> or <c>linux-arm64</c>.</summary>
    public static string SystemFolder(ExportRequest request) =>
        Path.Combine(Path.GetFullPath(request.OutputFolder), RuntimeIdentifier(request.Processor));

    /// <summary>Where the app for a project goes: <c>&lt;out&gt;/linux-x64/&lt;name&gt;</c>.</summary>
    public static string AppPath(ExportProject project, ExportRequest request) =>
        Path.Combine(SystemFolder(request), FolderName(project.Settings.Name));

    /// <summary>The program's file name: the game's name as letters, digits and <c>-</c> (<c>cargo-hill</c>).</summary>
    public static string ProgramName(string name) => ExportJson.Slug(name);

    /// <summary>Whether an app folder has the marker that says Bolt made it.</summary>
    public static bool IsOurs(string app) => File.Exists(Path.Combine(app, MarkerName));

    /// <summary>A name Linux takes for the app's folder: the game's name with <c>/</c>, <c>\</c> and control characters
    /// made <c>-</c>, without leading dots and outer spaces; <c>Game</c> if nothing is left.</summary>
    public static string FolderName(string name)
    {
        var text = new StringBuilder();
        foreach (var c in name) text.Append(c is '/' or '\\' || char.IsControl(c) ? '-' : c);
        var result = text.ToString().Trim().TrimStart('.').Trim();
        return result.Length == 0 ? "Game" : result;
    }

    /// <summary>The marker's text: what made the app, and that an export may replace it.</summary>
    public static string Marker(ExportSettings settings, AppKind kind, string rid) =>
        $"""
        Made by Bolt3D's export (bolt export): {settings.Name} {settings.Version}, {(kind == AppKind.Native ? "native" : ".NET inside")}, {rid}.
        Exporting again into the same folder replaces this app. Bolt never replaces an app without this file.

        """.ReplaceLineEndings("\n");

    /// <summary>The <c>.desktop</c> file: it starts the program beside it (<c>%k</c> is the desktop file's own path, so the
    /// folder can be anywhere) and names the icon beside it. Values are escaped as the Desktop Entry specification asks.</summary>
    public static string DesktopEntry(ExportSettings settings, string program) =>
        $"""
        [Desktop Entry]
        Type=Application
        Version=1.5
        Name={DesktopValue(settings.Name)}
        Comment={DesktopValue(settings.Name)} {settings.Version}, made with Bolt3D
        Exec=sh -c 'cd "$(dirname "$1")" && exec ./{program}' sh %k
        Icon={program}
        Terminal=false
        Categories=Game;
        StartupWMClass={program}

        """.ReplaceLineEndings("\n");

    static string DesktopValue(string value) => value.Replace("\\", "\\\\", StringComparison.Ordinal)
        .Replace("\n", "\\n", StringComparison.Ordinal).Replace("\r", "\\r", StringComparison.Ordinal).Replace("\t", "\\t", StringComparison.Ordinal);

    public async Task<string> PackageAsync(ExportProject project, ExportRequest request, IProgress<string> log, CancellationToken ct)
    {
        var projectFile = Path.Combine(project.Folder, ExportProject.ProjectFileName);
        if (!File.Exists(projectFile)) throw new ExportException($"No project to build: {projectFile} is missing.", 70);
        var rid = RuntimeIdentifier(request.Processor);
        var output = SystemFolder(request);
        var app = AppPath(project, request);
        AppPublish.RefuseIfNotOurs(app, IsOurs);

        var madeOutput = !Directory.Exists(output);
        Directory.CreateDirectory(output);
        var staging = Path.Combine(output, ".bolt-export-" + Guid.NewGuid().ToString("N")[..12]);
        Directory.CreateDirectory(staging);
        var done = false;
        try
        {
            var publish = Path.Combine(staging, "publish");
            log.Report($"dotnet publish, {(request.Kind == AppKind.Native ? "native" : "with .NET inside")}, {rid}");
            var built = await ToolProcess.RunCheckedAsync(project.Dotnet, AppPublish.PublishArguments(projectFile, request.Kind, rid, publish, staging),
                "dotnet publish failed", ct, project.Folder, AppPublish.BuildEnvironment(project)).ConfigureAwait(false);
            foreach (var advisory in AppPublish.Advisories(built)) log.Report("warning: " + advisory);

            var next = Path.Combine(staging, "app");
            var program = ProgramName(project.Settings.Name);
            log.Report("making " + Path.GetFileName(app));
            Assemble(project, request.Kind, rid, publish, next, program);

            AppPublish.RefuseIfNotOurs(app, IsOurs);
            AppPublish.Swap(next, app, staging);
            done = true;
        }
        finally
        {
            try { Directory.Delete(staging, recursive: true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
            if (!done) AppPublish.RemoveIfMadeAndEmpty(output, madeOutput);
        }
        return app;
    }

    static void Assemble(ExportProject project, AppKind kind, string rid, string publish, string app, string program)
    {
        Directory.CreateDirectory(app);
        if (!File.Exists(Path.Combine(publish, "Game"))) throw new ExportException("dotnet publish made no program Game.");
        foreach (var file in Directory.EnumerateFiles(publish, "*", SearchOption.AllDirectories))
        {
            var relative = Path.GetRelativePath(publish, file);
            if (AppPublish.IsSymbols(relative)) continue;
            var target = Path.Combine(app, relative == "Game" ? program : relative);
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(file, target);
        }
        var executable = Path.Combine(app, program);
        if (!OperatingSystem.IsWindows())
            File.SetUnixFileMode(executable, File.GetUnixFileMode(executable) | UnixFileMode.UserExecute | UnixFileMode.GroupExecute | UnixFileMode.OtherExecute);

        var media = project.MediaFolder;
        AppPublish.CopyFolder(Directory.Exists(media) ? media : null, Path.Combine(app, ExportProject.MediaFolderName));
        if (File.Exists(project.LicensesFile)) File.Copy(project.LicensesFile, Path.Combine(app, ExportProject.LicensesFileName));
        if (File.Exists(project.IconFile)) File.Copy(project.IconFile, Path.Combine(app, program + ".png"));
        var desktop = Path.Combine(app, program + ".desktop");
        File.WriteAllText(desktop, DesktopEntry(project.Settings, program));
        // File managers start a .desktop file only if it may be executed.
        if (!OperatingSystem.IsWindows()) File.SetUnixFileMode(desktop, File.GetUnixFileMode(desktop) | UnixFileMode.UserExecute);
        File.WriteAllText(Path.Combine(app, MarkerName), Marker(project.Settings, kind, rid));
    }
}

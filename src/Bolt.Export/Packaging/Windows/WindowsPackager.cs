using System.Text;
using Bolt.Export.Tools;

namespace Bolt.Export.Packaging.Windows;

/// <summary>Makes a Windows app, a folder with the game's <c>.exe</c>, from an export project, on Windows.
///
/// <para>Builds with <c>dotnet publish</c> with the settings every system shares (<see cref="AppPublish.PublishArguments"/>),
/// plus a Windows program (no console window opens beside the game; standard output still reaches a pipe or file it is
/// sent to) and the icon (<c>icon.ico</c>, made from <c>icon.png</c> by <see cref="WindowsIcon"/>). The project's
/// <c>Product</c>, <c>AssemblyTitle</c> and <c>Version</c> become the executable's version information, which
/// Explorer and the task manager show. <c>win-x64</c>, or <c>win-arm64</c> for <c>arm64</c>.</para>
///
/// <para>The app is <c>&lt;out&gt;/windows-x64/&lt;name&gt;/</c>: <c>&lt;name&gt;.exe</c>, the native libraries beside it
/// (<c>glfw3.dll</c>, and OpenAL Soft's <c>soft_oal.dll</c>, which a player can replace), <c>game/</c> (the media; the
/// game finds it beside its executable), <c>LICENSES.txt</c> and the marker <see cref="MarkerName"/>. With .NET inside
/// the runtime and every assembly are inside the executable (single-file publish).</para>
///
/// <para>Native apps need Visual Studio's C++ linker, which the native compiler finds through Visual Studio's
/// <c>vcvarsall.bat</c>; Visual Studio 2026's calls <c>vswhere.exe</c> by name, so the build gets the Visual Studio
/// Installer's folder on its <c>PATH</c>.</para>
///
/// <para>Not signed: Windows' SmartScreen may warn before a downloaded app opens.</para>
///
/// <para>Replacing: as on macOS, the app is built in a hidden folder beside the result and swapped in only when
/// finished; an existing result is replaced only if it has the marker. An app that is running cannot be replaced
/// (Windows keeps its files in place): the export says so and ends with code 1, and the old app stays.</para></summary>
public sealed class WindowsPackager : IAppPackager
{
    /// <summary>The file in the app's folder that says Bolt made it: an export replaces only an app that has it.</summary>
    public const string MarkerName = "made-with-bolt.txt";

    /// <summary>The runtime identifier for a processor name (<c>x64</c>, <c>arm64</c>; null for this computer's).</summary>
    public static string RuntimeIdentifier(string? processor) => (processor?.ToLowerInvariant() ?? ExportTools.ThisProcessor()) switch
    {
        "x64" => "win-x64",
        "arm64" => "win-arm64",
        var other => throw new ExportException($"No processor \"{other}\" on Windows: x64 or arm64.", ExportException.Usage),
    };

    /// <summary>The folder inside <c>--out</c> for one processor: <c>windows-x64</c> or <c>windows-arm64</c>.</summary>
    public static string SystemFolder(ExportRequest request) =>
        Path.Combine(Path.GetFullPath(request.OutputFolder), "windows-" + RuntimeIdentifier(request.Processor)["win-".Length..]);

    /// <summary>Where the app for a project goes: <c>&lt;out&gt;/windows-x64/&lt;name&gt;</c>.</summary>
    public static string AppPath(ExportProject project, ExportRequest request) =>
        Path.Combine(SystemFolder(request), FileName(project.Settings.Name));

    /// <summary>Whether an app folder has the marker that says Bolt made it.</summary>
    public static bool IsOurs(string app) => File.Exists(Path.Combine(app, MarkerName));

    static readonly string[] DeviceNames =
        ["CON", "PRN", "AUX", "NUL", "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
         "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9"];

    /// <summary>A name Windows takes for the app's folder and executable: the game's name with <c>&lt; &gt; : " / \ | ? *</c>
    /// and control characters made <c>-</c>, without leading dots and trailing dots and spaces; a device name such as
    /// <c>CON</c> (also before a dot: <c>con.v2</c>) gets <c>-game</c> after it; <c>Game</c> if nothing is left.</summary>
    public static string FileName(string name)
    {
        var text = new StringBuilder();
        foreach (var c in name) text.Append(c is '<' or '>' or ':' or '"' or '/' or '\\' or '|' or '?' or '*' || char.IsControl(c) ? '-' : c);
        var result = text.ToString().Trim().TrimStart('.').TrimEnd('.', ' ').Trim();
        if (result.Length == 0) return "Game";
        var dot = result.IndexOf('.');
        var stem = dot < 0 ? result : result[..dot];
        return DeviceNames.Contains(stem.TrimEnd(), StringComparer.OrdinalIgnoreCase) ? result.Insert(stem.Length, "-game") : result;
    }

    /// <summary>The marker's text: what made the app, and that an export may replace it.</summary>
    public static string Marker(ExportSettings settings, AppKind kind, string rid) =>
        $"""
        Made by Bolt3D's export (bolt export): {settings.Name} {settings.Version}, {(kind == AppKind.Native ? "native" : ".NET inside")}, {rid}.
        Exporting again into the same folder replaces this app. Bolt never replaces an app without this file.

        """.ReplaceLineEndings("\r\n");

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
            if (OperatingSystem.IsWindows()) File.SetAttributes(staging, File.GetAttributes(staging) | FileAttributes.Hidden);
            var publish = Path.Combine(staging, "publish");
            var icon = Path.Combine(project.Folder, ExportProject.IconFileName);
            string? ico = null;
            if (File.Exists(icon))
            {
                ico = Path.Combine(staging, "icon.ico");
                try { WindowsIcon.Convert(icon, ico); }
                catch (Exception e) when (e is InvalidOperationException or IOException or ArgumentException)
                {
                    throw new ExportException($"The icon could not be made from {ExportProject.IconFileName}: {e.Message}", ExportException.ProgramProblem);
                }
            }
            log.Report($"dotnet publish, {(request.Kind == AppKind.Native ? "native" : "with .NET inside")}, {rid}");
            var built = await ToolProcess.RunCheckedAsync(project.Dotnet, PublishArguments(projectFile, request.Kind, rid, publish, staging, ico, AssemblyName(project.Settings.Name)),
                "dotnet publish failed", ct, project.Folder, BuildEnvironment(project)).ConfigureAwait(false);
            foreach (var advisory in AppPublish.Advisories(built)) log.Report("warning: " + advisory);

            var next = Path.Combine(staging, "app");
            log.Report("making " + Path.GetFileName(app));
            Assemble(project, request.Kind, rid, publish, next, FileName(project.Settings.Name) + ".exe", AssemblyName(project.Settings.Name) + ".exe");

            AppPublish.RefuseIfNotOurs(app, IsOurs);
            // Windows keeps a running program's files from being moved: the game, or a file of it open elsewhere.
            try { AppPublish.Swap(next, app, staging); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                throw new ExportException($"{app} could not be replaced: {e.Message.TrimEnd()} If the game is running, close it and export again.",
                    ExportException.ProgramProblem);
            }
            done = true;
        }
        finally
        {
            try { Directory.Delete(staging, recursive: true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
            if (!done) AppPublish.RemoveIfMadeAndEmpty(output, madeOutput);
        }
        return app;
    }

    /// <summary>The assembly's name for a game called <paramref name="name"/>: its file name when that is made of letters,
    /// digits, spaces and <c>- _ .</c> (the executable's version information then says <c>Cargo Hill.dll</c> as its
    /// original file name, not <c>Game.dll</c>), else <c>Game</c>: other characters are not safe in an assembly's name.</summary>
    internal static string AssemblyName(string name)
    {
        var file = FileName(name);
        return file.All(c => char.IsLetterOrDigit(c) || c is ' ' or '-' or '_' or '.') ? file : "Game";
    }

    /// <summary>The arguments of <c>dotnet publish</c>: the shared ones, a Windows program, the icon if there is one and,
    /// when <paramref name="assemblyName"/> is given, the assembly's name.</summary>
    internal static List<string> PublishArguments(string projectFile, AppKind kind, string rid, string publish, string staging, string? ico,
        string? assemblyName = null)
    {
        var arguments = AppPublish.PublishArguments(projectFile, kind, rid, publish, staging);
        arguments.Add("-p:OutputType=WinExe");
        if (assemblyName is not null && assemblyName != "Game") arguments.Add("-p:AssemblyName=" + AppPublish.MsBuildEscape(assemblyName));
        if (ico is not null) arguments.Add("-p:ApplicationIcon=" + AppPublish.MsBuildEscape(ico));
        return arguments;
    }

    /// <summary>The shared build environment, with the Visual Studio Installer's folder (where <c>vswhere.exe</c> is)
    /// first on the <c>PATH</c> when it is there.</summary>
    internal static Dictionary<string, string> BuildEnvironment(ExportProject project)
    {
        var environment = AppPublish.BuildEnvironment(project);
        var installer = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Microsoft Visual Studio", "Installer");
        if (OperatingSystem.IsWindows() && Directory.Exists(installer))
        {
            var path = environment.TryGetValue("PATH", out var own) ? own : Environment.GetEnvironmentVariable("PATH") ?? "";
            environment["PATH"] = installer + Path.PathSeparator + path;
        }
        return environment;
    }

    static void Assemble(ExportProject project, AppKind kind, string rid, string publish, string app, string executable, string built)
    {
        Directory.CreateDirectory(app);
        if (!File.Exists(Path.Combine(publish, built))) throw new ExportException($"dotnet publish made no executable {built}.");
        foreach (var file in Directory.EnumerateFiles(publish, "*", SearchOption.AllDirectories))
        {
            var relative = Path.GetRelativePath(publish, file);
            if (AppPublish.IsSymbols(relative)) continue;
            var target = Path.Combine(app, relative.Equals(built, StringComparison.OrdinalIgnoreCase) ? executable : relative);
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(file, target);
        }

        var media = project.MediaFolder;
        AppPublish.CopyFolder(Directory.Exists(media) ? media : null, Path.Combine(app, ExportProject.MediaFolderName));
        if (File.Exists(project.LicensesFile)) File.Copy(project.LicensesFile, Path.Combine(app, ExportProject.LicensesFileName));
        File.WriteAllText(Path.Combine(app, MarkerName), Marker(project.Settings, kind, rid));
    }
}

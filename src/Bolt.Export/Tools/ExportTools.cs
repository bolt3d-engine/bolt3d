using System.Text;
using System.Diagnostics;
using Bolt.Export.Packaging;

namespace Bolt.Export.Tools;

/// <summary>Where the export tools live and what building with them needs.</summary>
public static class ExportTools
{
    /// <summary>Bolt's own data folder, where its installer puts it: <c>~/Library/Application Support/Bolt3D</c>,
    /// <c>$XDG_DATA_HOME/bolt3d</c> (or <c>~/.local/share/bolt3d</c>), <c>%LOCALAPPDATA%\Programs\Bolt3D</c>.</summary>
    public static string BoltDataFolder(Func<string, string?> environment)
    {
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        if (OperatingSystem.IsWindows())
            return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "Bolt3D");
        if (OperatingSystem.IsMacOS()) return Path.Combine(home, "Library", "Application Support", "Bolt3D");
        var share = environment("XDG_DATA_HOME") is { Length: > 0 } xdg ? xdg : Path.Combine(home, ".local", "share");
        return Path.Combine(share, "bolt3d");
    }

    /// <summary>The <c>export-tools</c> folder: <c>BOLT_EXPORT_TOOLS</c> if set, else in Bolt's data folder, so that
    /// uninstalling Bolt removes it. The computer's own .NET is never changed.</summary>
    public static string DefaultFolder(Func<string, string?> environment) =>
        environment("BOLT_EXPORT_TOOLS") is { Length: > 0 } own ? Path.GetFullPath(own) : Path.Combine(BoltDataFolder(environment), "export-tools");

    /// <summary>The NuGet packages folder inside the tools folder.</summary>
    public static string PackagesFolder(string toolsFolder) => Path.Combine(toolsFolder, "packages");

    /// <summary>The environment to run an SDK's <c>dotnet</c> with: its root, the packages folder, and quiet.</summary>
    public static Dictionary<string, string> DotnetEnvironment(DotnetSdk sdk, string toolsFolder) => new()
    {
        ["DOTNET_ROOT"] = sdk.Root,
        ["NUGET_PACKAGES"] = PackagesFolder(toolsFolder),
        ["DOTNET_CLI_TELEMETRY_OPTOUT"] = "1",
        ["DOTNET_NOLOGO"] = "1",
        ["DOTNET_SKIP_FIRST_TIME_EXPERIENCE"] = "1",
        ["DOTNET_GENERATE_ASPNET_CERTIFICATE"] = "false",
        ["DOTNET_ADD_GLOBAL_TOOLS_TO_PATH"] = "false",
        ["MSBUILDDISABLENODEREUSE"] = "1",
    };

    /// <summary>The marker that the packages for <paramref name="kind"/> on <paramref name="runtime"/> were fetched with
    /// SDK <paramref name="sdkVersion"/>; after that exporting works offline.</summary>
    public static string PackagesMarker(string toolsFolder, string sdkVersion, AppKind kind, string runtime) =>
        Path.Combine(PackagesFolder(toolsFolder), $".ready-{sdkVersion}-{(kind == AppKind.Native ? "native" : "dotnet-inside")}-{runtime}");

    /// <summary>What exporting <paramref name="kind"/> for <paramref name="runtime"/> must download first, as one phrase
    /// ("Microsoft's .NET 10.0 SDK (about 300 MB to download), and ..."); null when <paramref name="sdk"/> is there and
    /// its packages were fetched.</summary>
    public static string? ToDownload(DotnetSdk? sdk, string toolsFolder, AppKind kind, string runtime)
    {
        if (sdk is not null && File.Exists(PackagesMarker(toolsFolder, sdk.Version, kind, runtime))) return null;
        var what = new List<string>();
        if (sdk is null) what.Add("Microsoft's .NET 10.0 SDK (about 300 MB to download)");
        what.Add(kind == AppKind.Native
            ? $"the native compiler's packages for {runtime} from nuget.org (about 100 MB)"
            : $"the .NET runtime packages for {runtime} from nuget.org (about 50 MB)");
        return string.Join(", and ", what);
    }

    /// <summary>The processor of this computer as <c>--processor</c> names it: <c>arm64</c> or <c>x64</c> (others by
    /// .NET's name, in lower case).</summary>
    public static string ThisProcessor() => System.Runtime.InteropServices.RuntimeInformation.OSArchitecture switch
    {
        System.Runtime.InteropServices.Architecture.Arm64 => "arm64",
        System.Runtime.InteropServices.Architecture.X64 => "x64",
        var other => other.ToString().ToLowerInvariant(),
    };

    /// <summary>The system's name for messages: "macOS", "Windows", "Linux".</summary>
    public static string SystemName => OperatingSystem.IsMacOS() ? "macOS" : OperatingSystem.IsWindows() ? "Windows" : "Linux";

    /// <summary>Whether the linker that native apps need is here, and if not, how to get it.</summary>
    public static (bool Found, string Needed, string HowToGet) NativeLinker()
    {
        if (OperatingSystem.IsMacOS())
            return (Run("xcode-select", "-p") is { } path && Directory.Exists(path.Trim()),
                "Xcode's command line tools", "Install them with: xcode-select --install (full Xcode is not needed)");
        if (OperatingSystem.IsWindows())
            return (VisualStudioCppFound(), "Visual Studio Build Tools with \"Desktop development with C++\"",
                "Install them from https://visualstudio.microsoft.com/downloads/ (Tools for Visual Studio, Build Tools)");
        return (LinuxCompilerFound(Run) && LinuxZlibFound(File.Exists),
            "a C compiler (clang, or gcc) and the zlib development package",
            "Install them with your package manager: sudo apt install clang zlib1g-dev (Debian, Ubuntu), or sudo dnf install clang zlib-devel (Fedora)");
    }

    /// <summary>Linux: the native compiler links with <c>clang</c>, and uses <c>gcc</c> when there is no <c>clang</c>.</summary>
    internal static bool LinuxCompilerFound(Func<string, string[], string?> run) =>
        run("clang", ["--version"]) is not null || run("gcc", ["--version"]) is not null;

    /// <summary>Linux: the zlib development files the native compiler links with (<c>zlib.h</c>; zlib1g-dev, zlib-devel or
    /// zlib-ng-compat-devel install it).</summary>
    internal static bool LinuxZlibFound(Func<string, bool> exists) =>
        exists("/usr/include/zlib.h") || exists("/usr/local/include/zlib.h");

    static bool VisualStudioCppFound()
    {
        var vswhere = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Microsoft Visual Studio", "Installer", "vswhere.exe");
        if (!File.Exists(vswhere)) return false;
        var found = Run(vswhere, "-latest", "-products", "*", "-requires", "Microsoft.VisualStudio.Component.VC.Tools.x86.x64", "-property", "installationPath");
        return !string.IsNullOrWhiteSpace(found);
    }

    /// <summary>Runs a program and gives its standard output, or null if it cannot start or fails.</summary>
    static string? Run(string program, params string[] arguments)
    {
        try
        {
            var start = new ProcessStartInfo(program) { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false };
            foreach (var argument in arguments) start.ArgumentList.Add(argument);
            using var process = Process.Start(start);
            if (process is null) return null;
            var output = process.StandardOutput.ReadToEndAsync();
            _ = process.StandardError.ReadToEndAsync();
            if (!process.WaitForExit(20_000))
            {
                process.Kill();
                return null;
            }
            return process.ExitCode == 0 ? output.Result : null;
        }
        catch (Exception e) when (e is System.ComponentModel.Win32Exception or IOException or InvalidOperationException)
        {
            return null;
        }
    }
}

/// <summary>Runs the command-line tools an export needs (dotnet, sips, iconutil, codesign): arguments passed one by one,
/// standard input closed, the process tree killed on cancellation.</summary>
public static class ToolProcess
{
    /// <summary>Variables a parent build or test host sets that would point a child <c>dotnet</c> at another SDK's
    /// MSBuild; they are never passed on.</summary>
    static readonly string[] ParentBuildVariables =
        ["MSBUILD_EXE_PATH", "MSBuildExtensionsPath", "MSBuildSDKsPath", "MSBuildLoadMicrosoftTargetsReadOnly"];

    /// <summary>Runs <paramref name="program"/> in <paramref name="folder"/> with <paramref name="environment"/> added to the
    /// process's own; every line of output goes to <paramref name="log"/>. Gives the exit code; cancelling kills it.
    /// A program that cannot be started is an <see cref="ExportException"/> (exit code 3).</summary>
    public static async Task<int> RunAsync(string program, IEnumerable<string> arguments, string folder,
        IReadOnlyDictionary<string, string> environment, IProgress<string> log, CancellationToken ct)
    {
        var start = new ProcessStartInfo(program)
        {
            WorkingDirectory = folder, UseShellExecute = false,
            RedirectStandardOutput = true, RedirectStandardError = true, RedirectStandardInput = true,
        };
        foreach (var argument in arguments) start.ArgumentList.Add(argument);
        foreach (var name in ParentBuildVariables) start.Environment.Remove(name);
        foreach (var (name, value) in environment) start.Environment[name] = value;
        using var process = new Process { StartInfo = start };
        process.OutputDataReceived += (_, e) => { if (e.Data is not null) log.Report(e.Data); };
        process.ErrorDataReceived += (_, e) => { if (e.Data is not null) log.Report(e.Data); };
        try { process.Start(); }
        catch (System.ComponentModel.Win32Exception e)
        {
            throw new ExportException($"{Path.GetFileName(program)} could not be started: {e.Message}");
        }
        process.StandardInput.Close();
        process.BeginOutputReadLine();
        process.BeginErrorReadLine();
        try { await process.WaitForExitAsync(ct).ConfigureAwait(false); }
        catch (OperationCanceledException)
        {
            try { process.Kill(entireProcessTree: true); }
            catch (InvalidOperationException) { }
            throw;
        }
        process.WaitForExit();   // the output events have all arrived
        return process.ExitCode;
    }

    /// <summary>Runs <paramref name="program"/> and gives its output (standard output and error, in order). One that
    /// cannot be started or exits with anything but 0 is an <see cref="ExportException"/> with exit code 3, whose message
    /// starts with <paramref name="what"/> ("dotnet publish failed") and shows the tool's errors.</summary>
    public static async Task<string> RunCheckedAsync(string program, IEnumerable<string> arguments, string what, CancellationToken ct,
        string? folder = null, IReadOnlyDictionary<string, string>? environment = null)
    {
        var output = new StringBuilder();
        var log = new Collect(output);
        int code;
        try
        {
            code = await RunAsync(program, arguments, folder ?? Directory.GetCurrentDirectory(), environment ?? new Dictionary<string, string>(),
                log, ct).ConfigureAwait(false);
        }
        catch (ExportException e)
        {
            throw new ExportException($"{what}: {e.Message}");
        }
        string text;
        lock (output) text = output.ToString();
        if (code != 0) throw new ExportException($"{what} (exit code {code}):\n{Errors(text)}");
        return text;
    }

    sealed class Collect(StringBuilder output) : IProgress<string>
    {
        public void Report(string value) { lock (output) output.Append(value).Append('\n'); }
    }

    /// <summary>What an error message shows of a failed tool's output: its error lines (MSBuild's <c>: error </c>), each
    /// once, or else its last lines.</summary>
    internal static string Errors(string text)
    {
        var lines = text.Split('\n', StringSplitOptions.TrimEntries).Where(l => l.Length > 0).ToArray();
        var errors = lines.Where(l => l.Contains(": error ", StringComparison.Ordinal)).Distinct(StringComparer.Ordinal).Take(10).ToArray();
        return string.Join("\n", errors.Length > 0 ? errors : lines.Skip(Math.Max(0, lines.Length - 10)));
    }
}

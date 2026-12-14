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
        return (Run("clang", "--version") is not null,
            "clang and the zlib development package", "Install them with your package manager, for example: sudo apt install clang zlib1g-dev");
    }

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

/// <summary>Runs a program (usually <c>dotnet</c>) and passes each line it writes to a log.</summary>
public static class ToolProcess
{
    /// <summary>Runs <paramref name="program"/> in <paramref name="folder"/> with <paramref name="environment"/> added to the
    /// process's own; every line of output goes to <paramref name="log"/>. Gives the exit code; cancelling kills it.</summary>
    public static async Task<int> RunAsync(string program, IEnumerable<string> arguments, string folder,
        IReadOnlyDictionary<string, string> environment, IProgress<string> log, CancellationToken ct)
    {
        var start = new ProcessStartInfo(program)
        {
            WorkingDirectory = folder, UseShellExecute = false,
            RedirectStandardOutput = true, RedirectStandardError = true, RedirectStandardInput = true,
        };
        foreach (var argument in arguments) start.ArgumentList.Add(argument);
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
        return process.ExitCode;
    }
}

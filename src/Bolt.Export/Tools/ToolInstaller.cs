using Bolt.Export.Packaging;

namespace Bolt.Export.Tools;

/// <summary>Fetches the export tools. Only ever called after the maker said yes (or gave <c>--get-tools</c>).</summary>
public interface IToolInstaller
{
    /// <summary>Installs the newest .NET 10.0 SDK into <paramref name="dotnetFolder"/>.</summary>
    Task InstallSdkAsync(string dotnetFolder, string processor, IProgress<string> log, CancellationToken ct);

    /// <summary>Fetches the NuGet packages that publishing <paramref name="kind"/> for <paramref name="runtime"/> needs
    /// into the tools folder's packages folder.</summary>
    Task RestorePackagesAsync(DotnetSdk sdk, string toolsFolder, AppKind kind, string runtime, IProgress<string> log, CancellationToken ct);
}

/// <summary>The real installer: Microsoft's own install script for the SDK, nuget.org for the packages.</summary>
public sealed class MicrosoftToolInstaller : IToolInstaller
{
    public const string ScriptUrlUnix = "https://dot.net/v1/dotnet-install.sh", ScriptUrlWindows = "https://dot.net/v1/dotnet-install.ps1";

    public async Task InstallSdkAsync(string dotnetFolder, string processor, IProgress<string> log, CancellationToken ct)
    {
        var work = Path.Combine(Path.GetTempPath(), "bolt-export-" + Guid.NewGuid().ToString("N")[..8]);
        Directory.CreateDirectory(work);
        try
        {
            var windows = OperatingSystem.IsWindows();
            var script = Path.Combine(work, windows ? "dotnet-install.ps1" : "dotnet-install.sh");
            log.Report("Downloading Microsoft's .NET install script");
            using (var http = new HttpClient { Timeout = TimeSpan.FromMinutes(2) })
            {
                try { await File.WriteAllBytesAsync(script, await http.GetByteArrayAsync(windows ? ScriptUrlWindows : ScriptUrlUnix, ct).ConfigureAwait(false), ct).ConfigureAwait(false); }
                catch (HttpRequestException e) { throw new ExportException($"Microsoft's .NET install script could not be downloaded: {e.Message}"); }
            }
            log.Report($"Installing the .NET 10.0 SDK into {dotnetFolder}");
            Directory.CreateDirectory(dotnetFolder);
            string program;
            string[] arguments;
            if (windows)
            {
                program = "powershell.exe";
                arguments = ["-NoProfile", "-NonInteractive", "-ExecutionPolicy", "Bypass", "-File", script,
                    "-Channel", "10.0", "-Architecture", processor, "-InstallDir", dotnetFolder, "-NoPath"];
            }
            else
            {
                program = "/bin/bash";
                arguments = [script, "--channel", "10.0", "--architecture", processor, "--install-dir", dotnetFolder, "--no-path"];
            }
            var code = await ToolProcess.RunAsync(program, arguments, work, new Dictionary<string, string>(), log, ct).ConfigureAwait(false);
            if (code != 0) throw new ExportException($"Microsoft's .NET install script failed (exit code {code}).");
        }
        finally
        {
            try { Directory.Delete(work, recursive: true); }
            catch (IOException) { }
        }
    }

    public async Task RestorePackagesAsync(DotnetSdk sdk, string toolsFolder, AppKind kind, string runtime, IProgress<string> log, CancellationToken ct)
    {
        // A project of nothing, restored with the same settings the packager publishes with, brings the packages the
        // kind needs (the native compiler, or the runtime and the trimmer) into the tools folder.
        var work = Path.Combine(toolsFolder, "work", Guid.NewGuid().ToString("N")[..8]);
        Directory.CreateDirectory(work);
        try
        {
            File.WriteAllText(Path.Combine(work, "Fetch.csproj"), """
                <Project Sdk="Microsoft.NET.Sdk">
                  <PropertyGroup>
                    <OutputType>Exe</OutputType>
                    <TargetFramework>net10.0</TargetFramework>
                    <InvariantGlobalization>true</InvariantGlobalization>
                  </PropertyGroup>
                </Project>
                """);
            string[] settings = kind == AppKind.Native
                ? ["-p:PublishAot=true"]
                : ["-p:SelfContained=true", "-p:PublishTrimmed=true"];
            var code = await ToolProcess.RunAsync(sdk.Dotnet, ["restore", "Fetch.csproj", "-r", runtime, .. settings],
                work, ExportTools.DotnetEnvironment(sdk, toolsFolder), log, ct).ConfigureAwait(false);
            if (code != 0) throw new ExportException($"The packages for {runtime} could not be fetched from nuget.org (dotnet restore exit code {code}).");
        }
        finally
        {
            try { Directory.Delete(work, recursive: true); }
            catch (IOException) { }
        }
    }
}

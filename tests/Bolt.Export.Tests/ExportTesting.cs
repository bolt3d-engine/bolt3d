using Bolt.Export.Packaging;
using Bolt.Export.Tools;

namespace Bolt.Export.Tests;

/// <summary>A new, empty folder under the system's temporary folder, deleted at the end.</summary>
sealed class TempFolder : IDisposable
{
    public string Path { get; } = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "bolt-export-tests", Guid.NewGuid().ToString("N")[..10]);

    public TempFolder() => Directory.CreateDirectory(Path);

    public string File(string relative, string text = "x")
    {
        var full = System.IO.Path.Combine(Path, relative.Replace('/', System.IO.Path.DirectorySeparatorChar));
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(full)!);
        System.IO.File.WriteAllText(full, text);
        return full;
    }

    public string Folder(string relative)
    {
        var full = System.IO.Path.Combine(Path, relative.Replace('/', System.IO.Path.DirectorySeparatorChar));
        Directory.CreateDirectory(full);
        return full;
    }

    public void Dispose()
    {
        try { Directory.Delete(Path, recursive: true); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }
}

/// <summary>A .NET SDK made of empty files, as <see cref="SdkFinder"/> recognises one.</summary>
static class FakeSdk
{
    public static string Make(string root, params string[] versions)
    {
        Directory.CreateDirectory(root);
        File.WriteAllText(Path.Combine(root, OperatingSystem.IsWindows() ? "dotnet.exe" : "dotnet"), "");
        foreach (var version in versions)
        {
            var folder = Path.Combine(root, "sdk", version);
            Directory.CreateDirectory(folder);
            File.WriteAllText(Path.Combine(folder, "dotnet.dll"), "");
        }
        return root;
    }
}

/// <summary>Records what it is asked to install; installing the SDK makes a fake one.</summary>
sealed class FakeInstaller : IToolInstaller
{
    public readonly List<string> Calls = [];

    public Task InstallSdkAsync(string dotnetFolder, string processor, IProgress<string> log, CancellationToken ct)
    {
        Calls.Add("sdk " + processor);
        FakeSdk.Make(dotnetFolder, "10.0.301");
        log.Report("installed");
        return Task.CompletedTask;
    }

    public Task RestorePackagesAsync(DotnetSdk sdk, string toolsFolder, AppKind kind, string runtime, IProgress<string> log, CancellationToken ct)
    {
        Calls.Add($"packages {sdk.Version} {kind} {runtime}");
        return Task.CompletedTask;
    }
}

/// <summary>Records the project and request, and makes a small result folder.</summary>
sealed class FakePackager(Func<ExportProject, ExportRequest, string>? package = null) : IAppPackager
{
    public ExportProject? Project;
    public ExportRequest? Request;
    public readonly List<string> ProjectFiles = [];

    public Task<string> PackageAsync(ExportProject project, ExportRequest request, IProgress<string> log, CancellationToken ct)
    {
        Project = project;
        Request = request;
        foreach (var file in Directory.EnumerateFiles(project.Folder, "*", SearchOption.AllDirectories))
            ProjectFiles.Add(Path.GetRelativePath(project.Folder, file).Replace('\\', '/'));
        if (package is not null) return Task.FromResult(package(project, request));
        var result = Path.Combine(request.OutputFolder, "test-" + request.Processor, project.Settings.Name);
        Directory.CreateDirectory(result);
        File.WriteAllText(Path.Combine(result, "app"), "app");
        return Task.FromResult(result);
    }
}

/// <summary>Runs <c>bolt export</c> in the test, with a fake SDK and fakes for everything that would download or build.</summary>
sealed class ExportRun : IDisposable
{
    public readonly TempFolder Tools = new();
    public readonly FakeInstaller Installer = new();
    public FakePackager Packager = new();
    public bool Interactive;
    public string Answer = "";
    public bool LinkerFound = true;
    public string? Home;
    public string Stdout = "", Stderr = "";
    public List<string> SdkRoots;

    public ExportRun()
    {
        SdkRoots = [FakeSdk.Make(Path.Combine(Tools.Path, "fake-dotnet"), "10.0.300")];
    }

    /// <summary>Makes the packages for every kind look fetched for the fake SDK.</summary>
    public ExportRun WithPackages(string version = "10.0.300")
    {
        foreach (var kind in new[] { AppKind.Native, AppKind.DotnetInside })
            foreach (var processor in new[] { "arm64", "x64" })
            {
                var runtime = new ExportRequest { Kind = kind, Processor = processor, OutputFolder = "" }.RuntimeIdentifier;
                var marker = ExportTools.PackagesMarker(Tools.Path, version, kind, runtime);
                Directory.CreateDirectory(Path.GetDirectoryName(marker)!);
                File.WriteAllText(marker, "");
            }
        return this;
    }

    public int Run(params string[] args)
    {
        var stdout = new StringWriter();
        var stderr = new StringWriter();
        var host = new ExportHost
        {
            Interactive = Interactive,
            ToolsFolder = Tools.Path,
            SdkRoots = SdkRoots,
            NativeLinker = () => (LinkerFound, "Xcode's command line tools", "Install them with: xcode-select --install"),
            Installer = Installer,
            Packager = Packager,
            HomeFolder = Home,
            AskGit = false,
            Environment = name => name == "BOLT_TRACE" ? null : Environment.GetEnvironmentVariable(name),
        };
        var code = ExportCommand.Run(args, new StringReader(Answer + "\n"), stdout, stderr, host);
        Stdout = stdout.ToString();
        Stderr = stderr.ToString();
        return code;
    }

    public void Dispose() => Tools.Dispose();
}

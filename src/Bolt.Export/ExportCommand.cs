using System.Diagnostics.CodeAnalysis;
using Bolt.Blitz;
using Bolt.Export.Packaging;
using Bolt.Export.Packing;
using Bolt.Export.Tools;

namespace Bolt.Export;

/// <summary>What <c>bolt export</c> uses from the computer it runs on; tests replace parts of it.</summary>
public sealed class ExportHost
{
    /// <summary>Whether somebody can answer a question on standard input.</summary>
    public bool Interactive { get; init; }

    public Func<string, string?> Environment { get; init; } = System.Environment.GetEnvironmentVariable;

    /// <summary>The <c>export-tools</c> folder; null: <see cref="ExportTools.DefaultFolder"/>.</summary>
    public string? ToolsFolder { get; init; }

    /// <summary>Where to look for a .NET SDK; null: <see cref="SdkFinder.Roots"/>.</summary>
    public IReadOnlyList<string>? SdkRoots { get; init; }

    /// <summary>The folder of the installed Bolt libraries; null: the folder <c>Bolt.Blitz.dll</c> was loaded from.</summary>
    public string? Libraries { get; init; }

    public Func<(bool Found, string Needed, string HowToGet)> NativeLinker { get; init; } = ExportTools.NativeLinker;
    public IToolInstaller Installer { get; init; } = new MicrosoftToolInstaller();
    public IAppPackager Packager { get; init; } = AppPackagers.ForThisSystem();

    /// <summary>The maker's home folder, never packed whole; null: the user's.</summary>
    public string? HomeFolder { get; init; }

    /// <summary>This computer's processor, as <c>--processor</c> names it; null: <see cref="ExportTools.ThisProcessor"/>.</summary>
    public string? Processor { get; init; }

    /// <summary>Whether to ask git which packed files it ignores.</summary>
    public bool AskGit { get; init; } = true;

    /// <summary>The folder for the C# project while it is built; null: a new folder in the system's temporary folder.</summary>
    public string? WorkFolder { get; init; }
}

/// <summary><c>bolt export</c>: checks the program, packs its media, makes sure the tools are there, writes the C# project
/// and hands it to the packager. Exit codes: 0 done, 1 the program does not compile or a file or the folder is not
/// right, 3 a tool is missing or failed, 64 bad options, 70 a fault in Bolt.</summary>
public static class ExportCommand
{
    public const int ExitOk = 0, ExitInternalError = 70, ExitInterrupted = 130;

    const int Column = 14;

    /// <summary>The line about what players will see on macOS, for an app signed ad hoc and for one signed with the
    /// maker's identity.</summary>
    public const string UnsignedNote = "Not signed: other Macs will warn before opening it. See \"Signing\" in the export guide.";
    public const string SignedNote = "Signed with {0}. To open without a warning on other Macs it must also be notarised: see \"Signing\" in the export guide.";

    /// <summary>Runs <c>bolt export</c> with the words after <c>export</c>.</summary>
    [RequiresDynamicCode(CompilingHalf.Message)]
    [RequiresUnreferencedCode(CompilingHalf.Message)]
    public static int Run(IReadOnlyList<string> args, TextReader stdin, TextWriter stdout, TextWriter stderr, ExportHost? host = null,
        CancellationToken ct = default)
    {
        host ??= new ExportHost();
        try { return Execute(args, stdin, stdout, stderr, host, ct).GetAwaiter().GetResult(); }
        catch (ExportException e)
        {
            stderr.WriteLine("bolt: " + e.Message);
            return e.ExitCode;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            stderr.WriteLine("bolt: " + e.Message);
            return ExportException.ProgramProblem;
        }
        catch (OperationCanceledException)
        {
            stderr.WriteLine("bolt: the export was stopped.");
            return ExitInterrupted;
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            stderr.WriteLine($"bolt: internal error: {e.GetType().Name}: {e.Message}");
            if (host.Environment("BOLT_TRACE") == "1") stderr.WriteLine(e.ToString());
            else stderr.WriteLine("Set the environment variable BOLT_TRACE=1 to see the stack trace.");
            return ExitInternalError;
        }
        finally
        {
            stdout.Flush();
        }
    }

    static void Step(TextWriter stdout, string label, string text) => stdout.WriteLine(label.PadRight(Column) + text);

    [RequiresDynamicCode(CompilingHalf.Message)]
    [RequiresUnreferencedCode(CompilingHalf.Message)]
    static async Task<int> Execute(IReadOnlyList<string> args, TextReader stdin, TextWriter stdout, TextWriter stderr, ExportHost host,
        CancellationToken ct)
    {
        var arguments = ExportArguments.Parse(args);
        if (arguments.Help)
        {
            stdout.WriteLine("Usage:\n" + ExportArguments.Usage + "\n" + ExportArguments.HelpText);
            return ExitOk;
        }
        if (arguments.Error is { } error) return Usage(stderr, error);

        var kind = arguments.DotnetInside ? AppKind.DotnetInside : AppKind.Native;
        var thisProcessor = host.Processor ?? ExportTools.ThisProcessor();
        var processor = arguments.Processor ?? thisProcessor;
        if (kind == AppKind.Native && processor != thisProcessor && !OperatingSystem.IsMacOS())
            return Usage(stderr, $"--processor {processor} works for native apps only on macOS for now; " +
                "give --dotnet-inside to make an app with .NET inside for it");
        if (arguments.Sign is not null && !OperatingSystem.IsMacOS()) return Usage(stderr, "--sign is for macOS only");
        var toolsFolder = host.ToolsFolder ?? ExportTools.DefaultFolder(host.Environment);
        var request = new ExportRequest { Kind = kind, Processor = processor, OutputFolder = "", SignIdentity = arguments.Sign };

        if (arguments.File is null) return await GetTools(stdin, stdout, stderr, host, kind, request.RuntimeIdentifier, toolsFolder, thisProcessor, ct);

        var file = Path.GetFullPath(arguments.File);
        if (!File.Exists(file)) throw new ExportException($"file not found: {file}", ExportException.ProgramProblem);
        if (!file.EndsWith(".bb", StringComparison.OrdinalIgnoreCase))
            throw new ExportException($"{Path.GetFileName(file)} is not a Blitz program (.bb)", ExportException.ProgramProblem);
        var folder = Path.GetDirectoryName(file)!;
        var output = Path.GetFullPath(arguments.Out ?? Path.Combine(folder, "export"));
        request = request with { OutputFolder = output };

        // The settings file: read and checked, or made for the first export.
        var settingsPath = Path.Combine(folder, ExportJson.FileName);
        var created = !File.Exists(settingsPath);
        var settings = created ? ExportJson.Default(file) : ExportJson.Read(settingsPath);
        if (SettingsProblem(settings, file, folder) is { } problem) throw new ExportException(problem, ExportException.ProgramProblem);
        var icon = settings.Icon is null ? null : Path.GetFullPath(Path.Combine(folder, settings.Icon));

        // Checking: the program compiles, as bolt run --release compiles it.
        PrintedSource printed;
        try { printed = BlitzPrinter.PrintFile(file); }
        catch (BlitzCompileException e)
        {
            stderr.WriteLine(e.Message);
            return ExportException.ProgramProblem;
        }
        Step(stdout, "Checking", "ok");
        foreach (var name in printed.CommandsMissing.Select(ProperName).Order(StringComparer.OrdinalIgnoreCase))
            stdout.WriteLine("missing: " + name);
        if (printed.CommandsMissing.Count > 0)
            stderr.WriteLine("warning: the commands listed as missing are not in Bolt yet: the game stops if it reaches one.");
        foreach (var warning in FixedPaths.Find(printed.Files.Select(f => (Path.GetFullPath(Path.Combine(folder, f)), f))))
            stderr.WriteLine("warning: " + warning);

        // Packing.
        var pack = MediaPacker.Collect(folder, new PackOptions
        {
            Exclude = settings.Exclude,
            ExcludeFolders = [output],
            AllowLarge = arguments.AllowLarge,
            HomeFolder = host.HomeFolder,
            AskGit = host.AskGit,
        });
        Step(stdout, "Packing", $"{pack.Files.Count} {(pack.Files.Count == 1 ? "file" : "files")}, {Sizes.Format(pack.Size)} of media");
        foreach (var warning in pack.Warnings) stderr.WriteLine("warning: " + warning);
        if (arguments.List)
        {
            foreach (var packed in pack.Files) stdout.WriteLine($"  {packed.Name}  ({Sizes.Format(packed.Size)})");
            return ExitOk;
        }

        if (created)
        {
            File.WriteAllText(settingsPath, ExportJson.Format(settings));
            Step(stdout, "Settings", $"wrote {ExportJson.FileName}: {settings.Settings.Name} {settings.Settings.Version}, id {settings.Settings.Id}, Bolt's icon. " +
                "Change the name, version and icon there; keep the id once the game is given to anyone, or players' saves are lost.");
        }

        // The tools.
        var sdk = await EnsureTools(stdin, stdout, stderr, host, kind, request.RuntimeIdentifier, toolsFolder, thisProcessor, getTools: arguments.GetTools, ct);
        if (arguments.GetTools)
        {
            Step(stdout, "Tools", $"ready: .NET SDK {sdk.Version}");
            return ExitOk;
        }
        Step(stdout, "Tools", $".NET SDK {sdk.Version}");

        // The C# project, then the packager.
        var s = settings.Settings;
        Step(stdout, "Compiling", $"{s.Name} {s.Version}, {(kind == AppKind.Native ? "native" : "with .NET inside")}, {SystemAndProcessor(processor)}");
        var work = host.WorkFolder ?? Path.Combine(Path.GetTempPath(), "bolt-export-" + Guid.NewGuid().ToString("N")[..8], ExportJson.Slug(s.Name));
        var ownWork = host.WorkFolder is null;
        if (Directory.Exists(work) && Directory.EnumerateFileSystemEntries(work).Any())
            throw new ExportException($"The working folder {work} is not empty.", ExitInternalError);
        try
        {
            ProjectWriter.Write(work, printed, s, pack, icon, host.Libraries ?? LibrariesFolder());
            var project = new ExportProject
            {
                Folder = Path.GetFullPath(work), Settings = s, Dotnet = sdk.Dotnet, SdkVersion = sdk.Version,
                PackagesFolder = ExportTools.PackagesFolder(toolsFolder),
                Environment = ExportTools.DotnetEnvironment(sdk, toolsFolder),
            };
            string result;
            try
            {
                result = await host.Packager.PackageAsync(project, request, new LineLog(stdout), ct);
            }
            finally
            {
                if (arguments.KeepCode)
                {
                    var code = Path.Combine(output, "code");
                    CopyProject(work, code);
                    Step(stdout, "Code", Shown(code));
                }
            }
            Step(stdout, "Done", $"{Shown(result)} ({Sizes.Format(SizeOf(result))})");
            if (OperatingSystem.IsMacOS() && arguments.Sign is null or "-")
                stdout.WriteLine(UnsignedNote);
            else if (OperatingSystem.IsMacOS())
                stdout.WriteLine(string.Format(System.Globalization.CultureInfo.InvariantCulture, SignedNote, arguments.Sign));
            else if (OperatingSystem.IsWindows())
                stdout.WriteLine("Not signed: Windows may show a SmartScreen warning before it opens. See \"Signing\" in the export guide.");
            else if (OperatingSystem.IsLinux() && kind == AppKind.Native)
                stdout.WriteLine("A native Linux app runs on this Linux version and newer ones: make releases on the oldest system you support.");
            return ExitOk;
        }
        finally
        {
            if (ownWork)
            {
                try { Directory.Delete(Path.GetDirectoryName(work)!, recursive: true); }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
            }
        }
    }

    /// <summary>Why <paramref name="settings"/> cannot export <paramref name="file"/>: <c>export.json</c> is for another
    /// program, or its icon is missing or not a PNG image. Null when they can.</summary>
    public static string? SettingsProblem(ExportFile settings, string file, string folder)
    {
        if (!string.Equals(settings.Program, Path.GetFileName(file), StringComparison.OrdinalIgnoreCase))
            return $"This folder's {ExportJson.FileName} is for {settings.Program}, not {Path.GetFileName(file)}: " +
                "one folder holds one game. Export that program, or move this one into a folder of its own.";
        if (settings.Icon is null) return null;
        var icon = Path.GetFullPath(Path.Combine(folder, settings.Icon));
        if (!File.Exists(icon)) return $"The icon {settings.Icon} named in {ExportJson.FileName} is missing.";
        if (!ProjectWriter.IsPng(icon)) return $"The icon {settings.Icon} is not a PNG image.";
        return null;
    }

    static int Usage(TextWriter stderr, string error)
    {
        stderr.WriteLine("bolt: " + error);
        stderr.WriteLine("Usage:\n" + ExportArguments.Usage);
        return ExportException.Usage;
    }

    /// <summary><c>bolt export --get-tools</c> without a program.</summary>
    static async Task<int> GetTools(TextReader stdin, TextWriter stdout, TextWriter stderr, ExportHost host, AppKind kind, string runtime,
        string toolsFolder, string thisProcessor, CancellationToken ct)
    {
        var sdk = await EnsureTools(stdin, stdout, stderr, host, kind, runtime, toolsFolder, thisProcessor, getTools: true, ct);
        Step(stdout, "Tools", $"ready: .NET SDK {sdk.Version}, packages for {(kind == AppKind.Native ? "native apps" : "apps with .NET inside")} ({runtime})");
        return ExitOk;
    }

    /// <summary>Finds the SDK and the packages for <paramref name="kind"/>, and for a native app the system's linker. What
    /// is missing is fetched after a yes (or with <c>--get-tools</c>); with nobody to answer, the export stops with 3.</summary>
    static async Task<DotnetSdk> EnsureTools(TextReader stdin, TextWriter stdout, TextWriter stderr, ExportHost host, AppKind kind,
        string runtime, string toolsFolder, string thisProcessor, bool getTools, CancellationToken ct)
    {
        if (kind == AppKind.Native)
        {
            var (found, needed, howToGet) = host.NativeLinker();
            if (!found)
                throw new ExportException($"Native apps on {ExportTools.SystemName} need {needed}, which Bolt cannot install. {howToGet}. " +
                    "Or make an app with .NET inside, which needs nothing else: give --dotnet-inside.");
        }
        var roots = host.SdkRoots ?? SdkFinder.Roots(toolsFolder, host.Environment);
        var sdk = SdkFinder.Find(roots);
        if (ExportTools.ToDownload(sdk, toolsFolder, kind, runtime) is not { } list) return sdk!;
        stdout.WriteLine($"Exporting needs {list}. They go into {toolsFolder}; the computer's own .NET is not changed.");
        if (!getTools)
        {
            if (!host.Interactive)
                throw new ExportException("The export tools are missing. Download them with: bolt export --get-tools" +
                    (kind == AppKind.DotnetInside ? " --dotnet-inside" : ""), ExportException.ToolFailed);
            stdout.Write("Download them now? [y/N] ");
            stdout.Flush();
            var answer = stdin.ReadLine()?.Trim();
            if (answer is null || !(answer.Equals("y", StringComparison.OrdinalIgnoreCase) || answer.Equals("yes", StringComparison.OrdinalIgnoreCase)))
                throw new ExportException("Nothing was downloaded. To download the tools later: bolt export --get-tools", ExportException.ToolFailed);
        }

        var log = new LineLog(stdout);
        Directory.CreateDirectory(toolsFolder);
        if (sdk is null)
        {
            Step(stdout, "Downloading", ".NET 10.0 SDK");
            await host.Installer.InstallSdkAsync(Path.Combine(toolsFolder, "dotnet"), thisProcessor, log, ct);
            sdk = SdkFinder.Find(roots) ?? SdkFinder.Find([Path.Combine(toolsFolder, "dotnet")])
                ?? throw new ExportException("The .NET SDK was downloaded, but no .NET 10.0 SDK is in " + Path.Combine(toolsFolder, "dotnet"));
        }
        Step(stdout, "Downloading", $"packages for {runtime}");
        await host.Installer.RestorePackagesAsync(sdk, toolsFolder, kind, runtime, log, ct);
        var marker = ExportTools.PackagesMarker(toolsFolder, sdk.Version, kind, runtime);
        Directory.CreateDirectory(Path.GetDirectoryName(marker)!);
        File.WriteAllText(marker, "");
        return sdk;
    }

    /// <summary>The folder of the installed Bolt libraries: where <c>Bolt.Blitz.dll</c> was loaded from.</summary>
    [UnconditionalSuppressMessage("SingleFile", "IL3000", Justification = "An empty location falls back to the app's folder.")]
    static string LibrariesFolder()
    {
        var location = typeof(BlitzProgram).Assembly.Location;
        return location.Length > 0 ? Path.GetDirectoryName(location)! : AppContext.BaseDirectory;
    }

    /// <summary>Copies the project to <paramref name="target"/> (replacing what was there), without <c>bin</c> and <c>obj</c>.</summary>
    static void CopyProject(string source, string target)
    {
        if (Directory.Exists(target)) Directory.Delete(target, recursive: true);
        Directory.CreateDirectory(target);
        foreach (var path in Directory.EnumerateFiles(source, "*", SearchOption.AllDirectories))
        {
            var relative = Path.GetRelativePath(source, path);
            var top = relative.Split(Path.DirectorySeparatorChar)[0];
            if (top is "bin" or "obj" && relative.Length > top.Length) continue;
            var destination = Path.Combine(target, relative);
            Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
            File.Copy(path, destination, overwrite: true);
        }
    }

    static string Shown(string path)
    {
        var relative = Path.GetRelativePath(System.Environment.CurrentDirectory, path);
        return relative.StartsWith("..", StringComparison.Ordinal) || Path.IsPathRooted(relative) ? path : relative;
    }

    static long SizeOf(string path) =>
        File.Exists(path) ? new FileInfo(path).Length
        : Directory.Exists(path) ? Directory.EnumerateFiles(path, "*", SearchOption.AllDirectories).Sum(f => new FileInfo(f).Length)
        : 0;

    static string SystemAndProcessor(string processor) => ExportTools.SystemName + " (" + (OperatingSystem.IsMacOS()
        ? processor == "arm64" ? "Apple silicon" : "Intel"
        : processor) + ")";

    /// <summary>A command name as Blitz3D's command table writes it, as <c>bolt check</c> lists it.</summary>
    static string ProperName(string name) => CommandTable.Blitz3D.TryGet(name, out var command) ? command.Name : name;

    /// <summary>Progress lines from the tools, indented under the steps.</summary>
    sealed class LineLog(TextWriter writer) : IProgress<string>
    {
        readonly Lock gate = new();

        public void Report(string value)
        {
            lock (gate) writer.WriteLine(new string(' ', Column) + value);
        }
    }
}

namespace Bolt.Export.Packaging;

/// <summary>The two kinds of app <c>bolt export</c> makes from the same C# project; only the publish settings differ.</summary>
public enum AppKind
{
    /// <summary>A native app (Native AOT): plain <c>bolt export</c>.</summary>
    Native,

    /// <summary>An app with .NET inside, self-contained and trimmed: <c>bolt export --dotnet-inside</c>.</summary>
    DotnetInside,
}

/// <summary>What <c>export.json</c> says about the game, already checked. <see cref="Fullscreen"/> is <c>program</c>,
/// <c>always</c> or <c>never</c>, as in <c>export.json</c>; the last four do what <c>--no-compat-3d</c>,
/// <c>--pixel-lighting</c>, <c>--fullscreen</c>/<c>--windowed</c> and <c>--refresh</c> do for <c>bolt run</c>.</summary>
public sealed record ExportSettings
{
    /// <summary>Letters, digits and <c>-</c>: names the save folder and, as <c>bolt3d.&lt;id&gt;</c>, the Mac bundle.</summary>
    public required string Id { get; init; }

    /// <summary>The app's name as the player sees it ("Cargo Hill"); any characters.</summary>
    public required string Name { get; init; }

    /// <summary>Digits and dots, one to four numbers ("1.0").</summary>
    public required string Version { get; init; }

    public bool Compat3D { get; init; } = true;
    public bool PixelLighting { get; init; }
    public string Fullscreen { get; init; } = "program";
    public int Refresh { get; init; } = 60;
}

/// <summary>The C# project <c>bolt export</c> wrote, ready for <c>dotnet publish</c>. <see cref="Folder"/> holds exactly
/// <see cref="ProjectFileName"/> (an ordinary net10.0 console app referencing the installed Bolt libraries, with no
/// publish settings: the packager passes those on the command line), <see cref="CodeFileName"/> (the printed program),
/// <see cref="ProgramFileName"/> (the entry point), the folder <see cref="MediaFolderName"/> (the packed media, to go
/// beside or inside the app as the system's layout wants), <see cref="LicensesFileName"/> and <see cref="IconFileName"/>
/// (a PNG).</summary>
public sealed record ExportProject
{
    public const string ProjectFileName = "Game.csproj", CodeFileName = "Game.cs", ProgramFileName = "Program.cs",
        MediaFolderName = "game", LicensesFileName = "LICENSES.txt", IconFileName = "icon.png";

    /// <summary>The project's folder, a full path.</summary>
    public required string Folder { get; init; }

    public required ExportSettings Settings { get; init; }

    /// <summary>The full path of the <c>dotnet</c> executable of the SDK to build with.</summary>
    public required string Dotnet { get; init; }

    /// <summary>That SDK's version ("10.0.300").</summary>
    public required string SdkVersion { get; init; }

    /// <summary>Where NuGet packages are restored to (Bolt's own <c>export-tools</c> folder): also in
    /// <see cref="Environment"/> as <c>NUGET_PACKAGES</c>.</summary>
    public required string PackagesFolder { get; init; }

    /// <summary>The environment variables to run <see cref="Dotnet"/> with, on top of the process's own:
    /// <c>DOTNET_ROOT</c>, <c>NUGET_PACKAGES</c>, no telemetry, no first-run text.</summary>
    public required IReadOnlyDictionary<string, string> Environment { get; init; }

    public string ProjectFile => Path.Combine(Folder, ProjectFileName);
    public string MediaFolder => Path.Combine(Folder, MediaFolderName);
    public string LicensesFile => Path.Combine(Folder, LicensesFileName);
    public string IconFile => Path.Combine(Folder, IconFileName);
}

/// <summary>What the maker asked for on the command line.</summary>
public sealed record ExportRequest
{
    public required AppKind Kind { get; init; }

    /// <summary><c>arm64</c> or <c>x64</c>: this computer's unless <c>--processor</c> chose the other.</summary>
    public required string Processor { get; init; }

    /// <summary>The <c>--out</c> folder, a full path (<c>export</c> in the program's folder by default). The packager makes
    /// its result inside it, in a folder per system and processor (<c>macos-arm64/Cargo Hill.app</c>).</summary>
    public required string OutputFolder { get; init; }

    /// <summary>macOS: the <c>--sign</c> identity; null signs ad hoc.</summary>
    public string? SignIdentity { get; init; }

    /// <summary>The .NET runtime identifier for this system and <see cref="Processor"/>: <c>osx-arm64</c>, <c>win-x64</c>,
    /// <c>linux-x64</c> and so on.</summary>
    public string RuntimeIdentifier =>
        (OperatingSystem.IsMacOS() ? "osx" : OperatingSystem.IsWindows() ? "win" : "linux") + "-" + Processor;
}

/// <summary>Turns an <see cref="ExportProject"/> into an app for this system: runs <c>dotnet publish</c> with the
/// settings of <see cref="ExportRequest.Kind"/> and lays out the result.</summary>
public interface IAppPackager
{
    /// <summary>Builds the app and gives the full path of the result (the <c>.app</c>, or the folder on Windows and
    /// Linux). Progress lines go to <paramref name="log"/>. A tool that is missing or fails throws
    /// <see cref="ExportException"/> with <see cref="ExportException.ToolFailed"/>.</summary>
    Task<string> PackageAsync(ExportProject project, ExportRequest request, IProgress<string> log, CancellationToken ct);
}

/// <summary>A problem <c>bolt export</c> reports in one plain message and ends with <see cref="ExitCode"/>.</summary>
public sealed class ExportException(string message, int exitCode = ExportException.ToolFailed) : Exception(message)
{
    /// <summary>The program does not compile, a file is missing, or the program's folder or <c>export.json</c> is not right.</summary>
    public const int ProgramProblem = 1;

    /// <summary>A tool is missing or failed.</summary>
    public const int ToolFailed = 3;

    /// <summary>Bad options.</summary>
    public const int Usage = 64;

    public int ExitCode { get; } = exitCode;
}

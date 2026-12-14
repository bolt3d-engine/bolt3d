namespace Bolt.Export.Packaging;

/// <summary>Turns a ready C# project (the folder <c>bolt export</c> writes) into an app for one system.</summary>
public interface IAppPackager
{
    /// <summary>Builds the app and puts it into <see cref="ExportRequest.OutputFolder"/>, replacing an earlier result only
    /// if Bolt made it. Gives the path of the result. Throws <see cref="PackagingException"/> (or
    /// <see cref="ToolFailedException"/>, when a tool is missing or fails) and leaves an earlier result as it was.</summary>
    Task<string> PackageAsync(ExportProject project, ExportRequest request, IProgress<string> log, CancellationToken ct);
}

/// <summary>What kind of app: compiled to the processor's own code (Native AOT), or with .NET inside (self-contained,
/// trimmed).</summary>
public enum ExportKind { Native, DotnetInside }

/// <summary>The game as the app names it: <see cref="Id"/> (letters, digits, <c>-</c> and <c>.</c>; the bundle id is
/// <c>bolt3d.&lt;id&gt;</c>), the name players see and the version.</summary>
public sealed record ExportSettings(string Id, string Name, string Version);

/// <summary>A project folder as <c>bolt export</c> writes it: <c>Game.csproj</c>, <c>Game.cs</c>, <c>Program.cs</c>,
/// <c>game/</c> (the media), <c>LICENSES.txt</c> and <c>icon.png</c>.</summary>
public sealed record ExportProject(string Folder, ExportSettings Settings);

/// <param name="Kind">Native or with .NET inside.</param>
/// <param name="Processor"><c>arm64</c> or <c>x64</c>; null for this computer's.</param>
/// <param name="OutputFolder">The folder the app goes into (made if missing).</param>
/// <param name="SignIdentity">The maker's signing identity (macOS); null signs ad hoc.</param>
public sealed record ExportRequest(ExportKind Kind, string? Processor, string OutputFolder, string? SignIdentity = null);

/// <summary>An export that cannot be done as asked, with a message for the maker.</summary>
public class PackagingException(string message, Exception? inner = null) : Exception(message, inner);

/// <summary>A tool the export needs (the .NET SDK, Xcode's tools, codesign) is missing or failed. <see cref="Output"/> is
/// the end of what it printed.</summary>
public sealed class ToolFailedException(string tool, string message, string output = "", Exception? inner = null)
    : PackagingException(message, inner)
{
    public string Tool { get; } = tool;
    public string Output { get; } = output;
}

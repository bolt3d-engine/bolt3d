using System.Xml.Linq;

namespace Bolt.Ide.Tests.Core;

/// <summary>Avalonia.BuildServices sends build telemetry from its target AvaloniaStats, which runs only when the
/// property UsedAvaloniaProducts is not empty. Every project of ours that uses Avalonia empties it.</summary>
public class BuildTelemetryTests
{
    [Fact]
    public void EveryAvaloniaProject_SwitchesBuildTelemetryOff()
    {
        var repo = ScannerTests.RepoRoot();
        var projects = new[] { "src", "tools", "tests", "samples" }
            .Select(folder => Path.Combine(repo, folder))
            .Where(Directory.Exists)
            .SelectMany(folder => Directory.GetFiles(folder, "*.csproj", SearchOption.AllDirectories))
            .ToList();

        var avalonia = projects.Where(UsesAvalonia).Select(p => Path.GetRelativePath(repo, p).Replace('\\', '/')).Order().ToList();
        Assert.Contains("tools/Bolt.Ide/Bolt.Ide.csproj", avalonia);
        Assert.Contains("tests/Bolt.Ide.Tests/Bolt.Ide.Tests.csproj", avalonia);

        var missing = avalonia.Where(p => !EmptiesUsedAvaloniaProducts(Path.Combine(repo, p))).ToList();
        Assert.Empty(missing);
    }

    /// <summary>A direct Avalonia package, or a reference to a project that has one.</summary>
    static bool UsesAvalonia(string csproj)
    {
        var document = XDocument.Load(csproj);
        if (document.Descendants("PackageReference").Any(r => ((string?)r.Attribute("Include"))?.StartsWith("Avalonia", StringComparison.Ordinal) == true))
            return true;
        var folder = Path.GetDirectoryName(csproj)!;
        return document.Descendants("ProjectReference")
            .Select(r => Path.GetFullPath(Path.Combine(folder, ((string?)r.Attribute("Include") ?? "").Replace('\\', '/'))))
            .Any(referenced => File.Exists(referenced) && UsesAvalonia(referenced));
    }

    /// <summary>An unconditional <c>&lt;UsedAvaloniaProducts&gt;&lt;/UsedAvaloniaProducts&gt;</c> in the project body
    /// (after the package props that add to it).</summary>
    static bool EmptiesUsedAvaloniaProducts(string csproj) =>
        XDocument.Load(csproj).Descendants("UsedAvaloniaProducts")
            .Any(e => e.Value.Trim() == "" && e.Attribute("Condition") is null && e.Parent?.Attribute("Condition") is null);
}

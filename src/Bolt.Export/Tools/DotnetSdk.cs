using System.Globalization;

namespace Bolt.Export.Tools;

/// <summary>A .NET SDK on this computer: its <c>dotnet</c> executable, the folder that holds it and the SDK's version.</summary>
public sealed record DotnetSdk(string Dotnet, string Root, string Version);

/// <summary>Finds a suitable .NET SDK: the newest 10.0 patch in any of the usual places, Bolt's own
/// <c>export-tools</c> folder first.</summary>
public static class SdkFinder
{
    public const int Major = 10, Minor = 0;

    static string Executable => OperatingSystem.IsWindows() ? "dotnet.exe" : "dotnet";

    /// <summary>The newest 10.0 SDK in <paramref name="roots"/> (folders holding <c>dotnet</c> and <c>sdk/&lt;version&gt;</c>);
    /// any release before any preview, the first root on a tie; null when there is none.</summary>
    public static DotnetSdk? Find(IEnumerable<string> roots)
    {
        DotnetSdk? best = null;
        (int Patch, bool Release, string Text)? bestVersion = null;
        foreach (var root in roots.Where(r => r.Length > 0).Select(Path.GetFullPath).Distinct())
        {
            var dotnet = Path.Combine(root, Executable);
            var sdks = Path.Combine(root, "sdk");
            if (!File.Exists(dotnet) || !Directory.Exists(sdks)) continue;
            foreach (var folder in Directory.EnumerateDirectories(sdks))
            {
                var text = Path.GetFileName(folder);
                if (ParseVersion(text) is not { } version || !File.Exists(Path.Combine(folder, "dotnet.dll"))) continue;
                if (bestVersion is { } b && !(version.Release && !b.Release || version.Release == b.Release && version.Patch > b.Patch))
                    continue;
                best = new DotnetSdk(dotnet, root, text);
                bestVersion = version;
            }
        }
        return best;
    }

    /// <summary>A 10.0 SDK version ("10.0.300", "10.0.100-rc.2.25502.107") as its patch number and whether it is a
    /// release; null for any other version.</summary>
    static (int Patch, bool Release, string Text)? ParseVersion(string text)
    {
        var dash = text.IndexOf('-');
        var numbers = (dash < 0 ? text : text[..dash]).Split('.');
        if (numbers.Length != 3) return null;
        if (!int.TryParse(numbers[0], NumberStyles.None, CultureInfo.InvariantCulture, out var major) || major != Major) return null;
        if (!int.TryParse(numbers[1], NumberStyles.None, CultureInfo.InvariantCulture, out var minor) || minor != Minor) return null;
        if (!int.TryParse(numbers[2], NumberStyles.None, CultureInfo.InvariantCulture, out var patch)) return null;
        return (patch, dash < 0, text);
    }

    /// <summary>The places an SDK may be: Bolt's own <c>export-tools/dotnet</c>, <c>DOTNET_ROOT</c>, the <c>dotnet</c> on
    /// the <c>PATH</c>, the system's usual folders, <c>~/.dotnet</c>, and the .NET that Bolt's installer kept.</summary>
    public static List<string> Roots(string toolsFolder, Func<string, string?> environment)
    {
        var roots = new List<string> { Path.Combine(toolsFolder, "dotnet") };
        if (environment("DOTNET_ROOT") is { Length: > 0 } dotnetRoot) roots.Add(dotnetRoot);
        foreach (var folder in (environment("PATH") ?? "").Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
        {
            var candidate = Path.Combine(folder, Executable);
            if (!File.Exists(candidate)) continue;
            try
            {
                var target = new FileInfo(candidate).ResolveLinkTarget(returnFinalTarget: true);
                roots.Add(Path.GetDirectoryName(target?.FullName ?? Path.GetFullPath(candidate))!);
            }
            catch (IOException) { }
        }
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        if (OperatingSystem.IsWindows())
        {
            roots.Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "dotnet"));
            roots.Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Microsoft", "dotnet"));
        }
        else if (OperatingSystem.IsMacOS()) roots.Add("/usr/local/share/dotnet");
        else roots.AddRange(["/usr/share/dotnet", "/usr/lib/dotnet", "/usr/lib64/dotnet", "/usr/local/share/dotnet", "/snap/dotnet-sdk/current"]);
        if (home.Length > 0) roots.Add(Path.Combine(home, ".dotnet"));
        roots.Add(Path.Combine(ExportTools.BoltDataFolder(environment), "dotnet"));
        return roots;
    }
}

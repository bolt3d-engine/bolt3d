namespace Bolt.Ide;

using System.Reflection;
using Bolt.Ide.Core;

/// <summary>The generated "About" help page: what this is, its version and build, the licence line when a LICENSE file
/// is beside the application, and the third-party software it is built on, as text.</summary>
public static class AboutPage
{
    static readonly string[] ThirdParty =
    [
        "Avalonia, with its Fluent theme and the Inter font (the windows and text)",
        "AvaloniaEdit (the code editor)",
        "Silk.NET (windows, input, OpenGL and OpenAL)",
        "StbImageSharp and StbTrueTypeSharp (pictures and fonts)",
        "NLayer and NVorbis (MP3 and Ogg sound)",
        "Sprache (parsing)",
    ];

    public static HelpPage Build(string applicationFolder)
    {
        var blocks = new List<Block>
        {
            Paragraph("Bolt3D: an editor for Blitz3D programs that run on Bolt, with its help, examples and tutorials built in."),
            Paragraph("Bolt3D and Bolt are the same project: Bolt3D is the name of the application, Bolt the short name the "
                + "command and the code use."),
        };
        blocks.Add(Paragraph(VersionLine(typeof(AboutPage).Assembly)));
        if (LicenceLine(applicationFolder) is { } licence)
            blocks.Add(Paragraph("Licence: " + licence));
        blocks.Add(Paragraph("Bolt is built on the following software. Each keeps its own licence."));
        blocks.Add(new ListBlock(false, ThirdParty.Select(t => (IReadOnlyList<Block>)[Paragraph(t)]).ToList()));
        return new HelpPage("about", "About Bolt3D", null, blocks);
    }

    /// <summary>"Version 1.0.0, build 2612171427 (commit c473475)": the version without its "+commit" part, and the
    /// build number and commit that Directory.Build.targets writes into every assembly. Build 0 and no commit for a build
    /// outside a git checkout.</summary>
    public static string VersionLine(Assembly assembly)
    {
        var informational = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
            ?? assembly.GetName().Version?.ToString(3) ?? "?";
        var version = informational.Split('+')[0];
        var metadata = assembly.GetCustomAttributes<AssemblyMetadataAttribute>().ToDictionary(a => a.Key, a => a.Value);
        var build = metadata.GetValueOrDefault("BuildNumber") is { Length: > 0 } b ? b : "0";
        var line = $"Version {version}, build {build}";
        if (metadata.GetValueOrDefault("Commit") is { Length: > 0 } commit)
            line += $" (commit {commit})";
        return line;
    }

    static Paragraph Paragraph(string text) => new([new TextRun(text, false, false)]);

    /// <summary>The first line with text of the LICENSE file beside the application; null when there is none.</summary>
    static string? LicenceLine(string folder)
    {
        foreach (var name in new[] { "LICENSE", "LICENSE.md", "LICENSE.txt" })
        {
            var path = Path.Combine(folder, name);
            try
            {
                if (File.Exists(path))
                    return File.ReadLines(path).Select(l => l.Trim()).FirstOrDefault(l => l.Length > 0);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
            }
        }
        return null;
    }
}

using System.Text.Json;

namespace Bolt.Ide.Core;

/// <summary>The IDE's user settings, kept as JSON in the application data folder.</summary>
public sealed class Settings
{
    const int MaxRecent = 10;

    static readonly JsonSerializerOptions json = new() { IncludeFields = true, WriteIndented = true };

    public double WindowWidth = 1280, WindowHeight = 800;
    public double ExamplesWidth = 220, HelpWidth = 360, OutputHeight = 160;
    public bool ShowExamples = true, ShowHelp = true, ShowOutput = true, FollowCursor = true, Release, Mute;
    public double FontSize = 14;

    /// <summary>The look: "System" (follow the system), "Light" or "Dark". Anything else reads as "System".</summary>
    public string Theme = "System";

    /// <summary>The folder the project pane shows; null: none.</summary>
    public string? ProjectFolder;

    /// <summary>The tab of the left column in front: "Examples" or "Project".</summary>
    public string SideTab = "Examples";

    /// <summary>At most 10, most recent first.</summary>
    public List<string> RecentFiles = [];

    public static string DefaultPath =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Bolt", "ide.json");

    /// <summary>Defaults for a missing, unreadable or malformed file; sizes are clamped to 100..10000 and the font size to 8..40.</summary>
    public static Settings Load(string path)
    {
        try
        {
            var settings = JsonSerializer.Deserialize<Settings>(File.ReadAllText(path), json);
            return settings is null ? new Settings() : settings.Normalised();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException or NotSupportedException or ArgumentException)
        {
            return new Settings();
        }
    }

    /// <summary>Creates the folder; IO errors are swallowed (settings are a convenience, not data).</summary>
    public void Save(string path)
    {
        try
        {
            var folder = Path.GetDirectoryName(Path.GetFullPath(path));
            if (!string.IsNullOrEmpty(folder))
                Directory.CreateDirectory(folder);
            File.WriteAllText(path, JsonSerializer.Serialize(this, json));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or NotSupportedException or ArgumentException)
        {
        }
    }

    public void AddRecent(string file)
    {
        RecentFiles.RemoveAll(f => string.Equals(f, file, StringComparison.OrdinalIgnoreCase));
        RecentFiles.Insert(0, file);
        if (RecentFiles.Count > MaxRecent)
            RecentFiles.RemoveRange(MaxRecent, RecentFiles.Count - MaxRecent);
    }

    public void RemoveRecent(string file) =>
        RecentFiles.RemoveAll(f => string.Equals(f, file, StringComparison.OrdinalIgnoreCase));

    Settings Normalised()
    {
        var defaults = new Settings();
        WindowWidth = Size(WindowWidth, defaults.WindowWidth);
        WindowHeight = Size(WindowHeight, defaults.WindowHeight);
        ExamplesWidth = Size(ExamplesWidth, defaults.ExamplesWidth);
        HelpWidth = Size(HelpWidth, defaults.HelpWidth);
        OutputHeight = Size(OutputHeight, defaults.OutputHeight);
        FontSize = double.IsFinite(FontSize) ? Math.Clamp(FontSize, 8, 40) : defaults.FontSize;
        RecentFiles = (RecentFiles ?? []).Where(f => !string.IsNullOrEmpty(f)).Take(MaxRecent).ToList();
        Theme = Theme?.ToLowerInvariant() switch { "light" => "Light", "dark" => "Dark", _ => "System" };
        SideTab = SideTab == "Project" ? "Project" : "Examples";
        ProjectFolder = string.IsNullOrWhiteSpace(ProjectFolder) ? null : ProjectFolder;
        return this;
    }

    static double Size(double value, double fallback) => double.IsFinite(value) ? Math.Clamp(value, 100, 10000) : fallback;
}

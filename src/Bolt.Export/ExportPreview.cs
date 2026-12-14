using Bolt.Export.Packaging;
using Bolt.Export.Packing;
using Bolt.Export.Tools;

namespace Bolt.Export;

/// <summary>What <c>bolt export</c> would do with a program, read without building, downloading or writing anything:
/// the IDE's export window shows it. It uses the command's own functions, so the window and the command agree.</summary>
public sealed class ExportPreview
{
    /// <summary>The program, a full path.</summary>
    public required string Program { get; init; }

    /// <summary>The settings from <c>export.json</c>, or those a first export would write (with a new id).</summary>
    public required ExportFile Settings { get; init; }

    /// <summary>Whether the folder has an <c>export.json</c>.</summary>
    public bool SettingsExist { get; init; }

    /// <summary>Why the export would stop before packing (a wrong <c>export.json</c>, one for another program, a missing
    /// icon): the command's own words. Null when there is nothing wrong.</summary>
    public string? SettingsProblem { get; init; }

    /// <summary>The files that would be packed; null when packing would stop (<see cref="PackProblem"/>).</summary>
    public PackResult? Pack { get; init; }

    public string? PackProblem { get; init; }

    /// <summary>Whether this system can make apps yet.</summary>
    public bool Supported { get; init; }

    /// <summary>The linker native apps need: found, or what is needed and how to get it.</summary>
    public (bool Found, string Needed, string HowToGet) Linker { get; init; }

    /// <summary>What would be downloaded first for each kind of app, as the command says it; null when nothing is
    /// missing.</summary>
    public required IReadOnlyDictionary<AppKind, string?> Downloads { get; init; }

    public bool ToolsReady(AppKind kind) => Downloads[kind] is null;

    /// <summary>The window's opening question, for <paramref name="programFile"/> on this computer.</summary>
    public static ExportPreview Read(string programFile, ExportHost? host = null)
    {
        host ??= new ExportHost();
        var file = Path.GetFullPath(programFile);
        var folder = Path.GetDirectoryName(file)!;
        var settingsPath = Path.Combine(folder, ExportJson.FileName);
        var exists = File.Exists(settingsPath);
        var settings = ExportJson.Default(file);
        string? settingsProblem = null;
        try
        {
            if (exists) settings = ExportJson.Read(settingsPath);
            settingsProblem = ExportCommand.SettingsProblem(settings, file, folder);
        }
        catch (Exception e) when (e is ExportException or IOException or UnauthorizedAccessException)
        {
            settingsProblem = e.Message;
        }

        PackResult? pack = null;
        string? packProblem = null;
        try
        {
            pack = MediaPacker.Collect(folder, new PackOptions
            {
                Exclude = settings.Exclude,
                ExcludeFolders = [Path.Combine(folder, "export")],
                HomeFolder = host.HomeFolder,
                AskGit = host.AskGit,
            });
        }
        catch (Exception e) when (e is ExportException or IOException or UnauthorizedAccessException)
        {
            packProblem = e.Message;
        }

        var toolsFolder = host.ToolsFolder ?? ExportTools.DefaultFolder(host.Environment);
        var sdk = SdkFinder.Find(host.SdkRoots ?? SdkFinder.Roots(toolsFolder, host.Environment));
        var processor = host.Processor ?? ExportTools.ThisProcessor();
        var downloads = new Dictionary<AppKind, string?>();
        foreach (var kind in (AppKind[])[AppKind.Native, AppKind.DotnetInside])
        {
            var runtime = new ExportRequest { Kind = kind, Processor = processor, OutputFolder = "" }.RuntimeIdentifier;
            downloads[kind] = ExportTools.ToDownload(sdk, toolsFolder, kind, runtime);
        }

        return new ExportPreview
        {
            Program = file,
            Settings = settings,
            SettingsExist = exists,
            SettingsProblem = settingsProblem,
            Pack = pack,
            PackProblem = packProblem,
            Supported = host.Packager is not UnbuiltPackager,
            Linker = host.NativeLinker(),
            Downloads = downloads,
        };
    }
}

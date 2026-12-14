namespace Bolt.Ide;

// Usings inside the namespace: see Program.cs (the engine's Bolt.Window, Bolt.Key… would win otherwise).
using Bolt.Export;
using Bolt.Ide.Core;

/// <summary>File > Export…: the window of <see cref="ExportWindow"/>, then <c>bolt export</c> run as Run runs programs,
/// its output in the output pane. The IDE has no export code of its own.</summary>
public sealed partial class RunController
{
    /// <summary>Exports the active tab's program: its modified tabs are saved first, as for Run, and an included file
    /// exports the program that includes it. An untitled tab and a built-in example are refused with a message. After
    /// Download (the tools) the window opens again.</summary>
    /// <returns>How the last step ended; null when nothing ran.</returns>
    public async Task<RunEnd?> ExportActive()
    {
        if (busy || closed || window.Documents.Active is not { } tab)
            return null;
        var dialogs = window.Services.Dialogs;
        if (tab.IsBuiltInExample)
        {
            await dialogs.Message("This is one of Bolt's own examples. To export it, press \"Save a copy to edit\" and export the copy.");
            return null;
        }
        if (tab.Path is null)
        {
            await dialogs.Message("Save the program first: exporting makes the app from the program's folder.");
            return null;
        }
        SetBusy(true);
        RunEnd? end = null;
        try
        {
            if (!await SaveProgram(tab))
                return null;
            var main = window.ProgramModel.MainFileOf(tab);
            var folder = Path.GetDirectoryName(main)!;
            while (!closed && !cancelPending)
            {
                var host = window.Services.ExportHost;
                var preview = await Task.Run(() => ExportPreview.Read(main, host));
                if (preview.SettingsProblem is { } problem)
                {
                    await dialogs.Message(problem);
                    return null;
                }
                if (await dialogs.AskExport(preview) is not { } choice || closed || cancelPending)
                    return null;
                if (choice.GetTools)
                {
                    end = await Execute(folder, "Downloading the export tools…",
                        () => launcher.CreateExport(folder, RunArguments.ForExport(main, choice.DotnetInside, getTools: true)), ToolsEndLine);
                    if (end != RunEnd.Ended)
                        return end;
                    SetBusy(true);    // Execute released it; the window comes back
                    continue;
                }
                ExportJson.Save(folder, ExportJson.WithShown(preview.Settings, choice.Name, choice.Version, choice.Icon));
                end = await Execute(folder, $"Exporting {choice.Name}…",
                    () => launcher.CreateExport(folder, RunArguments.ForExport(main, choice.DotnetInside, getTools: false)), ExportEndLine);
                if (end == RunEnd.Ended && Result(window.OutputPane.Lines.Select(l => l.Text), folder) is { } result)
                    await dialogs.ShowExported(result);
                return end;
            }
            return end;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException)
        {
            await dialogs.Message(e.Message);
            return null;
        }
        finally
        {
            if (busy)
                Release();
        }
    }

    /// <summary>Where <c>bolt export</c> put the app: its <c>Done</c> line, <c>Done          export/macos-arm64/Cargo
    /// Hill.app (24 MB)</c>, relative to <paramref name="folder"/> or full. Null when there is none.</summary>
    internal static string? Result(IEnumerable<string> output, string folder)
    {
        foreach (var line in output.Reverse())
        {
            if (!line.StartsWith("Done ", StringComparison.Ordinal))
                continue;
            var text = line[5..].Trim();
            var size = text.LastIndexOf(" (", StringComparison.Ordinal);
            if (size > 0 && text.EndsWith(')'))
                text = text[..size];
            return text.Length == 0 ? null : Path.GetFullPath(Path.Combine(folder, text));
        }
        return null;
    }

    static string ExportEndLine(RunEnd end) => end switch
    {
        RunEnd.Ended => "Export finished.",
        RunEnd.CompileError => "The program does not compile, or a file is not right: see above.",
        RunEnd.Stopped => "Export stopped.",
        _ => "The export failed: see above.",
    };

    static string ToolsEndLine(RunEnd end) => end switch
    {
        RunEnd.Ended => "The export tools are ready.",
        RunEnd.Stopped => "Download stopped.",
        _ => "The download failed: see above.",
    };
}

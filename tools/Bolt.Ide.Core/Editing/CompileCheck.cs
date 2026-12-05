using System.Text;
using Bolt.Blitz;

namespace Bolt.Ide.Core;

public enum DiagnosticSeverity { Error, NotImplemented }

/// <summary>A problem the compiler reports; <paramref name="Line"/> and <paramref name="Column"/> are 1-based, Column 0 means the whole line.</summary>
public sealed record Diagnostic(DiagnosticSeverity Severity, string File, int Line, int Column, string Text);

/// <summary>The compile check behind the editor's underlines.</summary>
public static class CompileCheck
{
    /// <summary>Compiles <paramref name="mainFile"/> in debug mode with <paramref name="read"/> standing in for the disk. Never runs
    /// the program. Returns the compile error if any (one), else one NotImplemented entry per call site of a command in
    /// CommandsMissing (found by scanning the files of the program for those names as Identifier tokens). A cancelled check
    /// returns an empty list.</summary>
    public static IReadOnlyList<Diagnostic> Check(string mainFile, Func<string, string?> read, CancellationToken cancel)
    {
        if (cancel.IsCancellationRequested) return [];
        var files = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase); // the files read, main first
        string? Recording(string path)
        {
            var text = read(path);
            if (text is not null) files.TryAdd(path, text);
            return text;
        }

        List<Diagnostic> result;
        try
        {
            var program = BlitzProgram.LoadWith(mainFile, Recording, new BlitzRunOptions { Debug = true });
            result = program.CommandsMissing.Count == 0 ? [] : NotImplemented(files, program.CommandsMissing);
        }
        catch (BlitzCompileException e)
        {
            result = [new Diagnostic(DiagnosticSeverity.Error, e.Position.File, e.Position.Line, e.Position.Column, e.Text)];
        }
        catch (FileNotFoundException e)
        {
            result = [new Diagnostic(DiagnosticSeverity.Error, mainFile, 1, 0, e.Message)];
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            result = [new Diagnostic(DiagnosticSeverity.Error, mainFile, 1, 0, $"Internal compiler error: {e.GetType().Name}: {e.Message}")];
        }
        return cancel.IsCancellationRequested ? [] : result;
    }

    static List<Diagnostic> NotImplemented(Dictionary<string, string> files, IReadOnlyCollection<string> missing)
    {
        var names = new HashSet<string>(missing, StringComparer.OrdinalIgnoreCase);
        var found = new List<Diagnostic>();
        foreach (var (file, text) in files)
        {
            var lines = text.Split(["\r\n", "\n", "\r"], StringSplitOptions.None);
            for (var i = 0; i < lines.Length; i++)
                foreach (var token in Scanner.ScanLine(lines[i]))
                    if (token.Kind == TokenKind.Identifier && names.Contains(lines[i].Substring(token.Start, token.Length)))
                        found.Add(new Diagnostic(DiagnosticSeverity.NotImplemented, file, i + 1, token.Start + 1,
                            $"'{lines[i].Substring(token.Start, token.Length)}' is not implemented yet; calling it is a runtime error"));
        }
        return found;
    }

    /// <summary>The text of a file read as Latin-1, found in any case as the compiler finds Include files; null when absent.</summary>
    public static string? ReadDisk(string fullPath)
    {
        var file = FileNames.MatchExistingCase(fullPath);
        return File.Exists(file) ? Encoding.Latin1.GetString(File.ReadAllBytes(file)) : null;
    }
}

using System.ComponentModel;
using System.Diagnostics;
using System.Text;

namespace Bolt.Export.Packaging;

/// <summary>Runs the command-line tools an export needs (dotnet, sips, iconutil, codesign): arguments passed one by one,
/// output collected, the process tree killed on cancellation.</summary>
internal static class Tool
{
    /// <summary>How many lines of a failed tool's output an error keeps.</summary>
    const int TailLines = 40;

    /// <summary>Runs <paramref name="file"/> and gives its output (standard output and error, in order). Throws
    /// <see cref="ToolFailedException"/> when it cannot be started or exits with anything but 0;
    /// <paramref name="what"/> starts the message ("dotnet publish failed").</summary>
    public static async Task<string> RunAsync(string file, IEnumerable<string> arguments, string what, CancellationToken ct,
        string? workingDirectory = null, IReadOnlyDictionary<string, string?>? environment = null)
    {
        var start = new ProcessStartInfo(file)
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            WorkingDirectory = workingDirectory ?? "",
        };
        foreach (var argument in arguments) start.ArgumentList.Add(argument);
        foreach (var (name, value) in environment ?? new Dictionary<string, string?>())
            if (value is null) start.Environment.Remove(name); else start.Environment[name] = value;

        var output = new StringBuilder();
        using var process = new Process { StartInfo = start };
        process.OutputDataReceived += (_, e) => { if (e.Data is not null) lock (output) output.AppendLine(e.Data); };
        process.ErrorDataReceived += (_, e) => { if (e.Data is not null) lock (output) output.AppendLine(e.Data); };
        try { process.Start(); }
        catch (Win32Exception e)
        {
            throw new ToolFailedException(Path.GetFileName(file), $"{what}: {Path.GetFileName(file)} could not be started ({e.Message})", "", e);
        }
        process.BeginOutputReadLine();
        process.BeginErrorReadLine();
        try { await process.WaitForExitAsync(ct).ConfigureAwait(false); }
        catch (OperationCanceledException)
        {
            try { process.Kill(entireProcessTree: true); } catch (InvalidOperationException) { }
            throw;
        }
        process.WaitForExit();   // the output events have all arrived
        string text;
        lock (output) text = output.ToString();
        if (process.ExitCode != 0)
            throw new ToolFailedException(Path.GetFileName(file), $"{what} (exit code {process.ExitCode}):\n{Errors(text)}", Tail(text));
        return text;
    }

    /// <summary>What an error message shows of a failed tool's output: its error lines (MSBuild's <c>: error </c>), each
    /// once, or else its last lines.</summary>
    internal static string Errors(string text)
    {
        var lines = text.Split('\n', StringSplitOptions.TrimEntries).Where(l => l.Length > 0).ToArray();
        var errors = lines.Where(l => l.Contains(": error ", StringComparison.Ordinal)).Distinct(StringComparer.Ordinal).Take(10).ToArray();
        return string.Join("\n", errors.Length > 0 ? errors : lines.Skip(Math.Max(0, lines.Length - 10)));
    }

    /// <summary>The last lines of a tool's output, for an error message.</summary>
    internal static string Tail(string text)
    {
        var lines = text.Split('\n', StringSplitOptions.TrimEntries).Where(l => l.Length > 0).ToArray();
        return string.Join("\n", lines.Skip(Math.Max(0, lines.Length - TailLines)));
    }

    /// <summary>The dotnet command: the one running this process when it is dotnet (a test host, <c>dotnet bolt</c>), the
    /// one MSBuild names, else <c>dotnet</c> on the PATH.</summary>
    public static string Dotnet()
    {
        if (Environment.GetEnvironmentVariable("DOTNET_HOST_PATH") is { Length: > 0 } host && File.Exists(host)) return host;
        if (Environment.ProcessPath is { } self && Path.GetFileNameWithoutExtension(self) == "dotnet") return self;
        return "dotnet";
    }
}

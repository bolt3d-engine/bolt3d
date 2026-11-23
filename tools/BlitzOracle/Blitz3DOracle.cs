using System.ComponentModel;
using System.Diagnostics;
using System.Text;
using System.Text.RegularExpressions;

namespace Bolt.Blitz.Oracle;

/// <summary>Runs Blitz programs on a real Blitz3D installation to find out what they print.</summary>
public static partial class Blitz3DOracle
{
    /// <summary>Path of blitzcc.exe: env BOLT_BLITZ3D (the Blitz3D folder) if set, else the first Original/Blitz3D
    /// found walking up from the current directory; null when there is none.</summary>
    public static string? CompilerPath { get; } = FindCompiler();

    public static bool IsAvailable => CompilerPath is not null;

    /// <summary>Id of the blitzcc process the most recent <see cref="Run"/> started (tests use it to check that it is gone).
    /// The oracle only ever inspects or kills this process and its descendants, never others by name or window title.</summary>
    public static int LastProcessId { get; private set; }

    /// <summary>The Windows font smoothing setting as text (for tests that check a run leaves it unchanged); empty when not readable.</summary>
    public static string FontSmoothingState() => FontSmoothing.Read()?.ToString() ?? "";

    [GeneratedRegex("^\"[^\"]*\":\\d+:\\d+:\\d+:\\d+:.*$", RegexOptions.Multiline)]
    private static partial Regex CompileErrorLine();

    static string? FindCompiler()
    {
        static string? InFolder(string folder)
        {
            var exe = Path.Combine(folder, "bin", "blitzcc.exe");
            return File.Exists(exe) ? exe : null;
        }

        var configured = Environment.GetEnvironmentVariable("BOLT_BLITZ3D");
        if (!string.IsNullOrWhiteSpace(configured))
            return InFolder(configured);
        for (var dir = new DirectoryInfo(Directory.GetCurrentDirectory()); dir is not null; dir = dir.Parent)
            if (InFolder(Path.Combine(dir.FullName, "Original", "Blitz3D")) is { } found)
                return found;
        return null;
    }

    /// <summary>Runs the program on real Blitz3D and returns what it printed, with "\n" line ends.
    /// Output is appended file by file as the program runs, so a program that crashes or is killed still yields what it printed before
    /// (it is included in the message of the exception).
    /// Throws <see cref="OracleException"/> with the compiler's message on a compile error, when blitzcc fails otherwise,
    /// when a runtime error dialog appears, and on a timeout (after killing the process tree).</summary>
    public static string Run(string source, string input = "", int timeoutMs = 20000)
    {
        var compiler = CompilerPath ?? throw new OracleException("Blitz3D is not available: set BOLT_BLITZ3D or put it in Original/Blitz3D");
        // Two blitzcc runs at the same time corrupt each other (they share scratch files), so runs take turns, across processes too.
        using var turn = new Mutex(false, "Bolt.Blitz3DOracle");
        try
        {
            if (!turn.WaitOne(TimeSpan.FromMinutes(5)))
                throw new OracleException("gave up waiting 5 minutes for another Blitz3D oracle run to finish");
        }
        catch (AbandonedMutexException) { }
        try
        {
            DirectoryInfo? dir = null;
            try
            {
                dir = Directory.CreateTempSubdirectory("bolt-oracle-");
                File.WriteAllBytes(Path.Combine(dir.FullName, "program.bb"), Encoding.Latin1.GetBytes(OracleSource.Rewrite(source)));
                File.WriteAllBytes(Path.Combine(dir.FullName, OracleSource.InputFile), Encoding.Latin1.GetBytes(input));
                var (stdout, exitCode) = Execute(compiler, dir.FullName, timeoutMs);

                if (CompileErrorLine().Match(stdout) is { Success: true } error)
                    throw new OracleException(error.Value.TrimEnd());
                if (exitCode != 0)
                    throw new OracleException($"blitzcc failed with exit code {exitCode}:\n{stdout.TrimEnd()}");
                if (File.Exists(Path.Combine(dir.FullName, OracleSource.InputExhaustedFile)))
                    throw new OracleException("the program asked for more input than was supplied; output so far:\n" + Output(dir.FullName));
                return Output(dir.FullName);
            }
            finally
            {
                if (dir is not null)
                    Cleanup(dir);
            }
        }
        finally
        {
            turn.ReleaseMutex();
        }
    }

    /// <summary>Deletes the temporary directory; a killed process may hold files a moment longer, so retries briefly, then warns.</summary>
    static void Cleanup(DirectoryInfo dir)
    {
        for (var attempt = 0; ; attempt++)
        {
            try
            {
                dir.Delete(true);
                return;
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                if (attempt >= 20)
                {
                    Console.Error.WriteLine($"BlitzOracle: could not delete {dir.FullName}: {e.Message}");
                    return;
                }
                Thread.Sleep(100);
            }
        }
    }

    static string Output(string dir)
    {
        var file = Path.Combine(dir, OracleSource.OutputFile);
        return File.Exists(file) ? Encoding.Latin1.GetString(File.ReadAllBytes(file)) : "";
    }

    static (string Stdout, int ExitCode) Execute(string compiler, string dir, int timeoutMs)
    {
        var info = new ProcessStartInfo(compiler)
        {
            WorkingDirectory = dir,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        info.ArgumentList.Add("program.bb");
        info.Environment["blitzpath"] = Path.GetDirectoryName(Path.GetDirectoryName(compiler))!;

        using var process = new Process { StartInfo = info };
        var stdout = new StringBuilder();
        process.OutputDataReceived += (_, e) => { lock (stdout) stdout.AppendLine(e.Data); };
        process.ErrorDataReceived += (_, e) => { lock (stdout) stdout.AppendLine(e.Data); };
        var fontSmoothing = FontSmoothing.Read();
        process.Start();
        try
        {
            LastProcessId = process.Id;
            process.BeginOutputReadLine();
            process.BeginErrorReadLine();

            var watch = Stopwatch.StartNew();
            while (!process.WaitForExit(50))
            {
                process.Refresh();
                // Re-check HasExited before each verdict: a run that finished by itself must never be reported as a failure.
                // A runtime error (RuntimeError) opens a message box titled "Error!" and waits for a click.
                if (process.MainWindowTitle == "Error!" && !process.HasExited)
                {
                    Kill(process);
                    throw new OracleException("Blitz3D stopped the program with a runtime error dialog; output so far:\n" + Output(dir));
                }
                if (watch.ElapsedMilliseconds >= timeoutMs && !process.HasExited)
                {
                    Kill(process);
                    throw new OracleException($"Blitz3D program timed out after {timeoutMs} ms; output so far:\n{Output(dir)}");
                }
            }
            process.WaitForExit(); // flushes the redirected streams
            lock (stdout)
                return (stdout.ToString(), process.ExitCode);
        }
        finally
        {
            if (!process.HasExited)
                Kill(process);
            FontSmoothing.Restore(fontSmoothing);
        }
    }

    /// <summary>Kills the process the oracle started and its descendants, nothing else.</summary>
    static void Kill(Process process)
    {
        try { process.Kill(entireProcessTree: true); }
        catch (Exception e) when (e is InvalidOperationException or Win32Exception or AggregateException) { }
        try { process.WaitForExit(5000); }
        catch (Exception e) when (e is InvalidOperationException or Win32Exception) { }
    }
}

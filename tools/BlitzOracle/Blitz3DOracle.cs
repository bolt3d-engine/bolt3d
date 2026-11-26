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
    /// Before anything runs, refuses (throws <see cref="OracleException"/>, process id 0) a program in which a <c>Graphics</c> or
    /// <c>Graphics3D</c> call, in it or in any file it includes, does not have literal arguments with mode 2 and w ≤ 640, h ≤ 480
    /// (any literal depth), or which includes a file that is not among <paramref name="files"/>: anything else could go fullscreen
    /// and change the desktop resolution. A program with no such call draws on the default 400x300 window.
    /// Throws <see cref="OracleException"/> with the compiler's message on a compile error, when blitzcc fails otherwise,
    /// when a runtime error dialog appears, and on a timeout (after killing the process tree).</summary>
    /// <param name="drawText">Also draw Print, Write and Input text in Blitz3D's window as Blitz3D would (the text still goes
    /// to the output file), for programs that read back pixels after printing. Input draws its prompt and answer as a
    /// Print of both.</param>
    /// <param name="files">A folder whose contents (subfolders included) are copied into the run's temporary directory
    /// first, for programs that Include other sources or load files; null for none.</param>
    /// <param name="folder">Where in the run's directory, relative to it, the program is written and run (its current
    /// directory), so that relative paths such as <c>Include "../lib.bb"</c> find the copied files; "" for the top.</param>
    public static string Run(string source, string input = "", int timeoutMs = 20000, bool drawText = false, string? files = null,
        string folder = "") =>
        RunWithProcessId(source, input, timeoutMs, drawText, files, folder).Output;

    /// <summary><see cref="Run"/>, also returning the id of the blitzcc process it started. The oracle only ever inspects or
    /// kills that process and its descendants, never others by name or window title. When the run fails, the exception
    /// carries the same id in <see cref="OracleException.ProcessId"/>.</summary>
    public static OracleResult RunWithProcessId(string source, string input = "", int timeoutMs = 20000, bool drawText = false,
        string? files = null, string folder = "") =>
        RunAndCollect(source, input, timeoutMs, drawText, files, folder, picture: false).Result;

    /// <summary>Picture mode: runs the program on real Blitz3D and returns the picture it drew, as the bytes of the BMP file
    /// Blitz3D's <c>SaveBuffer(BackBuffer(), …)</c> writes when the program ends (at a plain <c>End</c> statement or at the end
    /// of its main program). Options are as for <see cref="Run"/>.
    /// Before anything runs, refuses (throws <see cref="OracleException"/>) a program in which a <c>Graphics</c> or
    /// <c>Graphics3D</c> call, in it or in any file it includes, does not have the literal arguments <c>w,h,0,2</c> with
    /// w ≤ 640 and h ≤ 480, or which includes a file that is not among <paramref name="files"/>: anything else could go
    /// fullscreen and change the desktop resolution. A program with no such call draws on the default 400x300 window.
    /// Also throws when the program ends without saving a picture (it ended in an included file, or through a runtime error).</summary>
    public static byte[] RunPicture(string source, string input = "", int timeoutMs = 20000, bool drawText = false,
        string? files = null, string folder = "")
    {
        return RunAndCollect(source, input, timeoutMs, drawText, files, folder, picture: true).Picture!;
    }

    /// <summary>The program as picture mode sends it to Blitz3D (no text drawn): every plain <c>End</c>, and the end of
    /// the main program, saves the back buffer as a BMP at <paramref name="picturePath"/> (absolute) and ends; Print,
    /// Write and Input go to files in the current directory. Lets another runner take its picture at the same moment.
    /// Nothing is checked or run.</summary>
    public static string PictureProgram(string source, string picturePath) =>
        OracleSource.Rewrite(source, drawText: false, picturePath);

    static string RefusalMessage(bool picture, string reason) =>
        $"refused to run{(picture ? " in picture mode" : "")} on real Blitz3D: {reason}";

    static void CheckFolders(string? files, string folder)
    {
        if (files is not null && !Directory.Exists(files))
            throw new OracleException($"the folder of files to copy does not exist: {files}");
        if (Path.IsPathRooted(folder) || folder.Split('/', '\\').Contains(".."))
            throw new OracleException($"the program's folder must be relative to the run's directory and stay inside it: {folder}");
    }

    const string PictureFile = "oracle-picture.bmp";

    /// <summary>What one run produced: the printed output with the process id, and the picture in picture mode.</summary>
    readonly record struct Outcome(OracleResult Result, byte[]? Picture);

    static Outcome RunAndCollect(string source, string input, int timeoutMs, bool drawText,
        string? files, string folder, bool picture)
    {
        CheckFolders(files, folder);
        if (GraphicsCheck.Refusal(source, files, folder, anyDepth: !picture) is { } reason)
            throw new OracleException(RefusalMessage(picture, reason));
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
            SweepStaleDirectories();
            DirectoryInfo? dir = null;
            Outcome? outcome = null;
            OracleException? failure = null;
            try
            {
                dir = Directory.CreateTempSubdirectory("bolt-oracle-");
                if (files is not null) CopyFolder(new DirectoryInfo(files), dir);
                var picturePath = picture ? Path.Combine(dir.FullName, PictureFile) : null;
                outcome = RunIn(compiler, dir, dir.CreateSubdirectory(folder.Length == 0 ? "." : folder), source, input, timeoutMs, drawText,
                    picturePath, folder, picture);
            }
            catch (OracleException e)
            {
                failure = e;
            }
            catch
            {
                if (dir is not null) Cleanup(dir);
                throw;
            }
            var leftover = dir is null ? null : Cleanup(dir);
            if (failure is not null)
                throw leftover is null ? failure : new OracleException($"{failure.Message}\n{leftover}", failure.ProcessId);
            if (leftover is not null)
                throw new OracleException(leftover, outcome!.Value.Result.ProcessId);
            return outcome!.Value;
        }
        finally
        {
            turn.ReleaseMutex();
        }
    }

    static Outcome RunIn(string compiler, DirectoryInfo root, DirectoryInfo dir, string source, string input, int timeoutMs,
        bool drawText, string? picturePath, string folder, bool picture)
    {
        File.WriteAllBytes(Path.Combine(dir.FullName, "program.bb"),
            Encoding.Latin1.GetBytes(OracleSource.Rewrite(source, drawText, picturePath)));
        File.WriteAllBytes(Path.Combine(dir.FullName, OracleSource.InputFile), Encoding.Latin1.GetBytes(input));
        // The first check read the includes from the supplied files; the run's directory now also holds the files the tool wrote
        // (the program, the input file), so check once more what blitzcc will really compile: that directory, as written.
        var written = File.ReadAllText(Path.Combine(dir.FullName, "program.bb"), Encoding.Latin1);
        if (GraphicsCheck.Refusal(written, root.FullName, folder, anyDepth: !picture) is { } reason)
            throw new OracleException(RefusalMessage(picture, reason));
        var (stdout, exitCode, processId) = Execute(compiler, dir.FullName, timeoutMs);

        if (CompileErrorLine().Match(stdout) is { Success: true } error)
            throw new OracleException(error.Value.TrimEnd(), processId);
        if (exitCode != 0)
            throw new OracleException($"blitzcc failed with exit code {exitCode}:\n{stdout.TrimEnd()}", processId);
        if (File.Exists(Path.Combine(dir.FullName, OracleSource.InputExhaustedFile)))
            throw new OracleException("the program asked for more input than was supplied; output so far:\n" + Output(dir.FullName), processId);
        var result = new OracleResult(Output(dir.FullName), processId);
        if (picturePath is null)
            return new Outcome(result, null);
        if (!File.Exists(picturePath))
            throw new OracleException("the program ended without saving a picture (picture mode saves it at a plain End of the " +
                "program or at the end of its main program, not at an End in an included file); output so far:\n" + result.Output, processId);
        return new Outcome(result, File.ReadAllBytes(picturePath));
    }

    /// <summary>Copies the files and subfolders of <paramref name="from"/> into <paramref name="to"/>.</summary>
    static void CopyFolder(DirectoryInfo from, DirectoryInfo to)
    {
        foreach (var file in from.EnumerateFiles())
            file.CopyTo(Path.Combine(to.FullName, file.Name));
        foreach (var sub in from.EnumerateDirectories())
            CopyFolder(sub, to.CreateSubdirectory(sub.Name));
    }

    /// <summary>Deletes the temporary directory; a killed process may hold files a moment longer, so retries briefly.
    /// Returns a description of what is left when it still cannot (the caller puts it in the exception it throws).</summary>
    static string? Cleanup(DirectoryInfo dir)
    {
        for (var attempt = 0; ; attempt++)
        {
            try
            {
                dir.Delete(true);
                return null;
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                if (attempt >= 20)
                    return $"BlitzOracle could not delete its temporary directory {dir.FullName}: {e.Message}";
                Thread.Sleep(100);
            }
        }
    }

    static bool swept;

    /// <summary>Best effort, once per process and under the run mutex: removes bolt-oracle-* directories left behind by
    /// earlier runs (a crash, a failed cleanup) that are more than a day old.</summary>
    static void SweepStaleDirectories()
    {
        if (swept) return;
        swept = true;
        try
        {
            var limit = DateTime.UtcNow.AddDays(-1);
            foreach (var stale in new DirectoryInfo(Path.GetTempPath()).EnumerateDirectories("bolt-oracle-*"))
            {
                try
                {
                    if (stale.LastWriteTimeUtc < limit)
                        stale.Delete(true);
                }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }

    static string Output(string dir)
    {
        var file = Path.Combine(dir, OracleSource.OutputFile);
        return File.Exists(file) ? Encoding.Latin1.GetString(File.ReadAllBytes(file)) : "";
    }

    static (string Stdout, int ExitCode, int ProcessId) Execute(string compiler, string dir, int timeoutMs)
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
        var processId = process.Id;
        try
        {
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
                    throw new OracleException("Blitz3D stopped the program with a runtime error dialog; output so far:\n" + Output(dir), processId);
                }
                if (watch.ElapsedMilliseconds >= timeoutMs && !process.HasExited)
                {
                    Kill(process);
                    throw new OracleException($"Blitz3D program timed out after {timeoutMs} ms; output so far:\n{Output(dir)}", processId);
                }
            }
            process.WaitForExit(); // flushes the redirected streams
            lock (stdout)
                return (stdout.ToString(), process.ExitCode, processId);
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

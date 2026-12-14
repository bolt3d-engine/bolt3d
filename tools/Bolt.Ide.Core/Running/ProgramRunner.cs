using System.ComponentModel;
using System.Diagnostics;
using System.Text;

namespace Bolt.Ide.Core;

public enum RunEnd { Ended, CompileError, RuntimeError, Stopped, Failed }

/// <summary>One run of a program, as the output pane and the run controller see it.</summary>
public interface IRun : IDisposable
{
    /// <summary>Text and whether it came from the error stream. Raised on other threads than the caller's, in order per
    /// stream.</summary>
    event Action<string, bool>? Line;

    /// <summary>Completes when the program has ended and its output has been read to the end.</summary>
    Task<RunEnd> Start();

    /// <summary>Ends the program (and what it started). Safe when it has ended already or never started.</summary>
    void Stop();

    bool IsRunning { get; }
}

public interface IProgramLauncher
{
    IRun Create(string file, RunSettings settings);

    /// <summary><c>bolt export …</c>: <paramref name="arguments"/> from <see cref="RunArguments.ForExport"/>, run in
    /// <paramref name="folder"/>.</summary>
    IRun CreateExport(string folder, IReadOnlyList<string> arguments);
}

/// <summary>Starts <c>executable [prefix…] run file [options]</c>: the IDE's own executable in run mode.</summary>
public sealed class ProgramLauncher(string executable, IReadOnlyList<string> prefixArguments) : IProgramLauncher
{
    public IRun Create(string file, RunSettings settings) =>
        new ProgramRunner(executable, [.. prefixArguments, .. RunArguments.For(file, settings)], Path.GetDirectoryName(Path.GetFullPath(file)) ?? ".");

    public IRun CreateExport(string folder, IReadOnlyList<string> arguments) =>
        new ProgramRunner(executable, [.. prefixArguments, .. arguments], folder);
}

/// <summary>One run of one program in a child process. The only process this class ever ends is the one it started,
/// through the <see cref="Process"/> object it holds.</summary>
public sealed class ProgramRunner : IRun
{
    // The exit codes of BoltCli (which this library does not reference): 0 ok, 1 compile error, 2 runtime error.
    const int ExitOk = 0, ExitCompileError = 1, ExitRuntimeError = 2;

    /// <summary>How long the output streams may stay open after the process has ended (a grandchild that kept them).</summary>
    static readonly TimeSpan DrainGrace = TimeSpan.FromSeconds(3);

    readonly string executable;
    readonly IReadOnlyList<string> arguments;
    readonly string workingDirectory;
    readonly object gate = new();
    Process? process;
    bool stopRequested, started, disposed;
    volatile bool running;

    public ProgramRunner(string executable, IReadOnlyList<string> arguments, string workingDirectory)
    {
        this.executable = executable;
        this.arguments = arguments;
        this.workingDirectory = workingDirectory;
    }

    public event Action<string, bool>? Line;

    public bool IsRunning => running;

    /// <summary>The process this runner started (null before it started or when it could not start).</summary>
    internal Process? HeldProcess
    {
        get { lock (gate) return process; }
    }

    public Task<RunEnd> Start()
    {
        lock (gate)
        {
            if (started)
                throw new InvalidOperationException("A ProgramRunner runs once.");
            started = true;
        }

        var info = new ProcessStartInfo(executable)
        {
            WorkingDirectory = workingDirectory,
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            StandardOutputEncoding = new UTF8Encoding(false),
            StandardErrorEncoding = new UTF8Encoding(false),
        };
        foreach (var argument in arguments)
            info.ArgumentList.Add(argument);

        Process? child = null;
        try
        {
            child = new Process { StartInfo = info };
            child.Start();
        }
        catch (Exception e) when (e is Win32Exception or InvalidOperationException or IOException or UnauthorizedAccessException or ArgumentException)
        {
            child?.Dispose();
            Line?.Invoke(e.Message, true);
            return Task.FromResult(RunEnd.Failed);
        }

        // The Process object is the only handle this code ever uses to end the program.
        lock (gate)
            process = child;
        running = true;
        try
        {
            child.StandardInput.Close();
        }
        catch (IOException)
        {
            // The program ended before it was told that there is no input.
        }
        return Finish(child);
    }

    async Task<RunEnd> Finish(Process child)
    {
        var readers = Task.WhenAll(
            Task.Run(() => Pump(child.StandardOutput, isError: false)),
            Task.Run(() => Pump(child.StandardError, isError: true)));
        await child.WaitForExitAsync().ConfigureAwait(false);
        await Task.WhenAny(readers, Task.Delay(DrainGrace)).ConfigureAwait(false);
        running = false;

        bool stopped;
        lock (gate)
            stopped = stopRequested;
        if (stopped)
            return RunEnd.Stopped;
        var code = child.ExitCode;
        switch (code)
        {
            case ExitOk: return RunEnd.Ended;
            case ExitCompileError: return RunEnd.CompileError;
            case ExitRuntimeError: return RunEnd.RuntimeError;
            default:
                Line?.Invoke($"The program ended with exit code {code}", true);
                return RunEnd.Failed;
        }
    }

    void Pump(StreamReader reader, bool isError)
    {
        try
        {
            while (reader.ReadLine() is { } line)
                Line?.Invoke(line, isError);
        }
        catch (Exception e) when (e is IOException or ObjectDisposedException)
        {
            // The pipe was closed (or the process disposed) under us.
        }
    }

    public void Stop()
    {
        Process? held;
        lock (gate)
        {
            held = process;
            if (held is null || disposed)
                return;
            stopRequested = true;
        }
        try
        {
            if (!held.HasExited)
                held.Kill(entireProcessTree: true);
        }
        catch (AggregateException)
        {
            // Not all of the tree could be ended: end at least the process this runner started.
            try
            {
                held.Kill();
            }
            catch (Exception e) when (e is InvalidOperationException or Win32Exception or NotSupportedException)
            {
            }
        }
        catch (Exception e) when (e is InvalidOperationException or Win32Exception or NotSupportedException)
        {
            // Documented for Process.Kill and HasExited: ended already, being terminated, or not a local process.
        }
    }

    public void Dispose()
    {
        Stop();
        lock (gate)
            disposed = true;
        // Once it has ended and its output is read; until then Finish is still using the process object.
        if (!running)
            lock (gate)
                process?.Dispose();
    }
}

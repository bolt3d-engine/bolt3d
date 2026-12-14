namespace Bolt.Ide.Tests;

using Bolt.Ide.Core;

/// <summary>The only tests that start Bolt programs. Each opens one small program window for a moment, muted, and ends
/// it. Skipped when <c>BOLT_NO_WINDOW_TESTS=1</c>. The child is <c>dotnet Bolt.Ide.dll run …</c>, as the IDE starts it
/// when it was started that way.</summary>
public class RunIntegrationTests : IDisposable
{
    readonly string folder = Path.Combine(Path.GetTempPath(), "bolt-ide-tests", Guid.NewGuid().ToString("N"));

    public RunIntegrationTests() => Directory.CreateDirectory(folder);

    public void Dispose()
    {
        try { Directory.Delete(folder, recursive: true); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    /// <summary>Mute is always on; <c>--no-wait</c> (never passed by the product) lets the print-and-end program close
    /// its window at once instead of waiting for a key.</summary>
    sealed class TestLauncher(string ideDll) : IProgramLauncher
    {
        public IRun Create(string file, RunSettings settings) =>
            new ProgramRunner("dotnet", [ideDll, .. RunArguments.For(file, settings with { Mute = true }), "--no-wait"],
                Path.GetDirectoryName(file)!);

        public IRun CreateExport(string folder, IReadOnlyList<string> arguments) => new ProgramRunner("dotnet", [ideDll, .. arguments], folder);
    }

    string Program(string name, string text)
    {
        var path = Path.Combine(folder, name);
        File.WriteAllBytes(path, System.Text.Encoding.Latin1.GetBytes(text));
        return path;
    }

    static string IdeDll()
    {
        var dll = Path.Combine(AppContext.BaseDirectory, "Bolt.Ide.dll");
        Assert.True(File.Exists(dll), $"missing {dll}");
        Assert.True(File.Exists(Path.ChangeExtension(dll, ".runtimeconfig.json")), "missing Bolt.Ide.runtimeconfig.json beside Bolt.Ide.dll");
        return dll;
    }

    /// <summary>The IDE's executable is <c>bolt export</c> after the word <c>export</c>, as File > Export runs it.</summary>
    [Fact]
    public async Task ExportIsBoltExport()
    {
        var lines = new List<(string Text, bool IsError)>();
        using var run = new TestLauncher(IdeDll()).CreateExport(folder, ["export", "--help"]);
        run.Line += (text, isError) => { lock (lines) lines.Add((text, isError)); };

        var end = await run.Start().WaitAsync(TimeSpan.FromSeconds(60));

        Assert.Equal(RunEnd.Ended, end);
        lock (lines)
            Assert.Contains(lines, l => l.Text.Contains("--dotnet-inside"));
    }

    [SkipWindowTestsFact]
    public async Task PrintsAndEnds()
    {
        var file = Program("hello.bb", "Print \"hello from bolt\"\r\nEnd\r\n");
        var lines = new List<(string Text, bool IsError)>();
        using var run = new TestLauncher(IdeDll()).Create(file, new RunSettings(false, true));
        run.Line += (text, isError) => { lock (lines) lines.Add((text, isError)); };

        var end = await run.Start().WaitAsync(TimeSpan.FromSeconds(60));

        Assert.Equal(RunEnd.Ended, end);
        lock (lines)
            Assert.Contains(("hello from bolt", false), lines);
    }

    [SkipWindowTestsFact]
    public async Task Stop_EndsLoopingProgram()
    {
        var file = Program("loop.bb", "Repeat\r\nDelay 10\r\nForever\r\n");
        using var run = new TestLauncher(IdeDll()).Create(file, new RunSettings(false, true));
        var runner = Assert.IsType<ProgramRunner>(run);
        var ended = run.Start();
        try
        {
            Assert.True(run.IsRunning);
            await Task.Delay(2000);
            Assert.False(ended.IsCompleted, "the looping program ended by itself");

            run.Stop();

            Assert.Equal(RunEnd.Stopped, await ended.WaitAsync(TimeSpan.FromSeconds(10)));
            Assert.True(runner.HeldProcess!.HasExited);
            Assert.False(run.IsRunning);
        }
        finally
        {
            run.Stop();   // never leave the process behind, whatever failed above
        }
    }
}

namespace Bolt.Ide.Tests.Core;

using Bolt.Ide.Core;

/// <summary>The child is the <c>dotnet</c> host itself: these tests start no Bolt program and open no window.</summary>
public class ProgramRunnerTests
{
    static readonly string Here = Path.GetTempPath();

    static async Task<(RunEnd End, List<(string Text, bool IsError)> Lines)> RunToEnd(string executable, params string[] arguments)
    {
        var lines = new List<(string, bool)>();
        using var runner = new ProgramRunner(executable, arguments, Here);
        runner.Line += (text, isError) => { lock (lines) lines.Add((text, isError)); };
        var end = await runner.Start().WaitAsync(TimeSpan.FromSeconds(60));
        Assert.False(runner.IsRunning);
        lock (lines)
            return (end, lines.ToList());
    }

    [Fact]
    public async Task CollectsOutputAndMapsExitCodeZero()
    {
        var (end, lines) = await RunToEnd("dotnet", "--version");
        Assert.Equal(RunEnd.Ended, end);
        var line = Assert.Single(lines);
        Assert.False(line.IsError);
        Assert.False(string.IsNullOrWhiteSpace(line.Text));
    }

    [Fact]
    public async Task ExitCodeOne_IsCompileError()
    {
        var (end, lines) = await RunToEnd("dotnet", "nosuchcommand-xyz");
        Assert.Equal(RunEnd.CompileError, end);
        Assert.NotEmpty(lines);
    }

    [Fact]
    public async Task UnknownExitCode_IsFailed()
    {
        // `dotnet exec <missing dll>` ends with a code that is neither 0, 1 nor 2 (129 on Unix, a negative HRESULT on Windows).
        var (end, lines) = await RunToEnd("dotnet", "exec", "nosuch-xyz.dll");
        Assert.Equal(RunEnd.Failed, end);
        Assert.True(lines[^1].IsError);
        Assert.Matches(@"^The program ended with exit code -?\d+$", lines[^1].Text);
    }

    [Fact]
    public async Task MissingExecutable_IsFailed_WithOneErrorLine()
    {
        var (end, lines) = await RunToEnd(Path.Combine(Here, "bolt-no-such-program-xyz.exe"));
        Assert.Equal(RunEnd.Failed, end);
        var line = Assert.Single(lines);
        Assert.True(line.IsError);
        Assert.False(string.IsNullOrWhiteSpace(line.Text));
    }

    [Fact]
    public void StopBeforeStart_IsSafe()
    {
        using var runner = new ProgramRunner("dotnet", ["--version"], Here);
        runner.Stop();
        Assert.False(runner.IsRunning);
        Assert.Null(runner.HeldProcess);
    }

    [Fact]
    public async Task StopAfterTheEnd_IsSafe()
    {
        using var runner = new ProgramRunner("dotnet", ["--version"], Here);
        Assert.Equal(RunEnd.Ended, await runner.Start().WaitAsync(TimeSpan.FromSeconds(60)));
        runner.Stop();
        Assert.False(runner.IsRunning);
    }

    [Fact]
    public async Task StopTwice_AfterExit_AndAfterDispose_NeverThrows()
    {
        var runner = new ProgramRunner("dotnet", ["--version"], Here);
        Assert.Equal(RunEnd.Ended, await runner.Start().WaitAsync(TimeSpan.FromSeconds(60)));
        runner.Stop();
        runner.Stop();
        runner.Dispose();
        runner.Stop();
        runner.Dispose();
    }

    [Fact]
    public void StartTwice_IsRefused()
    {
        using var runner = new ProgramRunner(Path.Combine(Here, "bolt-no-such-program-xyz.exe"), [], Here);
        _ = runner.Start();
        Assert.Throws<InvalidOperationException>(() => { _ = runner.Start(); });
    }
}

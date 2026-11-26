using System.Diagnostics;
using System.Reflection;

namespace Bolt.Blitz.SmokeTests;

/// <summary>The built tool as a process (dotnet Bolt.Cli.dll) on small programs written to a temp folder. Each process is
/// started, and on a timeout killed with its whole tree, only through its own Process handle.</summary>
[Collection(WindowCollection.Name)]
public sealed class CliTests : IDisposable
{
    readonly string dir = Directory.CreateTempSubdirectory("bolt-cli-smoke-").FullName;

    public void Dispose() => Directory.Delete(dir, true);

    /// <summary>The built tool, as the build of the test project says (assembly metadata "BoltCliPath"); a missing file fails with its path.</summary>
    static string ToolPath()
    {
        var path = typeof(CliTests).Assembly.GetCustomAttributes<System.Reflection.AssemblyMetadataAttribute>()
            .FirstOrDefault(a => a.Key == "BoltCliPath")?.Value;
        Assert.True(path is not null, "the test project does not say where Bolt.Cli.dll is (assembly metadata BoltCliPath)");
        Assert.True(File.Exists(path), $"the built tool is missing: expected {path} (build tools/Bolt.Cli in the same configuration)");
        return path;
    }

    string Write(string name, string text)
    {
        var path = Path.Combine(dir, name);
        File.WriteAllText(path, text);
        return path;
    }

    sealed record Result(int Exit, string Out, string Err);

    Result Bolt(string stdin, params string[] args)
    {
        var start = new ProcessStartInfo("dotnet")
        {
            WorkingDirectory = dir,
            RedirectStandardInput = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };
        start.ArgumentList.Add(ToolPath());
        foreach (var a in args) start.ArgumentList.Add(a);
        using var process = Process.Start(start)!;
        try
        {
            var output = process.StandardOutput.ReadToEndAsync();
            var error = process.StandardError.ReadToEndAsync();
            process.StandardInput.Write(stdin);
            process.StandardInput.Close();
            if (!process.WaitForExit(60_000)) Assert.Fail("bolt did not end within 60 s");
            return new Result(process.ExitCode, output.Result.Replace("\r\n", "\n"), error.Result.Replace("\r\n", "\n"));
        }
        finally
        {
            if (!process.HasExited) process.Kill(entireProcessTree: true);
        }
    }

    [Fact]
    public void A_compile_error_is_on_stderr_with_exit_code_1()
    {
        var r = Bolt("", "run", Write("bad.bb", "Print 1\na = \n"));
        Assert.Equal(1, r.Exit);
        Assert.Equal("", r.Out);
        Assert.Matches(@"bad\.bb\(2,\d+\): .+", r.Err);
    }

    [Fact]
    public void A_runtime_error_is_on_stderr_with_the_call_stack_and_exit_code_2()
    {
        var r = Bolt("", "run", Write("fail.bb", "F(0)\nFunction F(d)\n Return 1 / d\nEnd Function"), "--no-wait");
        Assert.Equal(2, r.Exit);
        Assert.Contains("fail.bb(3): Integer divide by zero", r.Err);
        Assert.Contains("  at f (", r.Err);
        Assert.EndsWith("  at main program\n", r.Err);
    }

    [Fact]
    public void Release_mode_runs_a_program_to_its_end_without_waiting_and_without_a_call_stack()
    {
        var ok = Bolt("", "run", Write("ok.bb", "Print \"hello\""), "--release");
        Assert.Equal(0, ok.Exit);
        Assert.Equal("hello\n", ok.Out);
        var fail = Bolt("", "run", Write("fail.bb", "d = 0\na = 1 / d"), "--release");
        Assert.Equal(2, fail.Exit);
        Assert.DoesNotContain("  at ", fail.Err);
    }

    [Fact]
    public void No_wait_ends_a_debug_mode_program_at_once_and_the_program_reads_its_command_line()
    {
        var r = Bolt("", "run", Write("args.bb", "Print CommandLine()"), "--no-wait", "--", "level", "2");
        Assert.Equal(0, r.Exit);
        Assert.Equal("level 2\n", r.Out);
    }

    [Fact]
    public void Check_lists_the_missing_commands_and_exits_0()
    {
        var r = Bolt("", "check", Write("m.bb", "Print 1\nCreateTerrain(16)\nCreateSprite()"));   // out of scope in milestone 2
        Assert.Equal(0, r.Exit);
        Assert.Equal("ok\nmissing: CreateSprite\nmissing: CreateTerrain\n", r.Out);
    }

    [Fact]
    public void The_debugger_reads_its_commands_from_standard_input()
    {
        var r = Bolt("p a\nc\n", "run", Write("stop.bb", "a = 6\nStop\nPrint a * 7"), "--no-wait");
        Assert.Equal(0, r.Exit);
        Assert.Contains("stop.bb(2)\n  Stop\n> a% = 6\n> ", r.Out);
        Assert.EndsWith("42\n", r.Out);
    }

    [Fact]
    public void Bad_usage_is_exit_code_64()
    {
        var r = Bolt("", "run", "--bogus");
        Assert.Equal(64, r.Exit);
        Assert.Contains("Usage:", r.Err);
    }
}

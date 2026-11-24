using System.Diagnostics;
using System.Text;
using System.Text.RegularExpressions;
using Bolt.Blitz.Tests.Conformance;

namespace Bolt.Blitz.Tests.Final;

/// <summary>Builds, once per test class, a small runner app that loads a Blitz program with the public API, runs it and
/// prints its runtime error; runs programs in it as child processes; and deletes its folder when the class is done.
/// The runner is a file-based C# app (`#:project` on src/Bolt.Blitz) built with build servers off, so no MSBuild or
/// compiler server outlives the tests; every child is waited for, and killed (by its own handle) when it hangs.</summary>
public sealed class StackRunner : IDisposable
{
    const string Source = """
        #:property PublishAot=false
        using Bolt.Blitz;
        var source = File.ReadAllText(args[0]);
        try
        {
            BlitzProgram.LoadFromText("m.bb", source, new BlitzRunOptions { Host = new TestHost(), Debug = args[1] == "debug" }).Run();
            Console.WriteLine("ENDED");
        }
        catch (BlitzRuntimeException e) { Console.WriteLine("ERROR " + e.Message); }
        """;

    readonly string folder = Path.Combine(Path.GetTempPath(), "bolt-stack-runner-" + Environment.ProcessId + "-" + Guid.NewGuid().ToString("N")[..8]);
    readonly Lazy<string> runner;

    public StackRunner() => runner = new(Build);

    string Build()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "src", "Bolt.Blitz", "Bolt.Blitz.csproj"))) dir = dir.Parent;
        Assert.NotNull(dir);
        var project = Path.Combine(dir!.FullName, "src", "Bolt.Blitz", "Bolt.Blitz.csproj").Replace('\\', '/');
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, "runner.cs"), $"#:project {project}\n" + Source);
        var output = Path.Combine(folder, "bin");
        var (code, text) = Run("dotnet", ["build", "runner.cs", "--disable-build-servers", "-p:UseSharedCompilation=false", "-o", output]);
        Assert.True(code == 0, "the runner did not build:\n" + text);
        return Path.Combine(output, "runner.dll");
    }

    (int ExitCode, string Output) Run(string file, IEnumerable<string> arguments)
    {
        var start = new ProcessStartInfo(file, arguments)
        {
            WorkingDirectory = folder,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };
        start.Environment["DOTNET_CLI_USE_MSBUILD_SERVER"] = "0";
        start.Environment["MSBUILDDISABLENODEREUSE"] = "1";
        using var process = Process.Start(start)!;
        var stdout = process.StandardOutput.ReadToEndAsync();
        var stderr = process.StandardError.ReadToEndAsync();
        if (!process.WaitForExit(TimeSpan.FromMinutes(3)))
        {
            try { process.Kill(entireProcessTree: true); } catch (InvalidOperationException) { }
            process.WaitForExit();
            Assert.Fail($"{file} did not finish in 3 minutes");
        }
        process.WaitForExit();
        return (process.ExitCode, stdout.Result + stderr.Result);
    }

    /// <summary>The runner's last ERROR or ENDED line (or what it printed instead) and its exit code.</summary>
    public (string Output, int ExitCode) RunProgram(string source, bool debug)
    {
        var dll = runner.Value;
        var program = Path.Combine(folder, $"p{Guid.NewGuid():N}.bb");
        File.WriteAllText(program, source);
        try
        {
            var (code, text) = Run("dotnet", [dll, program, debug ? "debug" : "release"]);
            var lines = text.Split('\n').Select(l => l.Trim()).Where(l => l.StartsWith("ERROR ") || l == "ENDED").ToList();
            return (lines.LastOrDefault() ?? "(nothing printed) " + text.Split('\n').FirstOrDefault(), code);
        }
        finally { TryDelete(() => File.Delete(program)); }
    }

    public void Dispose() => TryDelete(() => { if (Directory.Exists(folder)) Directory.Delete(folder, recursive: true); });

    /// <summary>Cleanup never throws: a few tries (a just-exited child may still hold a file), then it gives up.</summary>
    static void TryDelete(Action delete)
    {
        for (var attempt = 0; attempt < 5; attempt++)
        {
            try
            {
                delete();
                return;
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                Thread.Sleep(200);
            }
        }
    }
}

/// <summary>Final review I-1: unbounded recursion must end in Blitz's "Stack overflow!" at a Blitz line even when deep
/// acyclic chains of functions with large frames hang off the recursion, in both modes.
///
/// A real stack overflow kills the whole process (a CLR StackOverflowException cannot be caught, on any thread), so each
/// program runs in a child process (<see cref="StackRunner"/>). A regression shows as a child that dies without printing
/// the error.</summary>
[Collection(BlitzProgramsCollection.Name)]
public class StackDepthTests(StackRunner runner) : IClassFixture<StackRunner>
{
    (string Output, int ExitCode) RunIsolated(string source, bool debug) => runner.RunProgram(source, debug);

    void AssertStackOverflow(string source, bool debug)
    {
        var (output, exitCode) = RunIsolated(source, debug);
        Assert.Matches(new Regex(@"^ERROR m\.bb\(\d+\): Stack overflow!$"), output);
        Assert.Equal(0, exitCode);
    }

    /// <summary>R recurses without end; each call first runs C1, which calls C2 ... C<paramref name="length"/>, each with
    /// <paramref name="locals"/> string locals.</summary>
    static string Chain(int length, int locals)
    {
        var s = new StringBuilder("Print R(1)\nFunction R(n)\n x = C1(n)\n Return R(n + x)\nEnd Function\n");
        for (var k = 1; k <= length; k++)
        {
            s.Append($"Function C{k}(n)\n");
            for (var j = 0; j < locals; j++) s.Append($" Local s{j}$\n");
            s.Append(k < length ? $" Return C{k + 1}(n)\n" : " Return 1\n").Append("End Function\n");
        }
        return s.ToString();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Recursion_with_a_chain_of_40_functions_of_600_locals_is_a_stack_overflow(bool debug) =>
        AssertStackOverflow(Chain(40, 600), debug);

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Recursion_with_a_chain_of_10_functions_of_600_locals_is_a_stack_overflow(bool debug) =>
        AssertStackOverflow(Chain(10, 600), debug);

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Recursion_with_a_chain_of_200_functions_of_5_locals_is_a_stack_overflow(bool debug) =>
        AssertStackOverflow(Chain(200, 5), debug);

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Recursion_through_a_function_with_5000_locals_is_a_stack_overflow(bool debug)
    {
        var s = new StringBuilder("Print R(1)\nFunction R(n)\n x = Wide(n)\n Return R(n + x)\nEnd Function\nFunction Wide(n)\n");
        for (var j = 0; j < 5000; j++) s.Append($" Local v{j} = n + {j}\n");
        s.Append(" Return v4999 - v4998\nEnd Function\n");
        AssertStackOverflow(s.ToString(), debug);
    }

    [Fact]
    public void A_deep_but_finite_chain_runs_to_its_end()
    {
        var (output, exitCode) = RunIsolated(Chain(200, 5).Replace("Return R(n + x)", "If n > 3 Then Return n\n Return R(n + x)"), false);
        Assert.Equal("ENDED", output);
        Assert.Equal(0, exitCode);
    }
}

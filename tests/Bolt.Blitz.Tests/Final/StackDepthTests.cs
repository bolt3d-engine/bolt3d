using System.Diagnostics;
using System.Text;
using System.Text.RegularExpressions;
using Bolt.Blitz.Tests.Conformance;

namespace Bolt.Blitz.Tests.Final;

/// <summary>Final review I-1: unbounded recursion must end in Blitz's "Stack overflow!" at a Blitz line even when deep
/// acyclic chains of functions with large frames hang off the recursion, in both modes.
///
/// A real stack overflow kills the whole process (a CLR StackOverflowException cannot be caught, on any thread), so each
/// program runs in a child process: a file-based C# app (`dotnet run runner.cs`) that references src/Bolt.Blitz, loads the
/// program with the public API and prints the runtime error. The test kills only the process it started (and its tree)
/// if it does not finish in time. A regression shows as a child that dies without printing the error.</summary>
[Collection(BlitzProgramsCollection.Name)]
public class StackDepthTests
{
    const string Runner = """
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

    static readonly Lazy<string> RunnerDirectory = new(() =>
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "src", "Bolt.Blitz", "Bolt.Blitz.csproj"))) dir = dir.Parent;
        Assert.NotNull(dir);
        var project = Path.Combine(dir!.FullName, "src", "Bolt.Blitz", "Bolt.Blitz.csproj").Replace('\\', '/');
        var folder = Path.Combine(Path.GetTempPath(), "bolt-stack-runner-" + Environment.ProcessId);
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, "runner.cs"), $"#:project {project}\n" + Runner);
        return folder;
    });

    /// <summary>The runner's output line and exit code for the program.</summary>
    static (string Output, int ExitCode) RunIsolated(string source, bool debug)
    {
        var folder = RunnerDirectory.Value;
        var program = Path.Combine(folder, $"p{Guid.NewGuid():N}.bb");
        File.WriteAllText(program, source);
        var start = new ProcessStartInfo("dotnet", ["run", "runner.cs", "--", program, debug ? "debug" : "release"])
        {
            WorkingDirectory = folder,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
        };
        using var process = Process.Start(start)!;
        var stdout = process.StandardOutput.ReadToEndAsync();
        var stderr = process.StandardError.ReadToEndAsync();
        if (!process.WaitForExit(TimeSpan.FromMinutes(3)))
        {
            process.Kill(entireProcessTree: true);
            Assert.Fail("the runner did not finish in 3 minutes");
        }
        var lines = stdout.Result.Split('\n').Select(l => l.Trim()).Where(l => l.StartsWith("ERROR ") || l == "ENDED").ToList();
        return (lines.LastOrDefault() ?? "(nothing printed) " + stderr.Result.Split('\n').FirstOrDefault(), process.ExitCode);
    }

    static void AssertStackOverflow(string source, bool debug)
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

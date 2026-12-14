using Bolt.Blitz;
using Bolt.Export;

namespace Bolt.Export.Tests;

/// <summary>Runs one Blitz program on a <see cref="TestHost"/> twice, once through the expression trees and once through
/// its printed C#, and gives the two transcripts, errors included as <c>bolt run</c> shows them (<c>file(line):
/// message</c>, then the Blitz call stack in debug mode). Trees are the reference: a difference is a bug of the
/// printer.</summary>
static class BothWays
{
    const string File = "main.bb";

    /// <summary>Stack for both runs: more than a test thread has, as <c>bolt run</c> binds and runs on the main thread (8 MB
    /// on macOS and Linux), so a long expression binds and endless recursion stops with "Stack overflow!" both ways.</summary>
    const int StackSize = 16 * 1024 * 1024;

    /// <summary>The transcripts of the trees and of the printed C#, both in release mode unless <paramref name="debug"/>.
    /// Both run on one thread of <see cref="StackSize"/>. <paramref name="debugger"/> makes each run's debugger, which may
    /// write to the transcript.</summary>
    public static (string Trees, string Printed) Run(string source, bool debug = false, Func<TextWriter, IBlitzDebugger>? debugger = null)
    {
        (string, string) result = default;
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            try { result = RunHere(source, debug, debugger); }
            catch (Exception e) { failure = e; }
        }, StackSize);
        thread.Start();
        thread.Join();
        if (failure is not null) System.Runtime.ExceptionServices.ExceptionDispatchInfo.Throw(failure);
        return result;
    }

    static (string Trees, string Printed) RunHere(string source, bool debug, Func<TextWriter, IBlitzDebugger>? debugger)
    {
        var trees = Transcript(host => BlitzProgram.LoadFromText(File, source, Options(host, debug, debugger)).Run());
        var bound = BlitzProgram.Bind(ProgramLoader.LoadFromText(File, source), Options(null, debug, null));
        var program = RoslynBackend.Load(ProgramPrinter.Print(ProgramCompiler.Trees(bound), name => name));
        var printed = Transcript(host => program.Run(Options(host, debug, debugger)));
        return (trees, printed);
    }

    static BlitzRunOptions Options(TestHost? host, bool debug, Func<TextWriter, IBlitzDebugger>? debugger) =>
        new() { Host = host, Debug = debug, Debugger = host is null ? null : debugger?.Invoke(host.Output) };

    /// <summary>What the run printed, then its runtime error as <c>bolt run</c> writes it to stderr.</summary>
    static string Transcript(Action<TestHost> run)
    {
        var host = new TestHost();
        try { run(host); }
        catch (BlitzRuntimeException e)
        {
            host.Output.WriteLine(e.Message);
            foreach (var frame in e.BlitzStack)
                host.Output.WriteLine(frame.Function.Length == 0 ? "  at main program" : $"  at {frame.Function} ({frame.Position.File}({frame.Position.Line}))");
        }
        return host.Output.ToString();
    }
}

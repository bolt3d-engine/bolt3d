using Bolt.Blitz.Oracle;

namespace Bolt.Blitz.Tests.Conformance;

/// <summary>Compiled Blitz programs share static slots (the running runtime, the current statement), so only one runs at a
/// time per process: every test class that runs programs joins this collection, which xUnit runs serially.</summary>
[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class BlitzProgramsCollection
{
    public const string Name = "Blitz programs";
}

/// <summary>Runs Blitz source on a <see cref="TestHost"/>. With the environment variable BOLT_ORACLE=1 and real Blitz3D
/// installed, <see cref="Output"/> also runs the program on Blitz3D and asserts that both print the same.</summary>
static class BlitzRun
{
    public const string File = "m.bb";

    /// <summary>BOLT_ORACLE=1 asks for the comparison; then a missing Blitz3D fails the test rather than skipping it.</summary>
    static bool UseOracle
    {
        get
        {
            if (Environment.GetEnvironmentVariable("BOLT_ORACLE") != "1") return false;
            Assert.True(Blitz3DOracle.IsAvailable,
                "BOLT_ORACLE=1 but real Blitz3D was not found: set BOLT_BLITZ3D to the Blitz3D folder or install it in Original/Blitz3D.");
            return true;
        }
    }

    /// <summary>BOLT_RELEASE=1 compiles every program in release mode, to check that debug mode changes no output (the
    /// tests of debug-only checks then fail, as expected).</summary>
    static bool ForceRelease => Environment.GetEnvironmentVariable("BOLT_RELEASE") == "1";

    public static BlitzProgram Load(string source, IBlitzHost host, bool debug = true) =>
        BlitzProgram.LoadFromText(File, source, new BlitzRunOptions { Host = host, Debug = debug && !ForceRelease });

    /// <summary>What the program prints, with "\n" line ends.</summary>
    public static string Output(string source, string input = "", bool debug = true)
    {
        var host = new TestHost(input);
        Load(source, host, debug).Run();
        var output = host.Output.ToString();
        if (UseOracle)
        {
            var blitz = Blitz3DOracle.Run(source, input.Length == 0 || input.EndsWith('\n') ? input : input + "\n");
            Assert.True(blitz == output, $"Blitz3D printed:\n[{blitz}]\nBolt printed:\n[{output}]");
        }
        return output;
    }

    /// <summary>The runtime error the program stops with (not checked against the oracle).</summary>
    public static BlitzRuntimeException Fails(string source, string input = "") =>
        Assert.Throws<BlitzRuntimeException>(() => Load(source, new TestHost(input)).Run());

    /// <summary>Like <see cref="Output"/> for programs that use sockets: the run binds to 127.0.0.1 only (never the oracle:
    /// Blitz3D must not listen), in debug or release mode. Delay waits for real, so the peer's bytes can arrive meanwhile;
    /// <paramref name="options"/> may change the run's other options (its working directory, say).</summary>
    public static string LoopbackOutput(string source, bool debug = true, Action<BlitzRunOptions>? options = null)
    {
        var host = RealTimeHost();
        LoadLoopback(source, host, debug, options).Run();
        return host.Output.ToString();
    }

    /// <summary>The runtime error a socket program stops with, bound to 127.0.0.1 only, in debug or release mode (Delay
    /// waits for real).</summary>
    public static BlitzRuntimeException LoopbackFails(string source, bool debug = true, Action<BlitzRunOptions>? options = null) =>
        Assert.Throws<BlitzRuntimeException>(() => LoadLoopback(source, RealTimeHost(), debug, options).Run());

    public static BlitzProgram LoadLoopback(string source, IBlitzHost host, bool debug = true, Action<BlitzRunOptions>? options = null)
    {
        var o = new BlitzRunOptions { Host = host, Debug = debug && !ForceRelease, SocketBindAddress = System.Net.IPAddress.Loopback };
        options?.Invoke(o);
        return BlitzProgram.LoadFromText(File, source, o);
    }

    static TestHost RealTimeHost()
    {
        var host = new TestHost();
        host.Delayed += milliseconds => Thread.Sleep(Math.Max(0, milliseconds));
        return host;
    }

    /// <summary>The compile error of the program.</summary>
    public static BlitzCompileException CompileError(string source) =>
        Assert.Throws<BlitzCompileException>(() => Load(source, new TestHost()));
}

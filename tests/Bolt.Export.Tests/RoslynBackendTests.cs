using Bolt.Blitz;

namespace Bolt.Export.Tests;

/// <summary>The test back end itself: hand-written C# in the shape a printed program has compiles, loads and runs on the
/// runtime, and a compile error names the line it is on.</summary>
public class RoslynBackendTests
{
    [Fact] public void A_printed_program_loads_and_runs()
    {
        var program = RoslynBackend.Load("""
            namespace BoltGame;
            using B = global::Bolt.Blitz.PrintedCode;
            public static class Game
            {
                static void Main_() { B.Statement = 0; global::Bolt.Blitz.ConsoleCommands.Print(B.Runtime, "hello " + B.Divide(7, 2)); }
                public static global::Bolt.Blitz.PrintedProgram Program { get; } = new(Main_, () => { }, ["main.bb"], [0, 1, 1], false);
            }
            """);
        var host = new TestHost();
        program.Run(new BlitzRunOptions { Host = host });
        Assert.Equal("hello 3\n", host.Output.ToString());
    }

    [Fact] public void Compile_errors_name_the_printed_line()
    {
        var e = Assert.Throws<InvalidOperationException>(() => RoslynBackend.Load("namespace BoltGame;\npublic static class Game\n{\n    static int x = undefined_name;\n}\n"));
        Assert.Contains("CS0103", e.Message);
        Assert.Contains("static int x = undefined_name;", e.Message);
    }
}

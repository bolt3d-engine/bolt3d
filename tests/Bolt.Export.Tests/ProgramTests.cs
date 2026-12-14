using Bolt.Blitz;
using Bolt.Export;

namespace Bolt.Export.Tests;

/// <summary>Whole programs printed as one C# file: run both ways (trees and printed C#) they give the same transcript,
/// errors included; the file names no path of the maker's computer; the storage class has no static constructor and
/// every run starts clean.</summary>
public class ProgramTests
{
    [Fact] public void Endless_recursion_stops_with_Blitz_error()
    {
        foreach (var source in new[] {
            "Function f(n)\nReturn f(n + 1)\nEnd Function\nf(0)",
            "Function a(n)\nReturn b(n)\nEnd Function\nFunction b(n)\nReturn a(n + 1)\nEnd Function\na(0)",
            "Function big(n)\nLocal " + string.Join(", ", Enumerable.Range(0, 300).Select(i => $"x{i}#")) + "\nReturn big(n + 1)\nEnd Function\nbig(0)" })
        {
            var (trees, printed) = BothWays.Run(source);
            Assert.Contains("Stack overflow!", printed);
            Assert.Equal(trees, printed);
        }
    }

    [Fact] public void No_path_of_the_maker_is_printed()
    {
        var root = Directory.CreateTempSubdirectory("bolt print ")!.FullName;
        Directory.CreateDirectory(Path.Combine(root, "game", "lib"));
        File.WriteAllText(Path.Combine(root, "shared café.bb"), "Function twice(x)\nReturn x * 2\nEnd Function");
        File.WriteAllText(Path.Combine(root, "game", "lib", "it's.bb"), "Global g = 3");
        // Blitz source is Latin-1, so the Include's "é" is written as one byte.
        File.WriteAllText(Path.Combine(root, "game", "main.bb"),
            "Include \"../shared café.bb\"\nInclude \"lib/it's.bb\"\nPrint twice(g)\nx = 1 / (g - 3)", System.Text.Encoding.Latin1);
        var printed = BlitzPrinter.PrintFile(Path.Combine(root, "game", "main.bb"));
        Assert.DoesNotContain(root, printed.Code);
        Assert.DoesNotContain(root.Replace('\\', '/'), printed.Code);
        Assert.Equal(["main.bb", "../shared café.bb", "lib/it's.bb"], printed.Files);
        var host = new TestHost();
        var e = Assert.Throws<BlitzRuntimeException>(() => RoslynBackend.Load(printed.Code).Run(new BlitzRunOptions { Host = host }));
        Assert.Equal("main.bb(4): Integer divide by zero", e.Message);
        Assert.Equal("6\n", host.Output.ToString());
    }

    /// <summary>No class of the printed file has a static constructor (one runs at a time the runtime picks, and Native AOT
    /// must not have to run code to start a class): P, Game and every Type class, in release and debug mode.</summary>
    [Theory, InlineData(false), InlineData(true)] public void Printed_storage_has_no_static_constructor(bool debug)
    {
        var source = "Type thing\nField n, s$, o.thing\nEnd Type\nGlobal g$ = \"x\"\nDim a(3)\nData 1, \"y\"\n"
            + "t.thing = New thing\nt\\s = g\nPrint t\\s\nFunction f(x)\nReturn x\nEnd Function";
        var code = ProgramPrinter.Print(ProgramCompiler.Trees(BlitzProgram.Bind(ProgramLoader.LoadFromText("main.bb", source),
            new BlitzRunOptions { Debug = debug })), name => name);
        var types = RoslynBackend.CompileAssembly(code).GetTypes().Where(t => t.Namespace == "BoltGame" && !t.IsNested).ToList();
        Assert.Contains(types, t => t.Name == "P");
        Assert.Contains(types, t => t.Name == "Game");
        Assert.Contains(types, t => t.Name == "T_thing");
        Assert.All(types, t => Assert.True(t.TypeInitializer is null, $"{t.Name} has a static constructor"));
        Assert.DoesNotContain("static P()", BlitzPrinter.PrintFile(SampleFile("bounce")).Code);
    }

    [Fact] public void A_second_run_starts_clean()
    {
        var program = RoslynBackend.Load(BlitzPrinter.PrintFile(Write("Global n\nn = n + 1\nPrint n")).Code);
        var host = new TestHost();
        program.Run(new BlitzRunOptions { Host = host });
        program.Run(new BlitzRunOptions { Host = host });
        Assert.Equal("1\n1\n", host.Output.ToString());
    }

    // ----- beyond the plan's tests -----

    /// <summary>The file's parts, in order: the pragmas, the header naming the Bolt version (without a commit) and the main
    /// file, the namespace and alias, the Type classes, P with fields that have no initialiser, and Game.</summary>
    [Fact] public void The_file_has_its_parts_in_order()
    {
        var code = BlitzPrinter.PrintFile(Write("Type thing\nField n, s$, o.thing\nEnd Type\nGlobal g$\nDim a(3)\nt.thing = New thing\nPrint g")).Code;
        var lines = code.Replace("\r\n", "\n").Split('\n');
        Assert.Equal(StatementPrinter.Pragmas, lines[0]);
        Assert.Matches(@"^// Printed by Bolt [0-9][^+ ]* from ""main\.bb""\.$", lines[2]);
        string[] order = ["namespace BoltGame;", "using B = global::Bolt.Blitz.PrintedCode;", "public sealed class T_thing : global::Bolt.Blitz.BlitzObject",
            "public static class P", "public static string g_g;", "public static int[] a_a;", "public static global::Bolt.Blitz.BlitzObjectList l_thing;",
            "public static global::Bolt.Blitz.BlitzData data;", "public static void NewRun()", "public static void Main_()", "public static class Game"];
        var at = order.Select(text => Array.FindIndex(lines, l => l.Trim() == text)).ToArray();
        Assert.All(at, (index, k) => Assert.True(index >= 0, $"no line {order[k]}"));
        Assert.Equal(at.Order(), at);
    }

    [Fact] public void Types_lists_and_data_run_the_same()
    {
        var (trees, printed) = BothWays.Run("""
            Type point
              Field x, y#, name$, nxt.point, v[2]
            End Type
            p.point = New point
            p\x = 3 : p\y = 1.5 : p\name = "a" : p\v[1] = 7
            q.point = New point
            q\nxt = p
            Print Str(q)
            For e.point = Each point : Print e\x : Next
            Delete p
            Print Str(q)
            Print Str(p)
            Delete Each point
            Print Str(First point)
            Restore d : Read a, b#, c$ : Print a + b + c
            .d
            Data 4, 2.5, "x"
            Global s$ = "g" : Print s + "!"
            Dim m(2, 3) : m(1, 2) = 5 : Print m(1, 2)
            Local w[3] : w[2] = 6 : Print w[2]
            """);
        Assert.Equal(trees, printed);
        Assert.Contains("[0,0.0,\"\",[3,1.5,\"a\",[NULL],???],???]", trees);
    }

    [Fact] public void Commands_used_as_values_and_sequences_run_the_same()
    {
        var (trees, printed) = BothWays.Run("x = 1 : If x Then Print \"yes\" Else Print \"no\"\nPrint Str(x) + Chr(65)\nSeedRnd 3 : Print Rand(1, 1)");
        Assert.Equal(trees, printed);
    }

    [Fact] public void Debug_mode_runs_the_same()
    {
        foreach (var source in new[] {
            "Dim a(2)\nFor i = 0 To 3 : a(i) = i : Next",
            "Function f(n)\nIf n = 0 Then x = 1 / n\nReturn f(n - 1)\nEnd Function\nPrint f(2)",
            "Global g = 4\nType t\nField n\nEnd Type\nu.t = New t\nDelete u\nPrint u\\n" })
        {
            var (trees, printed) = BothWays.Run(source, debug: true);
            Assert.Equal(trees, printed);
        }
    }

    [Fact] public void Functions_objects_and_arrays_run_the_same()
    {
        foreach (var debug in new[] { false, true })
            foreach (var source in new[] {
                "Type n\nField v, s$\nEnd Type\nGlobal head.n = New n\nFunction make.n(v, s$ = \"d\")\nm.n = New n : m\\v = v : m\\s = s\nReturn m\nEnd Function\nx.n = make(3) : Print x\\s + x\\v\nInsert x Before First n\nFor e.n = Each n : Print e\\v : Next\nPrint Handle(x) + Handle(head)\ny.n = Object.n(Handle(x)) : Print y\\v",
                "s$ = \"b\"\nSelect s\nCase \"a\" : Print 1\nCase \"b\" : Print 2\nEnd Select\nf# = -2.5 : Print Int(f) + Floor(f) + (f > -3) + (s < \"c\")",
                "Function sum(a[3])\nFor i = 0 To 3 : t = t + a[i] : Next\nReturn t\nEnd Function\nLocal w[3] : w[1] = 2 : w[3] = 5 : Print sum(w)",
                "Dim d$(2, 2) : d(2, 1) = \"é\" : Print d(2, 1) + Len(d(0, 0))\nDim d$(1, 1) : Print d(1, 1) = \"\"",
                "x = 10 : While x > 0 : x = x - 3 : If x = 4 Then Exit\nWend : Print x Shl 2 Xor 5 Or 1 And 3 : Print -x Sar 1 : Print ~x",
                "Restore b : Read f#, i, s$ : Print f + i + s\n.a\nData 1\n.b\nData -1.25, -7, \"q\"\nRead z : Print z" })
            {
                var (trees, printed) = BothWays.Run(source, debug);
                Assert.Equal(trees, printed);
            }
    }

    /// <summary>The debugger sees the same places, call stacks, locals and globals both ways (the printed debug tables).</summary>
    [Fact] public void The_debugger_sees_the_same()
    {
        var (trees, printed) = BothWays.Run("""
            Type t
              Field n
            End Type
            Global g = 4, name$ = "x"
            Dim a#(2)
            Function f(p, q$)
              Local w[1], o.t = New t
              Stop
              Return p + 1
            End Function
            Print f(2, "s")
            """, debug: true, debugger: output => new Recorder(output));
        Assert.Contains("Locals: p%=2 q$=s w%[1]=Int32[] o.t=T_t", printed);
        Assert.Equal(trees.Replace("T$t", "T_t"), printed);
    }

    /// <summary>Writes each pause to the transcript and steps over five times.</summary>
    sealed class Recorder(TextWriter output) : IBlitzDebugger
    {
        int steps;

        public DebugAction Paused(DebugPause pause)
        {
            static string Show(DebugVariable v) => $"{v.Name}{v.Type}={v.Value switch { null => "null", Array a => a.GetType().Name, BlitzObject o => o.GetType().Name, var x => x }}";
            output.WriteLine($"Pause at {pause.Position.File}({pause.Position.Line}); stack: {string.Join(" < ", pause.Stack.Select(f => f.Function))}");
            output.WriteLine("Locals: " + string.Join(" ", pause.Locals.Select(Show)));
            output.WriteLine("Globals: " + string.Join(" ", pause.Globals.Select(Show)));
            return ++steps < 5 ? DebugAction.StepOver : DebugAction.Continue;
        }
    }

    [Fact] public void Gosub_and_end_run_the_same()
    {
        var (trees, printed) = BothWays.Run("Gosub a\nPrint 2\nEnd\n.a\nPrint 1\nReturn");
        Assert.Equal("1\n2\n", trees);
        Assert.Equal(trees, printed);
    }

    [Theory]
    [InlineData("/r/game/main.bb", "/r/game/main.bb", "main.bb")]
    [InlineData("/r/game/main.bb", "/r/game/lib/a b.bb", "lib/a b.bb")]
    [InlineData("/r/game/main.bb", "/r/shared.bb", "../shared.bb")]
    public void Names_are_relative_to_the_main_folder(string main, string file, string name) =>
        Assert.Equal(name, BlitzPrinter.RelativeTo(main)(file));

    [Fact] public void A_file_on_another_drive_keeps_its_name_only()
    {
        if (!OperatingSystem.IsWindows()) return;
        Assert.Equal("x.bb", BlitzPrinter.RelativeTo(@"C:\game\main.bb")(@"D:\lib\x.bb"));
        Assert.Equal("lib/x.bb", BlitzPrinter.RelativeTo(@"C:\game\main.bb")(@"C:\game\lib\x.bb"));
    }

    /// <summary>Every sample and game prints and the printed C# compiles, in release and debug mode.</summary>
    [Fact] public void Every_sample_prints_and_compiles()
    {
        var root = Root();
        var programs = Directory.GetFiles(Path.Combine(root, "samples", "blitz"), "main.bb", SearchOption.AllDirectories);
        Assert.NotEmpty(programs);
        foreach (var file in programs)
            foreach (var debug in new[] { false, true })
            {
                var trees = ProgramCompiler.Trees(BlitzProgram.Bind(ProgramLoader.Load(file), new BlitzRunOptions { Debug = debug }));
                var code = ProgramPrinter.Print(trees, BlitzPrinter.RelativeTo(file));
                try { RoslynBackend.CompileAssembly(code); }
                catch (InvalidOperationException e) { Assert.Fail($"{Path.GetRelativePath(root, file)} (debug {debug}): {e.Message}"); }
            }
    }

    // ----- helpers -----

    static string Root()
    {
        var root = AppContext.BaseDirectory;
        while (!File.Exists(Path.Combine(root, "Bolt.sln"))) root = Path.GetDirectoryName(root)!;
        return root;
    }

    static string SampleFile(string name) => Path.Combine(Root(), "samples", "blitz", name, "main.bb");

    /// <summary>Writes <paramref name="source"/> as main.bb in a new folder of its own and gives its path.</summary>
    static string Write(string source)
    {
        var file = Path.Combine(Directory.CreateTempSubdirectory("bolt-print").FullName, "main.bb");
        File.WriteAllText(file, source);
        return file;
    }
}

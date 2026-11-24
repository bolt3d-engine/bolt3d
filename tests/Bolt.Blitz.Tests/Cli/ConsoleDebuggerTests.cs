using Bolt.Blitz.Tests.Conformance;
using Bolt.Cli;

namespace Bolt.Blitz.Tests.Cli;

/// <summary>The console debugger, driven through a scripted reader on programs paused by Stop: what each command prints
/// and how the program goes on.</summary>
[Collection(BlitzProgramsCollection.Name)]
public class ConsoleDebuggerTests
{
    const string Help = "c continue, s step, o step over, bt call stack, p <name> print, l list variables, q quit, h help";

    /// <summary>Runs the program with a debugger fed <paramref name="commands"/> (one per line); returns the debugger's
    /// transcript and the program's own output.</summary>
    static (string Transcript, string Output) Session(string source, string commands)
    {
        var lines = source.Replace("\r\n", "\n").Split('\n');
        var transcript = new StringWriter { NewLine = "\n" };
        var debugger = new ConsoleDebugger(new StringReader(commands), transcript,
            p => p.File == BlitzRun.File && p.Line >= 1 && p.Line <= lines.Length ? lines[p.Line - 1] : null);
        var host = new TestHost();
        var options = new BlitzRunOptions { Host = host, Debugger = debugger };
        BlitzProgram.LoadFromText(BlitzRun.File, source, options).Run();
        return (transcript.ToString(), host.Output.ToString());
    }

    static string Transcript(string source, string commands) => Session(source, commands).Transcript;

    const string Simple = "Global g = 7\na = 1\nStop\na = 2\nPrint a";

    [Fact]
    public void A_pause_shows_where_the_program_is_the_source_line_and_a_prompt()
    {
        var (transcript, output) = Session(Simple, "c\n");
        Assert.Equal("m.bb(3)\n  Stop\n> ", transcript);
        Assert.Equal("2\n", output);
    }

    [Fact]
    public void The_source_line_is_shown_without_its_indentation()
    {
        Assert.StartsWith("m.bb(2)\n  Stop\n", Transcript("a = 1\n\t  Stop\n", "c\n"));
    }

    [Fact]
    public void A_line_the_source_does_not_have_is_left_out()
    {
        var transcript = new StringWriter { NewLine = "\n" };
        var debugger = new ConsoleDebugger(new StringReader("c\n"), transcript, _ => null);
        BlitzProgram.LoadFromText(BlitzRun.File, "Stop", new BlitzRunOptions { Host = new TestHost(), Debugger = debugger }).Run();
        Assert.Equal("m.bb(1)\n> ", transcript.ToString());
    }

    [Fact]
    public void End_of_input_continues_the_program()
    {
        var (transcript, output) = Session(Simple, "");
        Assert.Equal("2\n", output);
        Assert.StartsWith("m.bb(3)\n  Stop\n> ", transcript);
    }

    [Fact]
    public void Continue_runs_to_the_next_Stop()
    {
        var (transcript, output) = Session("Stop\nPrint 1\nStop\nPrint 2", "c\nc\n");
        Assert.Equal("1\n2\n", output);
        Assert.Equal("m.bb(1)\n  Stop\n> m.bb(3)\n  Stop\n> ", transcript);
    }

    [Fact]
    public void Step_pauses_at_the_next_statement_and_enters_functions()
    {
        const string source = "Stop\nF()\nPrint 3\nFunction F()\n Print 2\nEnd Function";
        var (transcript, output) = Session(source, "s\ns\nc\n");
        Assert.Equal("2\n3\n", output);
        Assert.Equal("m.bb(1)\n  Stop\n> m.bb(2)\n  F()\n> m.bb(5)\n  Print 2\n> ", transcript);
    }

    [Fact]
    public void StepOver_runs_a_called_function_through()
    {
        const string source = "Stop\nF()\nPrint 3\nFunction F()\n Print 2\nEnd Function";
        var (transcript, output) = Session(source, "o\no\nc\n");
        Assert.Equal("2\n3\n", output);
        Assert.Equal("m.bb(1)\n  Stop\n> m.bb(2)\n  F()\n> m.bb(3)\n  Print 3\n> ", transcript);
    }

    [Fact]
    public void An_empty_line_repeats_the_last_step_command()
    {
        const string source = "Stop\na = 1\nb = 2\nc = 3";
        var transcript = Transcript(source, "s\n\n\nc\n");
        Assert.Equal("m.bb(1)\n  Stop\n> m.bb(2)\n  a = 1\n> m.bb(3)\n  b = 2\n> m.bb(4)\n  c = 3\n> ", transcript);
    }

    [Fact]
    public void An_empty_line_after_StepOver_steps_over_again()
    {
        const string source = "Stop\nF()\nF()\nFunction F()\n Print 1\nEnd Function";
        var (transcript, output) = Session(source, "o\n\nc\n");
        Assert.Equal("1\n1\n", output);
        Assert.Contains("m.bb(3)", transcript);
        Assert.DoesNotContain("m.bb(5)", transcript);
    }

    [Fact]
    public void An_empty_line_with_nothing_to_repeat_just_asks_again()
    {
        Assert.Equal("m.bb(1)\n  Stop\n> > ", Transcript("Stop", "\nc\n"));
    }

    [Fact]
    public void Quit_ends_the_program()
    {
        var (_, output) = Session("Print 1\nStop\nPrint 2", "q\n");
        Assert.Equal("1\n", output);
    }

    [Fact]
    public void Commands_are_not_case_sensitive()
    {
        var (_, output) = Session("Stop\nPrint 2", "Q\n");
        Assert.Equal("", output);
    }

    [Fact]
    public void An_unknown_command_prints_the_help_line_and_asks_again()
    {
        var transcript = Transcript("Stop", "frobnicate\nc\n");
        Assert.Equal($"m.bb(1)\n  Stop\n> unknown command 'frobnicate'\n{Help}\n> ", transcript);
    }

    [Fact]
    public void Help_prints_the_help_line()
    {
        Assert.Equal($"m.bb(1)\n  Stop\n> {Help}\n> ", Transcript("Stop", "h\nc\n"));
    }

    // ----- bt -----

    [Fact]
    public void Bt_lists_the_call_stack_innermost_first()
    {
        const string source = "F(1)\nFunction F(n)\n G()\nEnd Function\nFunction G()\n Stop\nEnd Function";
        var transcript = Transcript(source, "bt\nc\n");
        Assert.Equal("m.bb(6)\n  Stop\n> #0 g (m.bb(6))\n#1 f (m.bb(3))\n#2 main program (m.bb(1))\n> ", transcript);
    }

    // ----- p -----

    /// <summary>What the program, declared by <paramref name="declarations"/> and then stopped, answers to "p what".</summary>
    static string Print(string declarations, string what)
    {
        var transcript = Transcript(declarations + "\nStop", $"p {what}\nc\n");
        var start = transcript.IndexOf("> ", StringComparison.Ordinal) + 2;
        return transcript[start..^2];
    }

    [Theory]
    [InlineData("a = 5", "a", "a% = 5\n")]
    [InlineData("a = 5", "A", "a% = 5\n")]
    [InlineData("score = 5", "score%", "score% = 5\n")]
    [InlineData("f# = 2.5", "f#", "f# = 2.5\n")]
    [InlineData("f# = 1.0/3", "f", "f# = 0.333333\n")]
    [InlineData("name$ = \"bolt\"", "name$", "name$ = \"bolt\"\n")]
    [InlineData("name$ = \"bolt\"", "NAME", "name$ = \"bolt\"\n")]
    [InlineData("Global g = 7", "g", "g% = 7\n")]
    [InlineData("Global g$ = \"x\"", "g$", "g$ = \"x\"\n")]
    public void P_prints_a_variable_with_its_type_and_value(string declarations, string name, string expected) =>
        Assert.Equal(expected, Print(declarations, name));

    [Fact]
    public void P_with_the_wrong_type_tag_finds_nothing()
    {
        Assert.Equal("no variable named 'a$'\n", Print("a = 5", "a$"));
    }

    [Fact]
    public void P_of_an_unknown_name_says_so()
    {
        Assert.Equal("no variable named 'nope'\n", Print("a = 5", "nope"));
    }

    [Fact]
    public void P_without_a_name_says_what_it_needs()
    {
        Assert.Equal("usage: p <name>\n", Print("a = 5", ""));
    }

    [Fact]
    public void P_finds_a_function_local_before_a_global()
    {
        const string source = "Global x = 1\nF()\nFunction F()\n Local x = 2\n Stop\nEnd Function";
        Assert.Contains("> x% = 2\n", Transcript(source, "p x\nc\n"));
    }

    [Fact]
    public void P_prints_an_object_as_Str_does_and_its_type()
    {
        const string declarations = "Type T\n Field v\n Field s$\nEnd Type\no.T = New T\no\\v = 10\no\\s = \"x\"";
        Assert.Equal("o.t = [10,\"x\"]\n", Print(declarations, "o"));
        Assert.Equal("o.t = [10,\"x\"]\n", Print(declarations, "o.T"));
    }

    [Fact]
    public void P_prints_Null_for_a_null_object_variable()
    {
        Assert.Equal("n.t = Null\n", Print("Type T\n Field v\nEnd Type\nn.T = Null", "n"));
    }

    [Fact]
    public void P_prints_a_small_array_in_full()
    {
        Assert.Equal("grid% = array of 4: [1, 0, 3, 0]\n", Print("Dim grid(3)\ngrid(0) = 1\ngrid(2) = 3", "grid"));
    }

    [Fact]
    public void P_prints_only_the_first_16_elements_of_a_big_array()
    {
        var shown = string.Join(", ", Enumerable.Range(0, 16));
        Assert.Equal($"big% = array of 100: [{shown}, ...] first 16 of 100\n",
            Print("Dim big(99)\nFor i = 0 To 99 : big(i) = i : Next", "big"));
    }

    [Fact]
    public void P_prints_a_Blitz_array_and_a_string_array()
    {
        Assert.Equal("v#[2] = array of 3: [0.0, 1.5, 0.0]\n", Print("Local v#[2]\nv[1] = 1.5", "v"));
        Assert.Equal("w$ = array of 2: [\"a\", \"\"]\n", Print("Dim w$(1)\nw(0) = \"a\"", "w"));
    }

    [Fact]
    public void P_finds_variables_named_like_debugger_commands()
    {
        Assert.Equal("c% = 3\n", Print("c = 3\ns = 4", "c"));
        Assert.Equal("s% = 4\n", Print("c = 3\ns = 4", "s"));
    }

    // ----- what values look like: control characters, long values -----

    [Fact]
    public void Control_characters_in_a_string_are_escaped()
    {
        Assert.Equal("s$ = \"a\\nb\\r\\tc\\x1B[31m\\x7F\"\n",
            Print("s$ = \"a\" + Chr(10) + \"b\" + Chr(13) + Chr(9) + \"c\" + Chr(27) + \"[31m\" + Chr(127)", "s"));
    }

    [Fact]
    public void A_string_over_200_characters_is_cut_with_a_note_of_its_length()
    {
        var shown = new string('x', 200);
        Assert.Equal($"s$ = \"{shown}\"... (500 characters, first 200 shown)\n", Print("s$ = String$(\"x\", 500)", "s"));
    }

    [Fact]
    public void A_string_of_exactly_200_characters_is_whole()
    {
        Assert.Equal($"s$ = \"{new string('x', 200)}\"\n", Print("s$ = String$(\"x\", 200)", "s"));
    }

    [Fact]
    public void Control_characters_in_array_elements_and_object_fields_are_escaped()
    {
        Assert.Equal("w$ = array of 2: [\"a\\r\", \"\\x1B\"]\n", Print("Dim w$(1)\nw(0) = \"a\" + Chr(13)\nw(1) = Chr(27)", "w"));
        const string declarations = "Type T\n Field s$\nEnd Type\no.T = New T\no\\s = \"x\" + Chr(10) + \"y\" + Chr(27)";
        Assert.Equal("o.t = [\"x\\ny\\x1B\"]\n", Print(declarations, "o"));
    }

    [Fact]
    public void A_long_string_element_of_an_array_is_cut()
    {
        var text = Print("Dim w$(1)\nw(0) = String$(\"x\", 300)", "w");
        Assert.Contains(new string('x', 200) + "\"... (300 characters, first 200 shown)", text);
        Assert.DoesNotContain(new string('x', 201), text);
    }

    [Fact]
    public void A_whole_array_line_is_capped_at_2000_characters()
    {
        var text = Print("Dim w$(15)\nFor i = 0 To 15 : w(i) = String$(\"y\", 200) : Next", "w");
        Assert.Contains("characters, first 2000 shown)", text);
        Assert.InRange(text.Length, 2000, 2200);
    }

    [Fact]
    public void An_objects_text_is_capped_at_2000_characters_and_escaped()
    {
        const string declarations = "Type T\n Field s$\nEnd Type\no.T = New T\no\\s = String$(\"z\", 5000) + Chr(10)";
        var text = Print(declarations, "o");
        Assert.StartsWith("o.t = [\"zzz", text);
        Assert.Contains("characters, first 2000 shown)", text);
        Assert.InRange(text.Length, 2000, 2200);
    }

    [Fact]
    public void L_escapes_and_cuts_strings_too()
    {
        var transcript = Transcript("s$ = \"a\" + Chr(10) + String$(\"x\", 300)\nStop", "l\nc\n");
        Assert.Contains("  s$ = \"a\\nxxx", transcript);
        Assert.Contains("(302 characters, first 200 shown)", transcript);
    }

    [Fact]
    public void Step_then_an_empty_line_steps_into_a_function_where_o_would_not()
    {
        var transcript = Transcript("Stop\nF()\nFunction F()\n Print 1\nEnd Function", "s\n\nc\n");
        Assert.Contains("m.bb(4)", transcript);
    }

    [Fact]
    public void L_with_no_locals_lists_the_globals()
    {
        Assert.Equal("m.bb(2)\n  Stop\n> locals:\n  (none)\nglobals:\n  g% = 1\n> ", Transcript("Global g = 1\nStop", "l\nc\n"));
    }

    [Fact]
    public void PauseCount_counts_the_pauses()
    {
        var debugger = new ConsoleDebugger(new StringReader("c\nc\n"), new StringWriter(), _ => null);
        BlitzProgram.LoadFromText(BlitzRun.File, "Stop\nStop", new BlitzRunOptions { Host = new TestHost(), Debugger = debugger }).Run();
        Assert.Equal(2, debugger.PauseCount);
    }

    // ----- l -----

    [Fact]
    public void L_lists_the_locals_then_the_globals_with_their_types()
    {
        const string source = "Global g = 7\nGlobal name$ = \"bolt\"\nDim grid(3)\na = 1\nb$ = \"x\"\nStop";
        var transcript = Transcript(source, "l\nc\n");
        Assert.Equal("m.bb(6)\n  Stop\n> locals:\n  a% = 1\n  b$ = \"x\"\nglobals:\n  g% = 7\n  name$ = \"bolt\"\n  grid% = array of 4\n> ", transcript);
    }

    [Fact]
    public void L_says_none_for_an_empty_part()
    {
        Assert.Equal("m.bb(1)\n  Stop\n> locals:\n  (none)\nglobals:\n  (none)\n> ", Transcript("Stop", "l\nc\n"));
    }

    // ----- state -----

    [Fact]
    public void IsPaused_is_true_only_while_the_program_is_paused()
    {
        var seen = new List<bool>();
        ConsoleDebugger? debugger = null;
        var reader = new CallbackReader(() => seen.Add(debugger!.IsPaused));
        debugger = new ConsoleDebugger(reader, new StringWriter(), _ => null);
        BlitzProgram.LoadFromText(BlitzRun.File, "Stop", new BlitzRunOptions { Host = new TestHost(), Debugger = debugger }).Run();
        Assert.Equal([true], seen);
        Assert.False(debugger.IsPaused);
    }

    /// <summary>A reader that calls back once, then reports the end of the input.</summary>
    sealed class CallbackReader(Action onRead) : TextReader
    {
        public override string? ReadLine() { onRead(); return null; }
    }
}

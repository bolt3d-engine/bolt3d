using System.Diagnostics;
using Sprache;
using static Bolt.Blitz.BlitzGrammar;

namespace Bolt.Blitz.Tests;

public class StatementTests
{
    static readonly IReadOnlySet<string> Empty = new HashSet<string>();

    static Context NewContext(params string[] syms) => PendingStorage.Context(new CommandTable(syms.Select(RuntimeSymbolReader.Parse)));

    static IReadOnlyList<Deferred> Parsed(string src, params string[] arrays) =>
        new BlitzGrammar("m.bb", new HashSet<string>(arrays)).Program.Parse(src);

    static string S(string src, params string[] arrays) => string.Join(" ", Parsed(src, arrays).Select(d => d.Text));

    [Theory]
    [InlineData("x = 5", "(assign x 5)")]
    [InlineData("p\\hp = p\\hp - 1", "(assign (field p hp) (- (field p hp) 1))")]
    [InlineData("Print \"hi\"", "(call print \"hi\")")]
    [InlineData("Print (1+2)*3", "(call print (* (+ 1 2) 3))")]
    [InlineData("Color(255,0,0)", "(call color 255 0 0)")]
    [InlineData("Cls : Flip", "(call cls) (call flip)")]
    [InlineData("Cls", "(call cls)")]
    [InlineData("If a Then b=1", "(if a (seq (assign b 1)) (seq))")]
    [InlineData("If a b=1 : c=2 Else d=3", "(if a (seq (assign b 1) (assign c 2)) (seq (assign d 3)))")]
    [InlineData("If a\n b=1\nElseIf c\n b=2\nElse\n b=3\nEndIf", "(if a (seq (assign b 1)) (seq (if c (seq (assign b 2)) (seq (assign b 3)))))")]
    [InlineData("If a\n b=1\nEnd If", "(if a (seq (assign b 1)) (seq))")]
    [InlineData("While x<10\n x=x+1\nWend", "(while (< x 10) (seq (assign x (+ x 1))))")]
    [InlineData("Repeat\nUntil KeyHit(1)", "(repeat (seq) (call keyhit 1))")]
    [InlineData("Repeat\n Flip\nForever", "(repeat (seq (call flip)))")]
    [InlineData("For i=1 To 10\nNext", "(for i 1 10 1 (seq))")]
    [InlineData("For i#=10 To 0 Step -.5\nNext", "(for i# 10 0 (neg 0.5) (seq))")]
    [InlineData("For e.Enemy = Each Enemy\n Delete e\nNext", "(foreach e.enemy enemy (seq (delete e)))")]
    [InlineData("Select k\n Case 1,2\n  a=1\n Default\n  a=0\nEnd Select", "(select k (case (1 2) (seq (assign a 1))) (default (seq (assign a 0))))")]
    [InlineData(".top\nGoto top", "(label top) (goto top)")]
    [InlineData("Gosub draw : Return", "(gosub draw) (return)")]
    [InlineData("Local a, b#=1.5", "(local a) (local b# 1.5)")]
    [InlineData("Global score, name$=\"x\"", "(global score) (global name$ \"x\")")]
    [InlineData("Const W=640, H=480", "(const w 640) (const h 480)")]
    [InlineData("Dim map(10,10), row$(5)", "(dim map 10 10) (dim row 5)")]
    [InlineData("Function Add#(a#, b#=1)\n Return a+b\nEnd Function", "(function add (a# (b# 1)) (seq (return (+ a b))))")]
    [InlineData("Type Enemy\n Field x#, y#\n Field name$\nEnd Type", "(type enemy x# y# name$)")]
    [InlineData("Data 1, 2.5, \"three\"", "(data 1 2.5 \"three\")")]
    [InlineData("Read a, b$", "(read a) (read b$)")]
    [InlineData("Restore : Restore lvl2", "(restore) (restore lvl2)")]
    [InlineData("Delete Each Enemy", "(delete-each enemy)")]
    [InlineData("Insert e Before First Enemy", "(insert-before e (first enemy))")]
    [InlineData("Include \"lib/util.bb\"", "(include \"lib/util.bb\")")]
    [InlineData("; only a comment\n\n   \n", "")]
    [InlineData("x=1 ; note\ny=2", "(assign x 1) (assign y 2)")]
    // Cases beyond the brief, following parser.cpp.
    [InlineData("Local v[10], w", "(local-vec v 10) (local w)")]
    [InlineData("Type Vec\n Field pts[4]\nEnd Type", "(type vec (vec-field pts 4))")]
    [InlineData("Type Empty\nEnd Type", "(type empty)")]
    [InlineData("Type G\n Field a% = False, b\nEnd Type", "(type g (a% 0) b)")] // parseVarDecl: a field may have '= value'
    [InlineData("Select a\n Case 1\nEnd Select", "(select a (case (1) (seq)))")]
    [InlineData("Insert e After f", "(insert-after e f)")]
    [InlineData("If a Then b=1 ElseIf c Then b=2 Else b=3", "(if a (seq (assign b 1)) (seq (if c (seq (assign b 2)) (seq (assign b 3)))))")]
    [InlineData("If a\n b=1\nElse If c\n b=2\nEndIf", "(if a (seq (assign b 1)) (seq (if c (seq (assign b 2)) (seq))))")]
    [InlineData("If a : b=1 : EndIf\nc=2", "(if a (seq (assign b 1)) (seq)) (assign c 2)")]
    [InlineData("If a\nIf b\n c=1\nEndIf\nEndIf", "(if a (seq (if b (seq (assign c 1)) (seq))) (seq))")]
    [InlineData("Function F()\n While 1\n  If a Then Exit\n Wend\nEnd Function", "(function f () (seq (while 1 (seq (if a (seq (exit)) (seq))))))")]
    [InlineData("Print Len(\")\") + 1", "(call print (+ (call len \")\") 1))")]
    [InlineData("Print(\"(\")", "(call print \"(\")")]
    [InlineData("End", "(call end)")]
    [InlineData("Return a", "(return a)")]
    [InlineData("a(1)=2", "(call a (= 1 2))")] // not Dim'd: a call, as in parser.cpp
    [InlineData("x\\y[3] = 1", "(assign (vec (field x y) 3) 1)")]
    public void Statement_text(string src, string expected) => Assert.Equal(expected, S(src));

    [Fact] public void An_unterminated_string_ends_at_the_line_end_and_the_next_line_parses()
    {
        // The last character of an unterminated string is lost, as in Blitz3D 1.98 (Print "abc prints ab).
        Assert.Equal("(call print \"ab\") (assign x 1)", S("Print \"abc\nx=1"));
        Assert.Equal("(assign a \"\") (assign x 1)", S("a = \"x\nx=1"));
    }

    [Fact] public void Dimmed_name_assigns_an_element() => Assert.Equal("(assign (arr map 1 2) 3)", S("map(1,2)=3", "map"));

    [Fact] public void Declarations_carry_their_records()
    {
        var d = new BlitzGrammar("m.bb", Empty).Program.Parse("Function F(a, b$=\"x\")\nEnd Function").Single();
        var f = Assert.IsType<FunctionDeclaration>(d.Declaration);
        Assert.Equal(("f", 2, TypeTag.String), (f.Name, f.Parameters.Count, f.Parameters[1].Tag)); Assert.NotNull(f.Parameters[1].Default);
    }

    [Fact] public void Other_declaration_records_carry_names_tags_and_ranks()
    {
        var all = Parsed("Dim m#(2,3)\n.lbl\nConst K=1\nGlobal g$\nData 1,2\nInclude \"a.bb\"\nType T\n Field a\nEnd Type");
        Assert.Equal(new DimDeclaration("m", TypeTag.Float, 2), all[0].Declaration);
        Assert.Equal(new LabelDeclaration("lbl"), all[1].Declaration);
        var k = Assert.IsType<ConstDeclaration>(all[2].Declaration);
        Assert.Equal(("k", TypeTag.None), (k.Name, k.Tag));
        Assert.Equal(new GlobalDeclaration("g", TypeTag.String), all[3].Declaration);
        Assert.Equal(2, Assert.IsType<DataDeclaration>(all[4].Declaration).Values.Count);
        Assert.Equal(new IncludeDeclaration("a.bb"), all[5].Declaration);
        var t = Assert.IsType<TypeDeclaration>(all[6].Declaration);
        Assert.Equal(("t", "a"), (t.Name, t.Fields.Single().Name));
    }

    [Theory] [InlineData("a=1\r\nb=2\r\n")] [InlineData("a=1\rb=2\r")] [InlineData("a=1\nb=2")] [InlineData("\ta=1  \n\tb=2\t")]
    public void Line_ending_and_blank_variants(string src) => Assert.Equal("(assign a 1) (assign b 2)", S(src));

    [Fact] public void Missing_wend_names_what_is_missing_and_where()
    {
        var ex = Assert.Throws<BlitzCompileException>(() => ParseProgram("m.bb", "While 1\n x=1\n"));
        Assert.StartsWith("m.bb(3,1): Expecting", ex.Message); Assert.Contains("Wend", ex.Message);
    }

    [Fact] public void Function_inside_a_block_is_rejected()
    {
        var ex = Assert.Throws<BlitzCompileException>(() => ParseProgram("m.bb", "If a\nFunction f()\nEnd Function\nEndIf"));
        Assert.Contains("'Function' can only appear in main program", ex.Message);
        Assert.StartsWith("m.bb(2,1):", ex.Message);
    }

    [Theory]
    [InlineData("Type", "Type T\nEnd Type")]
    [InlineData("Const", "Const k=1")]
    [InlineData("Global", "Global g")]
    [InlineData("Data", "Data 1")]
    public void Program_only_keywords_are_rejected_in_blocks(string keyword, string stmt)
    {
        var ex = Assert.Throws<BlitzCompileException>(() => ParseProgram("m.bb", "While 1\n" + stmt + "\nWend"));
        Assert.Contains($"'{keyword}' can only appear in main program", ex.Message);
    }

    [Fact] public void Program_only_keywords_are_rejected_in_a_single_line_if() =>
        Assert.Contains("'Global' can only appear", Assert.Throws<BlitzCompileException>(() => ParseProgram("m.bb", "If a Then Global g")).Message);

    [Fact] public void Data_line_with_two_thousand_values_parses_quickly()
    {
        var src = "Data " + string.Join(",", Enumerable.Range(0, 2000));
        var sw = Stopwatch.StartNew(); Assert.Single(new BlitzGrammar("m.bb", Empty).Program.Parse(src)); Assert.True(sw.ElapsedMilliseconds < 1000, $"took {sw.ElapsedMilliseconds} ms");
    }

    [Fact] public void An_error_on_line_three_of_a_CRLF_file_reports_line_three_and_a_lone_CR_is_no_line_end()
    {
        // Blitz3D splits lines on LF only: with lone CRs the whole text is line 1 (confirmed on Blitz3D 1.98).
        var ex = Assert.Throws<BlitzCompileException>(() => ParseProgram("m.bb", "a=1\rb=2\rx = )\rc=3\r"));
        Assert.StartsWith("m.bb(1,", ex.Message);
        var crlf = Assert.Throws<BlitzCompileException>(() => ParseProgram("m.bb", "a=1\r\nb=2\r\nx = \r\nc=3\r\n"));
        Assert.StartsWith("m.bb(3,", crlf.Message);
    }

    [Fact] public void Forty_nested_blocks_parse()
    {
        var src = string.Concat(Enumerable.Repeat("If a\n", 40)) + "x=1\n" + string.Concat(Enumerable.Repeat("EndIf\n", 40));
        var sw = Stopwatch.StartNew();
        var text = S(src);
        Assert.StartsWith("(if a (seq (if a", text); Assert.Contains("(assign x 1)", text);
        Assert.True(sw.ElapsedMilliseconds < 60000, $"took {sw.ElapsedMilliseconds} ms"); // only guards against quadratic behaviour; a loaded machine must not fail it
    }

    /// <summary>Runs on a thread with a 1 MB stack, so how deep the guard lets the grammar go does not depend on the test runner's threads.</summary>
    static Exception? OnOneMegabyteStack(Action action)
    {
        Exception? caught = null;
        var thread = new Thread(() => { try { action(); } catch (Exception e) { caught = e; } }, 1024 * 1024);
        thread.Start(); thread.Join();
        return caught;
    }

    [Fact] public void Five_thousand_nested_parentheses_are_a_compile_error_not_a_crash()
    {
        var src = "x = " + new string('(', 5000) + "1" + new string(')', 5000);
        var ex = Assert.IsType<BlitzCompileException>(OnOneMegabyteStack(() => ProgramLoader.LoadFromText("m.bb", src)));
        Assert.Contains("Expression too complex", ex.Message);
        Assert.StartsWith("m.bb(1,", ex.Message);
    }

    [Fact] public void Two_thousand_nested_blocks_are_a_compile_error_not_a_crash()
    {
        var src = string.Concat(Enumerable.Repeat("If a\n", 2000)) + "x=1\n" + string.Concat(Enumerable.Repeat("EndIf\n", 2000));
        var ex = Assert.IsType<BlitzCompileException>(OnOneMegabyteStack(() => ProgramLoader.LoadFromText("m.bb", src)));
        Assert.Contains("Statements nested too deeply", ex.Message);
    }

    [Fact] public void Mixed_nesting_of_function_loops_and_selects_parses()
    {
        var src = "Function F()\n While a\n  Repeat\n   For i=1 To 2\n    Select i\n     Case 1\n      If a Then b=1\n    End Select\n   Next\n  Until a\n Wend\nEnd Function";
        Assert.StartsWith("(function f () (seq (while a (seq (repeat (seq (for i 1 2 1 (seq (select i (case (1) (seq (if a", S(src));
    }

    [Fact] public void Five_thousand_flat_lines_parse_quickly()
    {
        var src = string.Concat(Enumerable.Range(0, 5000).Select(i => $"x{i} = {i} + 1\n"));
        var sw = Stopwatch.StartNew();
        var list = Parsed(src);
        Assert.Equal(5000, list.Count);
        Assert.True(sw.ElapsedMilliseconds < 60000, $"took {sw.ElapsedMilliseconds} ms"); // only guards against quadratic behaviour; a loaded machine must not fail it
    }

    [Theory]
    [InlineData("Next", "'Next' without 'For'")]
    [InlineData("x=1\nWend", "'Wend' without 'While'")]
    [InlineData("Else", "'Else' without 'If'")]
    [InlineData("End If", "'Endif' without 'If'")]
    [InlineData("End Function", "'End Function' without 'Function'")]
    [InlineData("Until 1", "'Until' without 'Repeat'")]
    [InlineData("Case 1", "'Case' without 'Select'")]
    [InlineData("End Select", "'End Select' without 'Select'")]
    public void Stray_terminators_are_named(string src, string text) =>
        Assert.EndsWith(text, Assert.Throws<BlitzCompileException>(() => ParseProgram("m.bb", src)).Message);

    [Theory]
    [InlineData("If a\n b=1\n", "'EndIf'")]
    [InlineData("For i=1 To 2\n", "'Next'")]
    [InlineData("Repeat\n", "'Until' or 'Forever'")]
    [InlineData("Function f()\n", "'End Function'")]
    [InlineData("Type T\n", "'Field' or 'End Type'")]
    [InlineData("Select a\n Case 1\n", "'Case', 'Default' or 'End Select'")]
    public void Missing_terminators_are_named(string src, string text)
    {
        var ex = Assert.Throws<BlitzCompileException>(() => ParseProgram("m.bb", src));
        Assert.Contains("Expecting " + text, ex.Message);
    }

    [Fact] public void A_failing_statement_inside_a_block_reports_its_own_position()
    {
        var ex = Assert.Throws<BlitzCompileException>(() => ParseProgram("m.bb", "While 1\n x = \nWend"));
        Assert.StartsWith("m.bb(2,", ex.Message);
    }

    // Errors inside an optional branch (Else, Case, Default, ElseIf, Step) are reported where they are, not as a missing terminator.
    [Theory]
    [InlineData("If a\n x=1\nElse\n x = )\nEndIf", "m.bb(4,6): ")]
    [InlineData("If a Then x=1 Else x = )", "m.bb(1,24): ")]
    [InlineData("Select k\n Case 1\n  x = )\nEnd Select", "m.bb(3,7): ")]
    [InlineData("Select k\n Case 1\n Default\n  x = )\nEnd Select", "m.bb(4,7): ")]
    [InlineData("If a\n x=1\nElseIf b\n x = )\nEndIf", "m.bb(4,6): ")]
    [InlineData("If a\n x=1\nElseIf b\n x=2\nElse\n x = )\nEndIf", "m.bb(6,6): ")]
    [InlineData("For i=1 To 2 Step )\nNext", "m.bb(1,19): ")]
    [InlineData("Repeat\n x = )\nUntil a", "m.bb(2,6): ")]
    public void An_error_in_an_optional_branch_reports_its_own_position(string src, string prefix) =>
        Assert.StartsWith(prefix, Assert.Throws<BlitzCompileException>(() => ParseProgram("m.bb", src)).Message);

    [Fact] public void An_error_in_an_else_body_of_an_include_reports_the_include_file()
    {
        var ex = Assert.Throws<BlitzCompileException>(() =>
            ProgramLoader.LoadFromText("m.bb", "x=1\nInclude \"lib.bb\"", p => p == "lib.bb" ? "If a\n x=1\nElse\n x = )\nEndIf" : null));
        Assert.StartsWith("lib.bb(4,6): ", ex.Message);
    }

    [Fact] public void Keywords_are_not_field_names() =>
        Assert.Equal("m.bb(1,7): Expecting identifier", Assert.Throws<BlitzCompileException>(() => Parsed("x = p\\next")).Message);

    [Fact] public void Statements_start_at_their_one_based_position_in_their_file()
    {
        var list = new BlitzGrammar("m.bb", Empty).Program.Parse("a=1\n  b=2 : Print 3\nLocal x, y");
        Assert.Equal(
            new[] { new SourcePosition("m.bb", 1, 1), new SourcePosition("m.bb", 2, 3), new SourcePosition("m.bb", 2, 9), new SourcePosition("m.bb", 3, 1), new SourcePosition("m.bb", 3, 10) },
            list.Select(d => d.Position));
    }

    [Fact] public void Building_goto_to_a_missing_label_reports_it()
    {
        var ex = Assert.Throws<BlitzCompileException>(() => Parsed("Goto nowhere").Single().Build(NewContext()));
        Assert.Equal("m.bb(1,1): Undefined label 'nowhere'", ex.Message);
    }

    [Fact] public void Building_runs_statements_in_order_and_local_declares_its_variable()
    {
        var c = NewContext("%Print%s");
        foreach (var d in Parsed("Local a = 1, b#\nPrint \"x\"\nz = a")) d.Build(c);
        Assert.Equal(new[] { "a", "b", "z" }, c.Variables.Select(v => v.Name));
        Assert.Equal(TypeTag.Float, c.Variables.ElementAt(1).Tag); Assert.Contains("print", c.CommandsUsed);
    }

    [Fact] public void Building_for_each_and_delete_each_resolve_the_type()
    {
        var ex = Assert.Throws<BlitzCompileException>(() => Parsed("Delete Each Foe").Single().Build(NewContext()));
        Assert.Equal("m.bb(1,1): Specified name is not a NewType name", ex.Message);
        ex = Assert.Throws<BlitzCompileException>(() => Parsed("For e.Foe = Each Foe\nNext").Single().Build(NewContext()));
        Assert.Contains("Type \"foe\" not found", ex.Message);
    }

    [Fact] public void A_call_to_an_unknown_command_fails_at_the_statement()
    {
        var ex = Assert.Throws<BlitzCompileException>(() => Parsed("\n  Nope 1").Single().Build(NewContext()));
        Assert.Equal("m.bb(2,3): Function 'nope' not found", ex.Message);
    }

    [Fact] public void Function_declarations_build_nothing() =>
        Parsed("Function F()\n Nope\nEnd Function").Single().Build(NewContext());
}

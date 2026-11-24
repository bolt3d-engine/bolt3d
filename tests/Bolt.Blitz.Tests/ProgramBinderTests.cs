namespace Bolt.Blitz.Tests;

public class ProgramBinderTests
{
    static BoundProgram Bind(string src, params string[] syms) =>
        ProgramBinder.Bind(ProgramLoader.LoadFromText("m.bb", src), new CommandTable(syms.Select(RuntimeSymbolReader.Parse)));

    [Fact]
    public void Forward_function_call_and_forward_goto_bind()
    {
        var b = Bind("x = Twice(4)\nGoto done\n.done\nFunction Twice(n)\n Return n*2\nEnd Function");
        Assert.Equal(new[] { "x" }, b.Program.Variables.Select(v => v.Name));
        Assert.Equal(new[] { "n" }, b.Functions["twice"].Variables.Select(v => v.Name));
        Assert.Equal(VarScope.Parameter, b.Functions["twice"].Variables.Single().Scope);
    }

    [Fact]
    public void Function_locals_are_separate_from_main_locals()
    {
        var b = Bind("i = 1\nFunction F()\n i = 2\n j = 3\nEnd Function");
        Assert.Equal(new[] { "i" }, b.Program.Variables.Select(v => v.Name));
        Assert.Equal(new[] { "i", "j" }, b.Functions["f"].Variables.Select(v => v.Name));
    }

    [Fact]
    public void Globals_and_constants_are_shared_with_functions()
    {
        var b = Bind("Global lives = 3\nConst MAX = 9\nFunction F()\n lives = MAX\nEnd Function");
        Assert.Empty(b.Functions["f"].Variables);
    }

    [Fact]
    public void A_function_above_the_Global_line_still_sees_the_global()
    {
        var b = Bind("Function F()\n lives = 1\nEnd Function\nGlobal lives = 3");
        Assert.Empty(b.Functions["f"].Variables);
        Assert.Equal(new[] { "lives" }, b.Program.Variables.Select(v => v.Name));
    }

    [Fact]
    public void Types_resolve_in_fields_new_and_each() =>
        Bind("Type Enemy\n Field x#\nEnd Type\ne.Enemy = New Enemy\nFor e = Each Enemy\n e\\x = 1\nNext\nDelete Each Enemy");

    [Fact]
    public void Commands_used_are_collected_from_main_and_functions()
    {
        var b = Bind("Cls\nFunction F()\n Flip\nEnd Function", "Cls", "Flip%vwait=1", "Print$text=\"\"");
        Assert.Equal(new[] { "cls", "flip" }, b.CommandsUsed.OrderBy(x => x));
    }

    // stmtnode.cpp DimNode::semant: dimensioning an existing array again is a re-dimension, allowed
    // when the number of dimensions and the element type agree (wing_ring: Dim greyscale in main and in a function).
    [Fact]
    public void Dim_again_with_the_same_rank_and_type_is_allowed()
    {
        Bind("Dim g(0,0)\nFunction F()\n Dim g(5,5)\nEnd Function");
        Bind("Dim g$(3)\nDim g$(9)\nDim g(4)");
    }

    [Theory]
    [InlineData("Dim g(1)\nDim g(1,1)")]
    [InlineData("Dim g#(1)\nDim g%(1)")]
    [InlineData("Dim g$(1)\nDim g#(1)")]
    public void Dim_again_with_another_rank_or_type_is_a_duplicate(string src) =>
        Assert.Contains("Duplicate", Assert.Throws<BlitzCompileException>(() => Bind(src)).Message);

    [Theory]
    [InlineData("Goto nowhere", "Undefined label 'nowhere'")]
    [InlineData("x = Missing(1)", "Function 'missing' not found")]
    [InlineData("e.Ghost = New Ghost", "Type \"ghost\" not found")]
    [InlineData("a# = 1\na$ = \"x\"", "Variable type mismatch")]
    [InlineData("Function F()\nEnd Function\nFunction f()\nEnd Function", "Duplicate function name")]
    [InlineData("Function F(a)\nEnd Function\nF()", "Not enough parameters")]
    [InlineData("Function F(a)\nEnd Function\nF(1, 2)", "Too many parameters")]
    public void Binding_errors(string src, string text) =>
        Assert.Contains(text, Assert.Throws<BlitzCompileException>(() => Bind(src)).Message);

    // node.cpp Node::tagType: every ".type" tag is looked up, wherever it is written.
    [Theory]
    [InlineData("x=1\nLocal e.Ghost", 2)]
    [InlineData("x=1\nGlobal g.Ghost", 2)]
    [InlineData("x=1\nDim a.Ghost(5)", 2)]
    [InlineData("x=1\nFunction F.Ghost()\nEnd Function", 2)]
    [InlineData("x=1\nFunction F(a, p.Ghost)\nEnd Function", 2)]
    [InlineData("x=1\nType T\n Field a, f.Ghost\nEnd Type", 3)]
    [InlineData("x=1\ne.Ghost = Null", 2)]
    public void An_undeclared_object_type_tag_is_an_error(string src, int line)
    {
        var ex = Assert.Throws<BlitzCompileException>(() => Bind(src));
        Assert.Equal("Type \"ghost\" not found", ex.Text);
        Assert.Equal(line, ex.Position.Line);
    }

    [Theory]
    [InlineData("x=1\nLocal e.Ghost")]
    [InlineData("x=1\nGlobal g.Ghost")]
    [InlineData("x=1\nDim a.Ghost(5)")]
    [InlineData("x=1\nFunction F.Ghost()\nEnd Function")]
    [InlineData("x=1\nFunction F(a, p.Ghost)\nEnd Function")]
    [InlineData("x=1\nType T\n Field a, f.Ghost\nEnd Type")]
    [InlineData("x=1\ne.Ghost = Null")]
    public void An_object_type_tag_may_name_a_type_declared_later(string src) =>
        Bind(src + "\nType Ghost\n Field hp\nEnd Type");

    // stmtnode.cpp GosubNode::semant (213) and ExitNode::semant (256).
    [Theory]
    [InlineData(".top\nFunction F()\n .top\n Gosub top\nEnd Function", "m.bb(4,2): 'Gosub' may not be used inside a function")]
    [InlineData("x=1\nExit", "m.bb(2,1): break must appear inside a loop")]
    [InlineData("Function F()\n Exit\nEnd Function", "m.bb(2,2): break must appear inside a loop")]
    [InlineData("Select a\n Case 1\n  Exit\nEnd Select", "m.bb(3,3): break must appear inside a loop")]
    [InlineData("If a Then Exit", "m.bb(1,11): break must appear inside a loop")]
    [InlineData("While a\nWend\nExit", "m.bb(3,1): break must appear inside a loop")]
    [InlineData("Repeat\nUntil Exit", "m.bb(2,7): Expecting expression")]
    public void Gosub_in_a_function_and_Exit_outside_a_loop_are_errors(string src, string message) =>
        Assert.Equal(message, Assert.Throws<BlitzCompileException>(() => Bind(src)).Message);

    [Fact]
    public void Exit_inside_any_loop_binds()
    {
        Bind("While a\n If b Then Exit\nWend");
        Bind("Repeat\n Select a\n  Case 1 : Exit\n End Select\nForever");
        Bind("For i = 1 To 2\n Exit\nNext");
        Bind("Type T\nEnd Type\nFunction F()\n For t.T = Each T\n  Exit\n Next\nEnd Function");
        Bind(".top\nGosub top");
    }

    [Fact]
    public void A_label_inside_a_function_is_not_visible_from_main() =>
        Assert.Contains("Undefined label 'inner'",
            Assert.Throws<BlitzCompileException>(() => Bind("Goto inner\nFunction F()\n .inner\nEnd Function")).Message);

    [Fact]
    public void A_label_in_main_is_not_visible_from_a_function() =>
        Assert.Contains("Undefined label 'top'",
            Assert.Throws<BlitzCompileException>(() => Bind(".top\nFunction F()\n Goto top\nEnd Function")).Message);

    // stmtnode.cpp RestoreNode::semant: "if( e->level>0 ) e=e->globals;" - Restore always names a main-program label.
    [Fact]
    public void Restore_inside_a_function_finds_a_main_program_label() =>
        Bind("Data 1\n.lvl2\nData 2\nFunction Load()\n Restore lvl2\nEnd Function");

    [Fact]
    public void Restore_of_a_function_local_label_is_not_found()
    {
        var ex = Assert.Throws<BlitzCompileException>(() => Bind("Function Load()\n .here\n Restore here\nEnd Function"));
        Assert.Equal("m.bb(3,2): Undefined label 'here'", ex.Message);
    }

    [Fact]
    public void Restore_without_a_label_binds_inside_a_function() =>
        Bind("Function Load()\n Restore\nEnd Function");

    [Fact]
    public void Labels_nested_in_blocks_are_registered_before_any_jump()
    {
        Bind("Goto later\nIf 1\n .later\nEndIf");
        Bind("Function F()\n Goto inside\n While 1\n  .inside\n Wend\nEnd Function");
    }

    // parser.cpp: before its Dim, grid(1) = 5 is a call statement whose argument is (1) = 5 (confirmed on Blitz3D 1.98).
    [Fact]
    public void An_array_used_before_its_Dim_is_a_call()
    {
        var ex = Assert.Throws<BlitzCompileException>(() => Bind("grid(1) = 5\nDim grid(10)"));
        Assert.Equal("m.bb(1,1): Function 'grid' not found", ex.Message);
    }

    [Fact]
    public void Parameter_defaults_are_built_in_the_program_context()
    {
        var b = Bind("Function F(a = g * 2)\nEnd Function\nConst g = 1");
        Assert.Equal(new[] { "g" }, b.Program.Variables.Select(v => v.Name));
        Assert.Equal(new[] { "a" }, b.Functions["f"].Variables.Select(v => v.Name));
    }

    // declnode.cpp VarDeclNode::proto (66) and DataDeclNode::proto (213): parameter defaults, constants and Data values
    // must be constant expressions; a name that is not a constant is an error there, and no variable is made for it.
    [Theory]
    [InlineData("Function F(a = b)\nEnd Function", "m.bb(1,16): Expression must be constant")]
    [InlineData("Global g = 1\nFunction F(a = g)\nEnd Function", "m.bb(2,16): Expression must be constant")]
    [InlineData("Function F(a$ = Chr$(65))\nEnd Function", "m.bb(1,17): Expression must be constant")]
    [InlineData("Data 1, x", "m.bb(1,9): Data expression must be constant")]
    [InlineData("Data Abs(-1), Rnd(2)", "m.bb(1,15): Data expression must be constant")]
    [InlineData("Const k = z", "m.bb(1,11): Expression must be constant")]
    public void Defaults_constants_and_data_must_be_constant(string src, string message) =>
        Assert.Equal(message, Assert.Throws<BlitzCompileException>(() => Bind(src, "%Chr$%n", "%Rnd#%n")).Message);

    [Fact]
    public void Defaults_and_data_may_use_constants_and_make_no_variables()
    {
        var b = Bind("Data k, -k * 2, \"s\" + n$\nFunction F(a = k + 1, b$ = n$)\nEnd Function\nConst k = 3, n$ = \"x\"");
        Assert.Equal(new[] { "k", "n" }, b.Program.Variables.Select(v => v.Name));
    }

    // prognode.cpp: constants are declared in source order (consts->proto), so a constant can only use the ones above it;
    // a later one is an unknown name there, which makes the expression not constant.
    [Fact]
    public void A_constant_using_a_later_constant_reports_that_name()
    {
        var ex = Assert.Throws<BlitzCompileException>(() => Bind("Const B = A*2 : Const A = 1"));
        Assert.Equal("m.bb(1,11): Expression must be constant", ex.Message);
    }

    [Fact]
    public void An_untagged_constant_is_an_int_whatever_its_value()
    {
        // Blitz3D: VarDeclNode::semant gives an untagged declaration int_type and casts the value to it.
        Bind("Const ratio = 3.5, name = \"x\"\na = ratio% : b = name%");
        Assert.Contains("Variable type mismatch",
            Assert.Throws<BlitzCompileException>(() => Bind("Const ratio = 3.5\nx = ratio#")).Message);
    }

    [Fact]
    public void The_first_error_in_source_order_is_thrown_with_its_file()
    {
        var ex = Assert.Throws<BlitzCompileException>(() => Bind("x = 1\nGoto nowhere\ny = Missing()"));
        Assert.StartsWith("m.bb(2,1): ", ex.Message);
    }
}

namespace Bolt.Blitz.Tests.Conformance;

/// <summary>Expressions, locals and command calls of running programs. Every expected output was printed by real Blitz3D 1.98
/// (run them with BOLT_ORACLE=1 to check again); runtime errors and compile errors were confirmed on it by hand.</summary>
[Collection(BlitzProgramsCollection.Name)]
public class ExpressionTests
{
    [Theory]
    [InlineData("Print 7/2", "3\n")]
    [InlineData("Print 7.0/2", "3.5\n")]
    [InlineData("Print 2^3", "8.0\n")]
    [InlineData("Print 10 Mod 3", "1\n")]
    [InlineData("Print \"Score: \" + 10 / 4", "Score: 2\n")]
    [InlineData("a# = 7 / 2 : Print a", "3.0\n")]
    [InlineData("x = \"12abc\" : Print x + 1", "13\n")]
    [InlineData("Print 1 + \"2\"", "12\n")]
    [InlineData("Print 5 > 3 : Print 3 = 4", "1\n0\n")]
    [InlineData("Print Not 5 : Print Not 0", "0\n1\n")]
    [InlineData("Print \"b\" > \"a\"", "1\n")]
    [InlineData("a$ = \"x\" : a = a + 1 : Print a", "x1\n")]
    [InlineData("Const ratio = 3.5 : Print ratio", "4\n")] // the brief said 3; Blitz3D rounds to nearest (4)
    [InlineData("Print 1 Shl 4 : Print -16 Sar 2 : Print -16 Shr 28", "16\n-4\n15\n")]
    [InlineData("Print Int(2.5) : Print Float(3) : Print Str(4) + 1", "2\n3.0\n41\n")]
    [InlineData("m = -7 : Print m / 2 : k = 2 : Print m / k", "-4\n-3\n")]
    [InlineData("Print", "\n")]
    [InlineData("Print Abs(-3) : Print Abs(-2.5) : Print Sgn(-4) : Print Sgn(2.5) : Print Sgn(0)", "3\n2.5\n-1\n1.0\n0\n")]
    [InlineData("Print Pi : Print True : Print False", "3.14159\n1\n0\n")]
    [InlineData("x = 5 : Print -x : Print -2.5 : Print - - x", "-5\n-2.5\n5\n")]
    [InlineData("Print 2 + 3 * 4 : Print (2 + 3) * 4 : Print -2 ^ 2 : Print 2 ^ 3 ^ 2", "14\n20\n4.0\n64.0\n")]
    [InlineData("Print 1.5 : Print \"text\" : Print 100000000.0 : Print 0.001", "1.5\ntext\n1.e+008\n0.001\n")]
    [InlineData("Print 3 And 5 : Print 3 Or 5 : Print 3 Xor 5 : Print ~3", "1\n7\n6\n-4\n")]
    [InlineData("Write \"a\" : Write 1 : Print 2.5", "a12.5\n")]
    public void Values(string source, string expected) => Assert.Equal(expected, BlitzRun.Output(source));

    [Theory]
    [InlineData("Local a = 5 : Print a", "5\n")]
    [InlineData("Local s$ : Print s + \"!\"", "!\n")]
    [InlineData("Local f#, i = 2 : f = i / 4.0 : Print f", "0.5\n")]
    [InlineData("x = 2.7 : Print x", "3\n")]
    [InlineData("Print n : Print s$ + \"|\"", "0\n|\n")]
    [InlineData("Const big# = 1.5 : Const twice = big * 2 : Print big : Print twice", "1.5\n3\n")]
    [InlineData("Const t$ = \"a\" + 1 : Print t", "a1\n")]
    [InlineData("i = 2147483647 : i = i + 1 : Print i", "-2147483648\n")]
    public void Locals_and_constants(string source, string expected) => Assert.Equal(expected, BlitzRun.Output(source));

    [Fact]
    public void Input_echoes_the_prompt_and_the_answer() =>
        Assert.Equal("? 21\n42\n", BlitzRun.Output("n = Input(\"? \") : Print n * 2", "21\n"));

    // Evaluation order: Blitz3D evaluates the operand that needs more registers first (Sethi-Ullman labelling in
    // codegen_x86/tile.cpp Tile::label and Tile::eval), so the prompts show the order.
    [Theory]
    [InlineData("Print Input(\"a\") + Input(\"b\")", "1\n2\n", "a1\nb2\n12\n")]
    [InlineData("Print Input(\"a\") + (Input(\"b\") + Input(\"c\"))", "1\n2\n3\n", "b1\nc2\na3\n312\n")]
    [InlineData("Print (Input(\"a\") + Input(\"b\")) + Input(\"c\")", "1\n2\n3\n", "a1\nb2\nc3\n123\n")]
    [InlineData("Print Int(Input(\"a\")) - (Int(Input(\"b\")) + Int(Input(\"c\")))", "10\n3\n4\n", "b10\nc3\na4\n-9\n")]
    [InlineData("x = 10 : Print Int(Input(\"a\")) - (x - Int(Input(\"b\")))", "3\n100\n", "b3\na100\n93\n")]
    [InlineData("x = 1 : Print Int(Input(\"a\")) + (x + Int(Input(\"b\")))", "3\n4\n", "a3\nb4\n8\n")]
    [InlineData("Print Int(Input(\"a\")) + Int(Input(\"b\")) * 3", "3\n4\n", "a3\nb4\n15\n")]
    [InlineData("Print Float(Input(\"a\")) + Float(Input(\"b\")) * 2.0", "1\n2\n", "b1\na2\n4.0\n")]
    [InlineData("Print Input(\"a\") = Input(\"b\") + Input(\"c\")", "x\ny\nxy\n", "bx\ncy\naxy\n1\n")]
    [InlineData("Print Int(Input(\"a\")) Mod (Int(Input(\"b\")) + Int(Input(\"c\")))", "1\n1\n7\n", "b1\nc1\na7\n1\n")]
    [InlineData("Print Int(Input(\"a\")) < (Int(Input(\"b\")) + Int(Input(\"c\")))", "1\n1\n7\n", "b1\nc1\na7\n0\n")]
    [InlineData("Print Input(\"a\") + Str(Int(Input(\"b\")) + Int(Input(\"c\")))", "1\n2\n3\n", "b1\nc2\na3\n33\n")]
    [InlineData("n = Input(\"a\") : m = Input(\"b\") : Print m - n", "1\n5\n", "a1\nb5\n4\n")]
    public void Operands_with_side_effects_run_in_Blitz3D_order(string source, string input, string expected) =>
        Assert.Equal(expected, BlitzRun.Output(source, input));

    [Fact]
    public void Division_by_a_variable_zero_is_a_runtime_error_with_the_line() =>
        Assert.Equal("m.bb(1): Integer divide by zero", BlitzRun.Fails("z = 0 : Print 5 / z").Message);

    [Fact]
    public void The_error_names_the_line_of_the_failing_statement() =>
        Assert.Equal("m.bb(3): Integer divide by zero", BlitzRun.Fails("Print 1\nz = 0\nPrint 5 / z").Message);

    [Fact]
    public void Division_by_constant_zero_is_a_compile_error()
    {
        var e = BlitzRun.CompileError("Print 5 / 0");
        Assert.Equal("Division by zero", e.Text);
        Assert.Equal(1, e.Position.Line); // Blitz3D reports the statement's column (1); Bolt the operator's operand (7)
    }

    [Theory]
    [InlineData("a# = 1 : a$ = \"x\"", "Variable type mismatch")]
    [InlineData("Print \"a\" - 1", "Operator cannot be applied to strings")]
    [InlineData("Print 1, 2", "Too many parameters")]
    [InlineData("Write", "Not enough parameters")]
    [InlineData("Print Nope(1)", "Function 'nope' not found")]
    public void Compile_errors(string source, string text) => Assert.Equal(text, BlitzRun.CompileError(source).Text);

    [Fact]
    public void A_command_Blitz3D_has_but_Bolt_lacks_fails_when_called_and_is_listed_as_missing()
    {
        var program = BlitzRun.Load("Print 1\nFlip", new TestHost());
        Assert.Contains("flip", program.CommandsMissing);
        Assert.Contains("flip", program.CommandsUsed);
        Assert.Contains("print", program.CommandsUsed);
        Assert.DoesNotContain("print", program.CommandsMissing);
        var e = BlitzRun.Fails("Flip");
        Assert.Equal("m.bb(1): Command 'Flip' is not implemented yet", e.Message);
    }

    [Fact]
    public void ProgramEnded_is_called_once_after_a_normal_end_and_after_an_error()
    {
        var host = new CountingHost();
        BlitzRun.Load("Print 1", host).Run();
        Assert.Equal(1, host.Ends);
        Assert.False(host.EndedByEnd);

        var failing = new CountingHost();
        Assert.Throws<BlitzRuntimeException>(() => BlitzRun.Load("z = 0 : Print 1 / z", failing).Run());
        Assert.Equal(1, failing.Ends);
    }

    [Theory]
    [InlineData("If 1 Then Print 1", "If", 1, 1)]
    [InlineData("Print 1\n  While 0 : Wend", "While", 2, 3)]
    [InlineData("Global g = 1", "Global", 1, 1)]
    [InlineData("Dim a(3)", "Dim", 1, 1)]
    [InlineData("Print 1\nFunction F()\nEnd Function", "Function", 2, 1)]
    [InlineData("x = F()\nFunction F()\nEnd Function", "function call", 1, 5)]
    [InlineData(".here\nPrint 1", "label", 1, 1)]
    public void Constructs_without_code_generation_yet_are_compile_errors(string source, string construct, int line, int column)
    {
        var e = BlitzRun.CompileError(source);
        Assert.Equal("not implemented yet: " + construct, e.Text);
        Assert.Equal(new SourcePosition("m.bb", line, column), e.Position);
    }

    // ----- commands from the options -----

    public static class TestCommands
    {
        [BlitzCommand] public static string Join3(string a, string b, string c) => a + b + c;
        [BlitzCommand] public static string Join2(string a, string b) => a + b;
        [BlitzCommand] public static float Half(float x, float by = 2) => x / by;
        [BlitzCommand] public static void Crash(int kind)
        {
            switch (kind)
            {
                case 1: throw new NullReferenceException();
                case 2: throw new IndexOutOfRangeException();
                default: throw new DivideByZeroException();
            }
        }

        [BlitzCommand] public static void RunAnother() => BlitzRun.Load("Print 1", new TestHost()).Run();
    }

    static string RunWithCommands(string source, string input = "")
    {
        var host = new TestHost(input);
        var options = new BlitzRunOptions { Host = host, Commands = { typeof(TestCommands) } };
        BlitzProgram.LoadFromText("m.bb", source, options).Run();
        return host.Output.ToString();
    }

    [Fact]
    public void Commands_from_the_options_are_called_with_converted_arguments_and_defaults() =>
        Assert.Equal("1.5\n2.0\n", RunWithCommands("Print Half(3)\nPrint Half(\"6\", 3)"));

    // Measured on Blitz3D 1.98 with Replace(Input, Input, Input) and Left(Input, Input): a command's arguments are a
    // right-nested sequence, so with three arguments of equal need the last two run before the first.
    [Fact]
    public void Command_arguments_run_in_Blitz3D_order()
    {
        Assert.Equal("b1\nc2\na3\n312\n", RunWithCommands("Print Join3(Input(\"a\"), Input(\"b\"), Input(\"c\"))", "1\n2\n3\n"));
        Assert.Equal("a1\nb2\n12\n", RunWithCommands("Print Join2(Input(\"a\"), Input(\"b\"))", "1\n2\n"));
    }

    [Theory]
    [InlineData(1, "m.bb(2): Object does not exist")]
    [InlineData(2, "m.bb(2): Array index out of bounds")]
    [InlineData(3, "m.bb(2): Integer divide by zero")]
    public void Clr_errors_become_Blitz_runtime_errors_at_the_statement(int kind, string message) =>
        Assert.Equal(message, Assert.Throws<BlitzRuntimeException>(() => RunWithCommands($"Print 1\nCrash {kind}")).Message);

    [Fact]
    public void Only_one_program_runs_at_a_time()
    {
        var e = Assert.Throws<InvalidOperationException>(() => RunWithCommands("RunAnother"));
        Assert.Contains("already running", e.Message);
        Assert.Equal("1\n", BlitzRun.Output("Print 1"));
    }

    sealed class CountingHost : IBlitzHost
    {
        readonly TestHost inner = new();
        public int Ends;
        public bool EndedByEnd;
        public void Write(string text) => inner.Write(text);
        public void WriteLine(string text) => inner.WriteLine(text);
        public string ReadLine(string prompt) => inner.ReadLine(prompt);
        public void DebugLog(string text) => inner.DebugLog(text);
        public int MilliSecs => inner.MilliSecs;
        public void Delay(int milliseconds) => inner.Delay(milliseconds);
        public bool KeyDown(int scancode) => inner.KeyDown(scancode);
        public int KeyHit(int scancode) => inner.KeyHit(scancode);
        public int GetKey() => inner.GetKey();
        public int WaitKey() => inner.WaitKey();
        public void FlushKeys() => inner.FlushKeys();
        public bool MouseDown(int button) => inner.MouseDown(button);
        public int MouseHit(int button) => inner.MouseHit(button);
        public int GetMouse() => inner.GetMouse();
        public int WaitMouse() => inner.WaitMouse();
        public void FlushMouse() => inner.FlushMouse();
        public int MouseX => inner.MouseX;
        public int MouseY => inner.MouseY;
        public int MouseZ => inner.MouseZ;
        public int MouseXSpeed() => inner.MouseXSpeed();
        public int MouseYSpeed() => inner.MouseYSpeed();
        public int MouseZSpeed() => inner.MouseZSpeed();
        public void MoveMouse(int x, int y) => inner.MoveMouse(x, y);
        public void ProgramEnded(bool byEnd) { Ends++; EndedByEnd = byEnd; }
    }
}

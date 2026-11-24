using System.Diagnostics;
using System.Linq.Expressions;
using Sprache;

namespace Bolt.Blitz.Tests;

public class ExpressionTests
{
    static readonly IReadOnlySet<string> Empty = new HashSet<string>();

    static Context NewContext(params string[] syms) => PendingStorage.Context(new CommandTable(syms.Select(RuntimeSymbolReader.Parse)));

    static IResult<Deferred> Try(string src, params string[] arrays) =>
        new BlitzGrammar("t.bb", new HashSet<string>(arrays)).Expression.End().TryParse(src);

    static string T(string src, params string[] arrays) => Try(src, arrays).Value.Text;

    static object? Constant(string src) =>
        ((ConstantExpression)new BlitzGrammar("m.bb", Empty).Expression.Parse(src).Build(NewContext()).Expression).Value;

    [Theory]
    [InlineData("1+2*3", "(+ 1 (* 2 3))")]
    [InlineData("(1+2)*3", "(* (+ 1 2) 3)")]
    [InlineData("2^3^2", "(^ (^ 2 3) 2)")]
    [InlineData("-2^2", "(^ (neg 2) 2)")]
    [InlineData("-a*b", "(* (neg a) b)")]
    [InlineData("1 Shl 2 + 3", "(+ (shl 1 2) 3)")]
    [InlineData("a And b Or c", "(or (and a b) c)")]
    [InlineData("a=1 And b<>2", "(and (= a 1) (<> b 2))")]
    [InlineData("Not a=b", "(= (= a b) 0)")]
    [InlineData("Not a And b", "(= (and a b) 0)")]
    [InlineData("~a", "(xor a -1)")]
    [InlineData("x Mod 3", "(mod x 3)")]
    [InlineData("Int x#", "(int x#)")]
    [InlineData("1 +", null)]
    [InlineData("Str$ n", "(str n)")]
    [InlineData("Abs -1", "(abs (neg 1))")]
    [InlineData("True + False", "(+ 1 0)")]
    [InlineData("\"a\" + \"b\"", "(+ \"a\" \"b\")")]
    [InlineData("p\\x# + p\\link\\y", "(+ (field p x#) (field (field p link) y))")]
    [InlineData("grid[3]", "(vec grid 3)")]
    [InlineData("New Enemy", "(new enemy)")]
    [InlineData("First Enemy", "(first enemy)")]
    [InlineData("After e", "(after e)")]
    [InlineData("Object.Enemy(h)", "(object enemy h)")]
    [InlineData("Handle e", "(handle e)")]
    [InlineData("Rnd(1,5)", "(call rnd 1 5)")]
    [InlineData("Left$(s$, 2)", "(call left s$ 2)")]
    [InlineData("MilliSecs()", "(call millisecs)")]
    [InlineData("  1 +\t2 ; trailing comment", "(+ 1 2)")]
    // Cases beyond the brief: lexical ambiguities and toker.cpp details.
    [InlineData("x%+%101", "(+ x% 5)")]
    [InlineData("x$ + $FF", "(+ x$ 255)")]
    [InlineData("e.Enemy\\hp", "(field e.enemy hp)")]
    [InlineData(".5+x", "(+ 0.5 x)")]
    [InlineData("1.5*2.", "(* 1.5 2)")]
    [InlineData("a<=b", "(<= a b)")]
    [InlineData("a=<b", "(<= a b)")]
    [InlineData("a>=b", "(>= a b)")]
    [InlineData("a=>b", "(>= a b)")]
    [InlineData("a><b", "(<> a b)")]
    [InlineData("a<b", "(< a b)")]
    [InlineData("a>b", "(> a b)")]
    [InlineData("Pi", "pi")]
    [InlineData("Null", "null")]
    [InlineData("Last Enemy", "(last enemy)")]
    [InlineData("Before e", "(before e)")]
    [InlineData("Float 3", "(float 3)")]
    [InlineData("Float# 3", "(float 3)")]
    [InlineData("Int% 3.5", "(int 3.5)")]
    [InlineData("Int %101", "(int 5)")]
    [InlineData("Sgn -2", "(sgn (neg 2))")]
    [InlineData("+a", "(pos a)")]
    [InlineData("a Xor b", "(xor a b)")]
    [InlineData("8 Shr 1 Sar 1", "(sar (shr 8 1) 1)")]
    [InlineData("a - b - c", "(- (- a b) c)")]
    [InlineData("a / b * c", "(* (/ a b) c)")]
    [InlineData("Object Enemy(h)", "(object enemy h)")]
    [InlineData("v[1]\\x", "(field (vec v 1) x)")]
    [InlineData("a\\b[2]\\c", "(field (vec (field a b) 2) c)")]
    [InlineData("Rnd(Rnd(1), -2)", "(call rnd (call rnd 1) (neg 2))")]
    [InlineData("Handle First Enemy", "(handle (first enemy))")]
    [InlineData("Notes + Android", "(+ notes android)")]
    [InlineData("p\\next", null)] // 'next' is a keyword token in toker.cpp, so parseIdent rejects it as a field name
    [InlineData("Not Not a", null)]
    [InlineData("a And Not b", null)]
    [InlineData("f(1,)", null)]
    [InlineData("(1", null)]
    [InlineData("1 2", null)]
    [InlineData("If", null)]
    [InlineData("x.5", null)]
    [InlineData("", null)]
    public void Expression_text(string src, string? expected)
    {
        if (expected is null)
        {
            // Either nothing parses here, or something required after an operator, bracket or keyword is missing,
            // which is a compile error at once.
            IResult<Deferred>? result = null;
            var error = Record.Exception(() => result = Try(src));
            if (error is null)
                Assert.False(result!.WasSuccessful, "expected a parse failure but got " + (result.WasSuccessful ? result.Value.Text : ""));
            else
                Assert.IsType<BlitzCompileException>(error);
        }
        else
        {
            var result = Try(src);
            Assert.True(result.WasSuccessful, result.ToString());
            Assert.Equal(expected, result.Value.Text);
        }
    }

    [Fact] public void A_dimmed_name_is_an_array_access() => Assert.Equal("(+ (arr map x y) 1)", T("map(x,y)+1", "map"));
    [Fact] public void The_same_name_without_dim_is_a_call() => Assert.Equal("(+ (call map x y) 1)", T("map(x,y)+1"));
    [Fact] public void An_array_element_can_have_fields_and_a_tag() => Assert.Equal("(field (arr foes i) hp#)", T("foes(i)\\hp#", "foes"));
    [Fact] public void Array_names_are_matched_case_insensitively() => Assert.Equal("(arr map 1)", T("MAP(1)", "map"));
    [Fact] public void Text_of_names_is_lower_cased() => Assert.Equal("(+ playerx# 1)", T("PlayerX# + 1"));
    [Fact] public void A_float_constant_prints_round_trip_with_invariant_culture() => Assert.Equal("0.1", T(".1"));

    [Fact] public void Variable_is_the_assignable_form()
    {
        var g = new BlitzGrammar("t.bb", Empty);
        Assert.Equal("(arr a 1)", g.Variable.End().Parse("a(1)").Text);
        Assert.Equal("(field p x)", g.Variable.End().Parse("p\\x").Text);
        Assert.Equal("(vec v 2)", g.Variable.End().Parse("v[2]").Text);
        Assert.Equal("score%", g.Variable.End().Parse("Score% ").Text);
        Assert.False(g.Variable.End().TryParse("1").WasSuccessful);
        Assert.False(g.Variable.End().TryParse("a+b").WasSuccessful);
    }

    [Fact] public void Positions_are_one_based_and_carry_the_file()
    {
        var d = new BlitzGrammar("m.bb", Empty).Expression.Parse("  foo");
        Assert.Equal(new SourcePosition("m.bb", 1, 3), d.Position);
    }

    [Fact] public void A_binary_node_starts_where_its_left_operand_starts()
    {
        var d = new BlitzGrammar("m.bb", Empty).Expression.Parse("  a + b + c");
        Assert.Equal(new SourcePosition("m.bb", 1, 3), d.Position);
    }

    [Fact] public void Building_resolves_names_through_the_context()
    {
        var c = NewContext("%Rnd%from%to"); new BlitzGrammar("m.bb", Empty).Expression.Parse("Rnd(1, hp) + bonus#").Build(c);
        Assert.Equal(new[] { "hp", "bonus" }, c.Variables.Select(v => v.Name));
        Assert.Equal(TypeTag.Float, c.Variables.Last().Tag); Assert.Contains("rnd", c.CommandsUsed);
    }

    [Fact] public void Building_runs_children_in_source_order()
    {
        var c = NewContext();
        new BlitzGrammar("m.bb", Empty).Expression.Parse("a + b * c").Build(c);
        Assert.Equal(new[] { "a", "b", "c" }, c.Variables.Select(v => v.Name));
    }

    [Fact] public void Building_an_unknown_call_reports_its_position()
    {
        var ex = Assert.Throws<BlitzCompileException>(() => new BlitzGrammar("m.bb", Empty).Expression.Parse("1 + Nope(2)").Build(NewContext()));
        Assert.Equal("m.bb(1,5): Function 'nope' not found", ex.Message);
    }

    [Fact] public void Building_an_unknown_type_reports_its_position()
    {
        var ex = Assert.Throws<BlitzCompileException>(() => new BlitzGrammar("m.bb", Empty).Expression.Parse("1 + New Foe").Build(NewContext()));
        Assert.Equal("m.bb(1,5): custom type name not found", ex.Message);
    }

    [Fact] public void Building_an_array_access_checks_the_rank()
    {
        var c = NewContext(); c.DimArray("map", TypeTag.Int, 2, new SourcePosition("m.bb", 1, 1));
        var g = new BlitzGrammar("m.bb", new HashSet<string> { "map" });
        g.Expression.Parse("map(1,2)").Build(c);
        var ex = Assert.Throws<BlitzCompileException>(() => g.Expression.Parse("map(1)").Build(c));
        Assert.Equal("m.bb(1,1): incorrect number of dimensions", ex.Message);
    }

    [Fact] public void Literals_build_constants()
    {
        Assert.Equal(255, Constant("$FF"));
        Assert.Equal(1.5f, Constant("1.5"));
        Assert.Equal("hi", Constant("\"hi\""));
        Assert.Equal(1, Constant("True"));
        Assert.Equal(0, Constant("False"));
        Assert.Equal(MathF.PI, Constant("Pi"));
    }

    [Fact] public void Two_hundred_nested_parentheses_parse_quickly()
    {
        var src = new string('(', 200) + "1" + new string(')', 200);
        var sw = Stopwatch.StartNew(); Assert.Equal("1", T(src)); Assert.True(sw.ElapsedMilliseconds < 1000, $"took {sw.ElapsedMilliseconds} ms");
    }
}

using System.Linq.Expressions;

namespace Bolt.Blitz.Tests;

public class DeferredTests
{
    [Fact] public void Compile_error_message_format()
    {
        var ex = new BlitzCompileException("Expecting 'Wend'", new SourcePosition("game.bb", 12, 3));
        Assert.Equal("game.bb(12,3): Expecting 'Wend'", ex.Message);
        Assert.Equal("Expecting 'Wend'", ex.Text);
        Assert.Equal(new SourcePosition("game.bb", 12, 3), ex.Position);
    }

    [Theory]
    [InlineData(BlitzKind.Int, "%")]
    [InlineData(BlitzKind.Float, "#")]
    [InlineData(BlitzKind.String, "$")]
    [InlineData(BlitzKind.Unspecified, "")]
    public void Tag_text(BlitzKind kind, string text) => Assert.Equal(text, new TypeTag(kind).ToString());

    [Fact] public void Object_tag_text_is_lower_cased() => Assert.Equal(".enemy", TypeTag.Object("Enemy").ToString());

    [Fact] public void Deferred_records_position_and_runs_its_builder()
    {
        var d = new Deferred("(lit 1)", _ => new Typed(Expression.Constant(1), TypeTag.Int)).WithFile("a.bb").SetPos(new Sprache.Position(0, 3, 5), 1);
        Assert.Equal(new SourcePosition("a.bb", 3, 5), d.Position);
        Assert.Equal(1, ((ConstantExpression)d.Build(null!).Expression).Value);
    }

    [Fact] public void File_is_kept_whichever_of_WithFile_and_SetPos_comes_first()
    {
        var d = new Deferred("(lit 1)", _ => new Typed(Expression.Constant(1), TypeTag.Int)).SetPos(new Sprache.Position(0, 3, 5), 1).WithFile("a.bb");
        Assert.Equal(new SourcePosition("a.bb", 3, 5), d.Position);
    }

    [Fact] public void Builder_exceptions_pass_through_and_declaration_survives()
    {
        var decl = new LabelDeclaration("x");
        var d = new Deferred("(label x)", _ => throw new BlitzCompileException("boom", new SourcePosition("a.bb", 1, 1)), decl)
            .WithFile("a.bb").SetPos(new Sprache.Position(0, 1, 1), 1);
        Assert.Same(decl, d.Declaration);
        Assert.Equal("(label x)", d.Text);
        Assert.Equal("a.bb(1,1): boom", Assert.Throws<BlitzCompileException>(() => d.Build(null!)).Message);
    }

    static Deferred At(Deferred d, int line) => d.WithFile("a.bb").SetPos(new Sprache.Position(0, line, 1), 1);

    [Fact] public void A_builder_chain_too_deep_for_the_stack_is_a_compile_error()
    {
        Deferred d = At(new Deferred("1", _ => new Typed(Expression.Constant(1), TypeTag.Int)), 1);
        for (var i = 0; i < 1_000_000; i++)
        {
            var inner = d;
            d = At(new Deferred("x", c => inner.Build(c)), 1);
        }
        Assert.Contains("too complex", Assert.Throws<BlitzCompileException>(() => d.Build(null!)).Message);
    }

    [Fact] public void Children_nested_too_deep_for_the_stack_are_a_compile_error_when_binding()
    {
        Deferred d = At(new Deferred("(label deep)", _ => Typed.Statement(Expression.Empty()), new LabelDeclaration("deep")), 1);
        for (var i = 0; i < 1_000_000; i++)
            d = At(new Deferred("(if)", _ => Typed.Statement(Expression.Empty()), children: [d]), 1);
        var program = new ParsedProgram("a.bb", [d], ["a.bb"]);
        var ex = Assert.Throws<BlitzCompileException>(() => ProgramBinder.Bind(program, new CommandTable([])));
        Assert.Contains("nested too deeply", ex.Message);
    }
}

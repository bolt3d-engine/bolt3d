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
        var d = new Deferred("(lit 1)", _ => Expression.Constant(1)).WithFile("a.bb").SetPos(new Sprache.Position(0, 3, 5), 1);
        Assert.Equal(new SourcePosition("a.bb", 3, 5), d.Position);
        Assert.Equal(1, ((ConstantExpression)d.Build(null!)).Value);
    }

    [Fact] public void File_is_kept_whichever_of_WithFile_and_SetPos_comes_first()
    {
        var d = new Deferred("(lit 1)", _ => Expression.Constant(1)).SetPos(new Sprache.Position(0, 3, 5), 1).WithFile("a.bb");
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
}

using Bolt.Ide.Core;

namespace Bolt.Ide.Tests.Core;

public class CallContextTests
{
    static readonly string File = Path.GetFullPath(Path.Combine(Path.GetTempPath(), "bolt-ide-callcontext", "main.bb"));

    static CallInfo? At(string textWithCaret)
    {
        var caret = textWithCaret.IndexOf('|');
        var text = textWithCaret.Remove(caret, 1);
        var outline = OutlineBuilder.Build(File, f => string.Equals(f, File, StringComparison.OrdinalIgnoreCase) ? text : null);
        return CallContext.At(text, caret, outline, CommandCatalog.Default);
    }

    [Theory]
    [InlineData("Color |", "Color", 0)]
    [InlineData("Color 255,0,|", "Color", 2)]
    [InlineData("x = Rnd(1,|", "Rnd", 1)]
    [InlineData("Color 255, Rnd(|", "Rnd", 0)]
    [InlineData("Color 255, Rnd(1,2), |", "Color", 2)]
    [InlineData("Text 0,0,\"a,b,c\",|", "Text", 3)]
    [InlineData("If a Then Color 1,|", null, 0)]
    [InlineData("Cls : Color 1,|", "Color", 1)]
    [InlineData("Color|", null, 0)]
    [InlineData("Color 1,2 ; note |", null, 0)]
    [InlineData("Color 1, (2+|", "Color", 1)]
    [InlineData("Text 0,0,\"a,b|", "Text", 2)]
    public void Call(string textWithCaret, string? name, int index)
    {
        var info = At(textWithCaret);
        if (name is null)
        {
            Assert.Null(info);
            return;
        }
        Assert.NotNull(info);
        Assert.Equal(name, info.Name);
        Assert.Equal(index, info.ParameterIndex);
        Assert.True(info.IsCommand);
    }

    [Fact]
    public void ProgramFunction()
    {
        var info = At("Function Add(a, b#)\nEnd Function\nAdd(1,|");
        Assert.NotNull(info);
        Assert.Equal("Add", info.Name);
        Assert.False(info.IsCommand);
        Assert.Equal(2, info.ParameterSpans.Count);
        Assert.Equal(1, info.ParameterIndex);
        Assert.Equal("Add(a, b#)", info.Signature);
        Assert.Equal("b#", info.Signature.Substring(info.ParameterSpans[1].Start, info.ParameterSpans[1].Length));
    }

    [Fact]
    public void ProgramFunctionDefaultsAndStringsAreNotParameters()
    {
        var info = At("Function Say$(text$=\"a,b\", n%=1)\nEnd Function\nSay(|");
        Assert.NotNull(info);
        Assert.Equal(2, info.ParameterSpans.Count);
        Assert.Equal("text$", info.Signature.Substring(info.ParameterSpans[0].Start, info.ParameterSpans[0].Length));
        Assert.Equal("n%", info.Signature.Substring(info.ParameterSpans[1].Start, info.ParameterSpans[1].Length));
    }

    [Fact]
    public void TooManyArguments_IndexBeyondSpans()
    {
        var info = At("Function One(a)\nEnd Function\nOne(1,2,|");
        Assert.NotNull(info);
        Assert.Equal(2, info.ParameterIndex);
        Assert.Single(info.ParameterSpans);
    }

    [Fact]
    public void SpansMatchSignatureText()
    {
        var info = At("Color |");
        Assert.NotNull(info);
        var span = info.ParameterSpans[1];
        Assert.Equal("green", info.Signature.Substring(span.Start, span.Length));
    }

    [Fact]
    public void ProgramFunctionShadowsCommand()
    {
        var info = At("Function Color(q)\nEnd Function\nColor |");
        Assert.NotNull(info);
        Assert.False(info.IsCommand);
    }
}

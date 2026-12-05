using Bolt.Ide.Core;

namespace Bolt.Ide.Tests.Core;

public class SignatureTextTests
{
    [Theory]
    [InlineData("Graphics", "Graphics width,height[,depth=0,mode=0]")]
    [InlineData("Color", "Color red,green,blue")]
    [InlineData("Flip", "Flip [vwait=1]")]
    [InlineData("KeyHit", "KeyHit(key)")]
    [InlineData("LoadImage", "LoadImage(bmpfile$)")]
    [InlineData("Sin", "Sin#(degrees#)")]
    [InlineData("MilliSecs", "MilliSecs()")]
    public void Signature(string name, string expected)
    {
        Assert.True(CommandCatalog.Default.TryGet(name, out var command));
        Assert.Equal(expected, SignatureText.Of(command));
    }

    [Fact]
    public void Signature_Spans()
    {
        Assert.True(CommandCatalog.Default.TryGet("Graphics", out var command));
        var text = SignatureText.Of(command, out var spans);
        Assert.Equal(4, spans.Count);
        Assert.Equal("width", text.Substring(spans[0].Start, spans[0].Length));
        Assert.Equal("depth", text.Substring(spans[2].Start, spans[2].Length));
    }

    [Fact]
    public void Signature_SpanCoversTheTag()
    {
        Assert.True(CommandCatalog.Default.TryGet("LoadImage", out var command));
        var text = SignatureText.Of(command, out var spans);
        Assert.Equal("bmpfile$", text.Substring(spans[0].Start, spans[0].Length));
    }
}

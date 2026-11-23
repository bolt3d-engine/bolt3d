namespace Bolt.Blitz.Tests.Runtime;

public class BlitzRuntimeExceptionTests
{
    [Fact] public void Message_is_the_text_when_there_is_no_position()
    {
        var e = new BlitzRuntimeException("Array index out of bounds");
        Assert.Equal("Array index out of bounds", e.BlitzMessage);
        Assert.Equal("Array index out of bounds", e.Message);
        Assert.Null(e.Position);
    }

    [Fact] public void Message_has_file_and_line_when_positioned()
    {
        var e = new BlitzRuntimeException("Array index out of bounds") { Position = new SourcePosition("game.bb", 12, 3) };
        Assert.Equal("game.bb(12): Array index out of bounds", e.Message);
        Assert.Equal("Array index out of bounds", e.BlitzMessage);
    }
}

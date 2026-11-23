namespace Bolt.Tests;

public class CloseAfterFramesTests
{
    [Theory]
    [InlineData(null, 0)]
    [InlineData("", 0)]
    [InlineData("abc", 0)]
    [InlineData("0", 0)]
    [InlineData("-3", 0)]
    [InlineData("2.5", 0)]
    [InlineData(" 5", 0)]
    [InlineData("99999999999", 0)]
    [InlineData("1", 1)]
    [InlineData("30", 30)]
    public void Only_a_positive_integer_turns_the_hook_on(string? value, int expected) =>
        Assert.Equal(expected, Window.ParseCloseAfterFrames(value));
}

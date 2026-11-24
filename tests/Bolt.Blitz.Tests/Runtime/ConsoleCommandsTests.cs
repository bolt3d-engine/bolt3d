namespace Bolt.Blitz.Tests.Runtime;

public class ConsoleCommandsTests
{
    static BlitzRuntime Make(TestHost host) => new(host, new BlitzRunOptions());

    [Fact] public void Print_and_Write()
    {
        var h = new TestHost();
        var r = Make(h);
        ConsoleCommands.Print(r, "hi");
        ConsoleCommands.Print(r);
        ConsoleCommands.Write(r, "a");
        ConsoleCommands.Write(r, "");
        Assert.Equal("hi\n\na", h.Output.ToString());
    }

    [Fact] public void Input_returns_the_answer()
    {
        var h = new TestHost("bob");
        Assert.Equal("bob", ConsoleCommands.Input(Make(h), "Name? "));
        Assert.Equal("Name? bob\n", h.Output.ToString());
    }

    [Fact] public void DebugLog_goes_to_the_host()
    {
        var h = new TestHost();
        ConsoleCommands.DebugLog(Make(h), "note");
        Assert.Equal(["note"], h.DebugLines);
    }
}

using Bolt.Blitz.Tests.Conformance;
using Bolt.Ui;

namespace Bolt.Blitz.Tests.Commands;

/// <summary>The Gui commands' checks that need no window (Bolt.Blitz.SmokeTests GuiBridgeTests runs them in one). Real
/// Blitz3D has none of these commands, so they run on a <see cref="TestHost"/> only.</summary>
[Collection(BlitzProgramsCollection.Name)]
public sealed class GuiCommandTests
{
    [Fact] public void Anchors_parse_in_any_case_and_unknown_ones_are_named()
    {
        Assert.Equal(Anchor.BottomRight, GuiCommands.ParseAnchor("Bottom-Right"));
        Assert.Equal(Anchor.TopLeft, GuiCommands.ParseAnchor("top-left"));
        Assert.Equal(Anchor.Top, GuiCommands.ParseAnchor("TOP"));
        Assert.Equal(Anchor.TopRight, GuiCommands.ParseAnchor("top-right"));
        Assert.Equal(Anchor.Left, GuiCommands.ParseAnchor("left"));
        Assert.Equal(Anchor.Center, GuiCommands.ParseAnchor("Center"));
        Assert.Equal(Anchor.Right, GuiCommands.ParseAnchor("right"));
        Assert.Equal(Anchor.BottomLeft, GuiCommands.ParseAnchor("bottom-left"));
        Assert.Equal(Anchor.Bottom, GuiCommands.ParseAnchor("bottom"));
        var error = Assert.Throws<BlitzRuntimeException>(() => GuiCommands.ParseAnchor("middle"));
        Assert.Equal("Unknown anchor \"middle\": use top-left, top, top-right, left, center, right, bottom-left, bottom or bottom-right",
            error.BlitzMessage);
    }

    [Theory]
    [InlineData("GuiBegin")]
    [InlineData("GuiEnd")]
    [InlineData("GuiPanel \"p\", 0, 0, 10, 10")]
    [InlineData("GuiEndRow")]
    public void Commands_without_a_window_say_so(string program) =>
        Assert.Equal("This command needs a window", Fails(program).BlitzMessage);

    [Fact] public void The_host_input_is_empty_unless_a_host_gives_one()
    {
        IBlitzHost console = new ConsoleHost();
        Assert.Equal(default, console.ReadGuiInput());
        var host = new TestHost { NextGuiInput = new GuiInput { Pointer = new(3, 4) } };
        Assert.Equal(new System.Numerics.Vector2(3, 4), ((IBlitzHost)host).ReadGuiInput().Pointer);
    }

    static BlitzRuntimeException Fails(string source) =>
        Assert.Throws<BlitzRuntimeException>(() => BlitzRun.Load(source, new TestHost()).Run());
}

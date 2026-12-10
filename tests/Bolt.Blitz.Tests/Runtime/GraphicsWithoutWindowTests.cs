using Bolt.Blitz.Tests.Conformance;

namespace Bolt.Blitz.Tests.Runtime;

/// <summary>Graphics commands on hosts with no window, and the window host's pure parts. The window itself is tested in
/// Bolt.Blitz.SmokeTests.</summary>
[Collection(BlitzProgramsCollection.Name)]
public class GraphicsWithoutWindowTests
{
    [Theory]
    [InlineData("Graphics 640,480")]
    [InlineData("Print GraphicsWidth()")]
    [InlineData("Cls")]
    [InlineData("Flip")]
    [InlineData("SetBuffer BackBuffer()")]
    [InlineData("Color 1,2,3")]
    public void Display_commands_need_a_window(string source) =>
        Assert.Equal("This command needs a window", BlitzRun.Fails(source).BlitzMessage);

    [Fact]
    public void OpenMovie_needs_a_window() =>
        Assert.Equal("This command needs a window", BlitzRun.Fails("m=OpenMovie(\"x.mpg\")").BlitzMessage);

    /// <summary>Bolt's fixed mode list, not the oracle's (which lists the machine's real modes).</summary>
    [Fact]
    public void Mode_and_driver_queries_need_no_window()
    {
        var host = new TestHost();
        BlitzRun.Load("Print CountGfxDrivers()\nPrint GfxDriverName(1)\nPrint CountGfxModes()\nPrint GfxModeWidth(2)\nPrint GfxModeExists(1920,1080,16)", host).Run();
        Assert.Equal("1\nPrimary Display Driver\n10\n640\n1\n", host.Output.ToString());
    }

    [Fact]
    public void The_pace_clock_ticks_at_whole_periods_and_always_ahead()
    {
        var clock = new PaceClock(60);
        Assert.Equal(1.0 / 60, clock.NextTick(0), 9);
        Assert.Equal(2.0 / 60, clock.NextTick(1.0 / 60), 9);   // on a tick: the next one
        Assert.Equal(60.0 / 60, clock.NextTick(0.99), 9);
    }

    [Fact]
    public void A_window_host_starts_with_WaitAtEnd_from_the_options()
    {
        Assert.True(new WindowHost(new BlitzRunOptions { Debug = true }).WaitAtEnd);
        Assert.False(new WindowHost(new BlitzRunOptions { Debug = false }).WaitAtEnd);
    }
}

namespace Bolt.Blitz.SmokeTests;

/// <summary>The run control on a real WindowHost in this process: headless windows, the frame count, the virtual clock
/// and the scene dump.</summary>
[Collection(WindowCollection.Name)]
public sealed class RunControlTests
{
    [Fact]
    public void A_headless_run_draws_but_never_shows_its_window_or_covers_the_screen()
    {
        bool? visible = null;
        var (host, output) = GraphicsRun.RunWith("""
            Graphics 320,240,1,2
            ClsColor 0,0,200 : Cls
            Flip
            Print GraphicsWidth()
            """, o => o.Control.Headless = true, h => h.Script.AfterPumps(3, x => visible = x.OpenWindowForTests?.IsVisible));
        Assert.Equal("320\n", output);
        Assert.False(visible);
        Assert.False(host.InFullscreen);
    }

    [Fact]
    public void Without_run_control_nothing_changes_the_clock_counts_no_frame_limit_and_the_window_shows()
    {
        bool? visible = null;
        var (_, output) = GraphicsRun.RunWith("""
            Graphics 160,120,0,2
            t = MilliSecs()
            Delay 50
            Print MilliSecs() - t >= 50
            For i = 1 To 3 : Flip : Next
            Print "done"
            """, null, h => h.Script.AfterPumps(3, x => visible = x.OpenWindowForTests?.IsVisible));
        Assert.Equal("1\ndone\n", output);
        Assert.True(visible);
    }

    [Fact]
    public void The_frame_count_and_the_virtual_clock_follow_flips_and_vwait()
    {
        RunControl? seen = null;
        var (_, output) = GraphicsRun.RunWith("""
            Graphics 160,120,0,2
            Flip : Print MilliSecs()
            Flip False : Print MilliSecs()
            VWait : Print MilliSecs()
            Flip : Print MilliSecs()
            """, o => { o.Control.FixedTime = true; seen = o.Control; }, null);
        Assert.Equal("16\n33\n50\n66\n", output);
        Assert.Equal(3, seen!.Frames);
    }
}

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

    [Fact]
    public void The_scene_dump_lists_entities_with_class_name_place_body_visibility_and_parent()
    {
        var report = new StringWriter { NewLine = "\n" };
        GraphicsRun.RunWith("""
            Graphics3D 320,240,0,2
            WorldGravity 0,-10,0
            cam = CreateCamera() : PositionEntity cam, 0, 5, -10 : NameEntity cam, "eye"
            ball = CreateSphere() : PositionEntity ball, 1, 5, 2 : EntityBody ball, 2 : NameEntity ball, "ball"
            piv = CreatePivot(ball) : HideEntity piv
            For i = 1 To 2 : UpdateWorld : RenderWorld : Flip : Next
            """, o =>
            {
                o.Control.DumpSceneFrames.Add(1);
                o.Control.Report = report;
            }, null);
        var lines = report.ToString().Split('\n', StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal("scene at frame 1: 3 entities", lines[0]);
        Assert.Matches(@"^  #\d+ Camera ""eye"" pos 0,5,-10 rot 0,0,0$", lines[1]);
        Assert.Matches(@"^  #(\d+) Mesh ""ball"" pos 1,4\.99\d*,2 rot 0,0,0 body mass 2 vel 0,-0\.16\d*,0$", lines[2]);
        var ball = System.Text.RegularExpressions.Regex.Match(lines[2], @"#(\d+)").Groups[1].Value;
        Assert.Matches($@"^  #\d+ Pivot pos 1,4\.99\d*,2 rot 0,0,0 hidden parent #{ball}$", lines[3]);
        Assert.Equal(4, lines.Length);
    }

    [Fact]
    public void The_scene_dump_as_json_and_without_a_3d_world()
    {
        var report = new StringWriter { NewLine = "\n" };
        GraphicsRun.RunWith("Graphics 160,120,0,2\nFlip", o =>
        {
            o.Control.DumpSceneFrames.Add(1);
            o.Control.DumpJson = true;
            o.Control.Report = report;
        }, null);
        var json = System.Text.Json.JsonDocument.Parse(report.ToString()).RootElement;
        Assert.Equal(1, json.GetProperty("frame").GetInt32());
        Assert.False(json.GetProperty("world").GetBoolean());
        Assert.Equal(0, json.GetProperty("entities").GetArrayLength());
    }
}

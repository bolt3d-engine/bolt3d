using System.Globalization;
using Bolt.Blitz.Tests.Conformance;

namespace Bolt.Blitz.SmokeTests;

/// <summary>
/// The 2D physics commands (Bolt's own: real Blitz3D has none of them, so nothing here is sent to the oracle) as Blitz
/// programs after <c>Graphics 640,480,0,2</c>: bodies falling, resting, pushed, spun and carried, bodies made from
/// images, what Graphics, Graphics3D, EndGraphics and the end of the run free, and every runtime error with its exact
/// message. Everything is in pixels, pixels per second and degrees clockwise on screen (y down).
/// </summary>
[Collection(WindowCollection.Name)]
[Trait("Category", "Gpu")]
public sealed class BodyCommandsTests
{
    const string Header = "Graphics 640,480,0,2\n";

    /// <summary>A static line along y 400 and gravity 600 pixels per second squared, down.</summary>
    const string Ground = "ground = CreateLineBody(0,400,640,400)\nBodyGravity 0,600\n";

    /// <summary>What the program (after the header) prints; never compared with real Blitz3D.</summary>
    static string Output(string program) => GraphicsRun.Run(Header + program).Output;

    /// <summary>The printed lines of the program, without the empty one after the last line end.</summary>
    static string[] Lines(string program) => Output(program).TrimEnd('\n').Split('\n');

    static float Number(string text) => float.Parse(text, CultureInfo.InvariantCulture);

    static float[] Numbers(string program) => Lines(program).Select(Number).ToArray();

    /// <summary>Five crates of 32 stacked on the ground, then 300 updates; <c>lowest</c> is the bottom one.</summary>
    const string Crates = Ground + """
        Dim crates(5)
        For i = 1 To 5
          crates(i) = CreateBoxBody(32,32,1)
          PositionBody crates(i),320,380-i*34
        Next
        lowest = crates(1)

        """;

    [Fact]
    public void Five_crates_come_to_rest() =>
        Assert.Equal(["384", "1"], Lines(Crates + """
            For k = 1 To 300 : UpdateBodies : Next
            Print Int(BodyY(lowest))
            Print BodyAsleep(lowest)
            """));

    [Fact]
    public void Without_BodyGravity_nothing_falls() =>
        Assert.Equal("100.0\n100.0\n", Output("""
            b = CreateBoxBody(32,32,1) : PositionBody b,100,100
            Print BodyY(b)
            For k = 1 To 60 : UpdateBodies : Next
            Print BodyY(b)
            """));

    /// <summary>An impulse of 8 on mass 4 gives 2 pixels per second at any scale (forgetting the conversion to units
    /// would read 64 or 128).</summary>
    [Theory]
    [InlineData("")]
    [InlineData("PixelsPerUnit 64\n")]
    public void PushBody_sets_the_velocity_BodyVelocityX_reads(string ppu) =>
        Assert.Equal("2.0\n", Output(ppu + """
            b = CreateBoxBody(32,32,4)
            PushBody b,8,0
            Print BodyVelocityX(b)
            """));

    [Fact]
    public void BodyVelocity_round_trips() =>
        Assert.Equal("30.0 -40.0\n", Output("""
            b = CreateBoxBody(32,32,1)
            BodyVelocity b,30,-40
            Print BodyVelocityX(b)+" "+BodyVelocityY(b)
            """));

    /// <summary>120 on mass 2 for 1/60 s: 1 pixel per second along y, none along x.</summary>
    [Fact]
    public void ForceBody_pushes_along_its_own_axes()
    {
        var n = Numbers("""
            b = CreateBoxBody(32,32,2)
            ForceBody b,0,120
            UpdateBodies
            Print BodyVelocityX(b)
            Print BodyVelocityY(b)
            """);
        Assert.Equal(0f, n[0], 1e-4f);
        Assert.Equal(1f, n[1], 0.01f);
    }

    /// <summary>90 degrees a second for 15 updates of 1/60 s: 22.5 degrees, clockwise (the angle grows), less the
    /// damping of 3% a second, which leaves the spin at 90 x (1 - 0.03/60)^15 = 89.33.</summary>
    [Fact]
    public void SpinBody_turns_BodyAngle_clockwise()
    {
        var n = Numbers("""
            b = CreateBoxBody(32,32,1)
            SpinBody b,90
            Print BodySpin(b)
            For k = 1 To 15 : UpdateBodies : Next
            Print BodyAngle(b)
            Print BodySpin(b)
            """);
        Assert.Equal(90f, n[0], 0.01f);
        Assert.InRange(n[1], 21f, 22.5f);
        Assert.Equal(90f, n[2], 1f);
    }

    /// <summary>A static body reads the place it was asked for at once, before the update that sweeps it there; the
    /// angle reads in -180..180.</summary>
    [Fact]
    public void PositionBody_RotateBody_and_the_readers() =>
        Assert.Equal("123.5 -40.0 -170.0\n123.5 -40.0 -170.0\n123.5 -40.0 -170.0\n", Output("""
            d = CreateBoxBody(32,32,1)
            PositionBody d,123.5,-40 : RotateBody d,190
            Print BodyX(d)+" "+BodyY(d)+" "+BodyAngle(d)
            s = CreateBoxBody(32,32,0)
            PositionBody s,123.5,-40 : RotateBody s,190
            Print BodyX(s)+" "+BodyY(s)+" "+BodyAngle(s)
            UpdateBodies
            Print BodyX(s)+" "+BodyY(s)+" "+BodyAngle(s)
            """));

    /// <summary>A static platform moved 2 pixels right before each of 120 updates carries a crate resting on it (friction
    /// 1, gravity 600: it slips about 12 of the 240 pixels), and is never reported asleep.</summary>
    [Fact]
    public void A_platform_moved_with_PositionBody_carries_a_crate()
    {
        var n = Numbers("""
            BodyGravity 0,600
            platform = CreateBoxBody(200,8,0) : PositionBody platform,200,300
            crate = CreateBoxBody(32,32,1) : PositionBody crate,200,280
            BodyFriction platform,1 : BodyFriction crate,1
            For k = 1 To 30 : UpdateBodies : Next
            x0# = BodyX(crate)
            For k = 1 To 120
              PositionBody platform,BodyX(platform)+2,BodyY(platform)
              UpdateBodies
            Next
            Print BodyX(crate)-x0
            Print BodyAsleep(platform)
            Print BodyY(crate) < BodyY(platform)
            """);
        Assert.True(n[0] >= 216, $"the crate moved {n[0]} px");
        Assert.Equal(0, n[1]);
        Assert.Equal(1, n[2]);
    }

    /// <summary>Task 2's slope: a static box 800 x 20 turned 20 degrees, a box of 32 resting on it turned the same way,
    /// gravity 313.9 (9.81 units at 32 pixels per unit), 120 updates: frictions 0 slide more than 150 px, frictions 1
    /// move less than 3.</summary>
    [Theory]
    [InlineData(0, true)]
    [InlineData(1, false)]
    public void BodyFriction_0_slides_and_1_holds(int friction, bool slides)
    {
        var moved = Numbers($"""
            BodyGravity 0,313.9
            slope = CreateBoxBody(800,20,0) : PositionBody slope,400,400 : RotateBody slope,20
            box = CreateBoxBody(32,32,1) : PositionBody box,400+Sin(20)*26,400-Cos(20)*26 : RotateBody box,20
            BodyFriction slope,{friction} : BodyFriction box,{friction}
            x0# = BodyX(box) : y0# = BodyY(box)
            For k = 1 To 120 : UpdateBodies : Next
            Print Sqr((BodyX(box)-x0)^2+(BodyY(box)-y0)^2)
            """)[0];
        if (slides) Assert.True(moved > 150, $"friction {friction} moved {moved} px");
        else Assert.True(moved < 3, $"friction {friction} moved {moved} px");
    }

    /// <summary>Task 2's drop: a ball of radius 16 dropped 64 px onto a line under gravity 313.9 arrives at about 200
    /// px/s; with bounce 0.8 it comes back up at more than 150, with 0 at less than 1.</summary>
    [Theory]
    [InlineData("0.8", true)]
    [InlineData("0", false)]
    public void BodyBounce_makes_a_dropped_ball_rebound(string bounce, bool rebounds)
    {
        var n = Numbers($"""
            BodyGravity 0,313.9
            ground = CreateLineBody(-1000,400,2000,400)
            ball = CreateCircleBody(16,1) : PositionBody ball,100,320
            BodyBounce ball,{bounce}
            arrival# = 0 : rebound# = 0
            For k = 1 To 120
              UpdateBodies
              vy# = BodyVelocityY(ball)
              If rebound = 0 And vy > arrival Then arrival = vy
              If vy < 0 And -vy > rebound Then rebound = -vy
            Next
            Print arrival
            Print rebound
            """);
        Assert.True(n[0] > 190, $"the ball arrived at {n[0]} px/s");
        if (rebounds) Assert.True(n[1] > 150, $"bounce {bounce} came back at {n[1]} px/s");
        else Assert.True(n[1] < 1, $"bounce {bounce} came back at {n[1]} px/s");
    }

    /// <summary>Task 2's scene: a ball of radius 3.2 shot at 3200 px/s (53.3 px a step) at a moving wall 3.2 x 320 whose
    /// centre is 160 px plus half a step away, so no step ends with the ball on the wall.</summary>
    [Theory]
    [InlineData("", "through")]
    [InlineData("BodyBullet ball,1", "stopped")]
    public void BodyBullet_stops_a_fast_ball_at_a_thin_moving_wall(string bullet, string outcome) =>
        Assert.Equal(outcome + "\n", Output($"""
            wall = CreateBoxBody(3.2,320,1) : PositionBody wall,160+3200.0/60/2,0
            ball = CreateCircleBody(3.2,1)
            {bullet}
            BodyVelocity ball,3200,0
            For k = 1 To 20 : UpdateBodies : Next
            If BodyX(ball) > BodyX(wall) Then Print "through" Else Print "stopped"
            """));

    [Fact]
    public void WakeBody_turns_BodyAsleep_from_1_to_0() =>
        Assert.Equal("0\n1\n0\n", Output(Ground + """
            crate = CreateBoxBody(32,32,1) : PositionBody crate,100,384
            Print BodyAsleep(crate)
            For k = 1 To 180 : UpdateBodies : Next
            Print BodyAsleep(crate)
            WakeBody crate
            Print BodyAsleep(crate)
            """));

    /// <summary>An image of 40 x 20 with its handle at its middle, no gravity, a wall line at x 300, the body sent right
    /// at 100 px/s for 2 s.</summary>
    static string ImageBody(string make, string afterMake = "") => $"""
        img = CreateImage(40,20) : HandleImage img,20,10
        wall = CreateLineBody(300,0,300,480)
        {make}
        {afterMake}
        PositionBody b,100,100
        BodyVelocity b,100,0
        For k = 1 To 120 : UpdateBodies : Next
        Print BodyX(b)

        """;

    /// <summary>A box body rests with its right edge (20 px from the origin) on the wall; a circle body (shape 1) is a
    /// circle of radius 10, half the smaller side, on the image's middle.</summary>
    [Theory]
    [InlineData("b = CreateBody(img,1,3)", 280f)]
    [InlineData("b = CreateBody(img,1)", 280f)]
    [InlineData("b = CreateBody(img,1,1)", 290f)]
    public void CreateBody_takes_size_and_origin_from_the_image(string make, float x) =>
        Assert.Equal(x, Numbers(ImageBody(make))[0], 1f);

    /// <summary>The image's size and handle are read when the body is made; a later HandleImage does not move it.</summary>
    [Fact]
    public void The_image_handle_is_read_once() =>
        Assert.Equal(280f, Numbers(ImageBody("b = CreateBody(img,1)", "HandleImage img,0,0"))[0], 1f);

    /// <summary>The body made from an image is a body of its own: FreeImage leaves it.</summary>
    [Fact]
    public void FreeImage_leaves_the_body() =>
        Assert.Equal("150.0\n", Output("""
            img = CreateImage(40,20)
            b = CreateBody(img,1) : PositionBody b,150,100
            FreeImage img
            UpdateBodies
            Print BodyX(b)
            """));

    /// <summary>A window host opens a display when the run starts: a 2D command needs no Graphics call.</summary>
    [Fact]
    public void No_Graphics_call_is_needed()
    {
        var y = Number(GraphicsRun.Run("""
            b = CreateBoxBody(10,10,1)
            BodyGravity 0,600
            For k = 1 To 30 : UpdateBodies : Next
            Print BodyY(b)
            """).Output.TrimEnd('\n'));
        Assert.True(y > 10, $"the body fell to {y}");
    }

    /// <summary>A 3D body under WorldGravity and a 2D body under BodyGravity: UpdateBodies moves only the 2D one and
    /// UpdateWorld only the 3D one.</summary>
    [Fact]
    public void The_2D_and_3D_worlds_never_touch() =>
        Assert.Equal("1\n1\n1\n1\n", GraphicsRun.Run("""
            Graphics3D 640,480,0,2
            WorldGravity 0,-20,0
            crate = CreateCube() : PositionEntity crate,0,10,0 : EntityBody crate,1
            b = CreateBoxBody(10,10,1)
            BodyGravity 0,600
            ey# = EntityY(crate) : by# = BodyY(b)
            For k = 1 To 10 : UpdateBodies : Next
            Print EntityY(crate) = ey
            Print BodyY(b) > by
            ey = EntityY(crate) : by = BodyY(b)
            For k = 1 To 10 : UpdateWorld : Next
            Print BodyY(b) = by
            Print EntityY(crate) < ey
            """).Output);

    /// <summary>Graphics frees the 2D world: the next one has no gravity, and its scale may be set (no body
    /// exists).</summary>
    [Fact]
    public void Graphics_again_starts_a_new_2D_world() =>
        Assert.Equal("0.0\n", Output("""
            a = CreateBoxBody(10,10,1) : c = CreateCircleBody(5,1)
            BodyGravity 0,600
            For k = 1 To 10 : UpdateBodies : Next
            Graphics 640,480,0,2
            PixelsPerUnit 64
            b = CreateBoxBody(10,10,1)
            For k = 1 To 60 : UpdateBodies : Next
            Print BodyY(b)
            """));

    /// <summary>A program that makes a body, keeps the 2D world (<see cref="BodyProbe.ProbeKeep2D"/>), then closes the
    /// display by <paramref name="path"/> (an empty path: the end of the run): the kept world is disposed.</summary>
    [Theory]
    [InlineData("Graphics 640,480,0,2")]
    [InlineData("Graphics3D 640,480,0,2")]
    [InlineData("EndGraphics")]
    [InlineData("")]
    public void The_2D_world_is_disposed_with_the_display(string path)
    {
        BodyProbe.Kept = null;
        var output = GraphicsRun.Run(Header + "b = CreateBoxBody(10,10,1)\nProbeKeep2D\nPrint ProbeAlive2D()\n" + path,
            null, typeof(BodyProbe)).Output;
        Assert.Equal("1\n", output);   // alive before the path
        var kept = Assert.IsType<Bolt.Physics.PhysicsWorld2D>(BodyProbe.Kept);
        Assert.True(kept.IsDisposed);
    }

    /// <summary>Review Focus 4: one update takes at most 10 steps of 1/60 s, however long it is; a body falling from rest
    /// under gravity 600 goes at most 600 x (1 + 2 + ... + 10) / 60² in them.</summary>
    [Fact]
    public void UpdateBodies_with_a_huge_step_returns()
    {
        var fell = Numbers("""
            b = CreateBoxBody(10,10,1) : PositionBody b,100,100
            BodyGravity 0,600
            UpdateBodies 1000000
            Print BodyY(b)-100
            """)[0];
        Assert.InRange(fell, 0.01f, 600f * 55 / 3600 + 0.01f);
    }

    /// <summary>UpdateBodies 0 and -1 take no step; an update with no world does nothing.</summary>
    [Fact]
    public void UpdateBodies_of_0_or_less_takes_no_step() =>
        Assert.Equal("100.0\n", Output("""
            UpdateBodies
            b = CreateBoxBody(10,10,1) : PositionBody b,100,100
            BodyGravity 0,600
            UpdateBodies 0 : UpdateBodies -1
            Print BodyY(b)
            """));

    [Fact]
    public void Two_runs_print_the_same()
    {
        var program = Crates + """
            For k = 1 To 120
              UpdateBodies
              For i = 1 To 5 : Print BodyX(crates(i))+" "+BodyY(crates(i))+" "+BodyAngle(crates(i)) : Next
            Next
            """;
        var first = Output(program);
        Assert.Equal(first, Output(program));
        Assert.Equal(600, first.Split('\n', StringSplitOptions.RemoveEmptyEntries).Length);
    }

    /// <summary>FreeBody removes the body: what rested on it falls, and its handle is gone.</summary>
    [Fact]
    public void FreeBody_lets_what_rested_on_it_fall() =>
        Assert.Equal("1\n", Output("""
            BodyGravity 0,600
            shelf = CreateBoxBody(200,8,0) : PositionBody shelf,200,300
            crate = CreateBoxBody(32,32,1) : PositionBody crate,200,280
            For k = 1 To 120 : UpdateBodies : Next
            y0# = BodyY(crate)
            FreeBody shelf
            For k = 1 To 30 : UpdateBodies : Next
            Print BodyY(crate) > y0 + 10
            """));

    [Theory]
    // a float argument that is not finite
    [InlineData("x# = 0 : b = CreateBoxBody(10,10,1) : PositionBody b,x/x,0", "PositionBody: every number must be finite")]
    [InlineData("x# = 0 : BodyGravity 0,1/x", "BodyGravity: every number must be finite")]
    [InlineData("x# = 0 : b = CreateBoxBody(10,10,1) : PushBody b,1,0,0,1/x", "PushBody: every number must be finite")]
    [InlineData("x# = 0 : b = CreateBoxBody(10,10,1) : ForceBody b,-1/x,0", "ForceBody: every number must be finite")]
    [InlineData("x# = 0 : b = CreateBoxBody(10,10,1) : RotateBody b,x/x", "RotateBody: every number must be finite")]
    [InlineData("x# = 0 : b = CreateBoxBody(10,10,1) : BodyVelocity b,0,x/x", "BodyVelocity: every number must be finite")]
    [InlineData("x# = 0 : b = CreateBoxBody(10,10,1) : SpinBody b,1/x", "SpinBody: every number must be finite")]
    [InlineData("x# = 0 : b = CreateBoxBody(10,10,1) : BodyFriction b,x/x", "BodyFriction: every number must be finite")]
    [InlineData("x# = 0 : b = CreateBoxBody(10,10,1) : BodyBounce b,x/x", "BodyBounce: every number must be finite")]
    [InlineData("x# = 0 : PixelsPerUnit 1/x", "PixelsPerUnit: every number must be finite")]
    [InlineData("x# = 0 : UpdateBodies x/x", "UpdateBodies: every number must be finite")]
    [InlineData("x# = 0 : b = CreateBoxBody(10,1/x,1)", "CreateBoxBody: every number must be finite")]
    [InlineData("x# = 0 : b = CreateCircleBody(5,x/x)", "CreateCircleBody: every number must be finite")]
    [InlineData("x# = 0 : b = CreateLineBody(0,0,1/x,0)", "CreateLineBody: every number must be finite")]
    [InlineData("x# = 0 : i = CreateImage(8,8) : b = CreateBody(i,1/x)", "CreateBody: every number must be finite")]
    // one of px, py given
    [InlineData("b = CreateBoxBody(10,10,1) : PushBody b,1,0,5", "PushBody: give both px and py or none")]
    [InlineData("b = CreateBoxBody(10,10,1) : ForceBody b,1,0,5", "ForceBody: give both px and py or none")]
    // not a live body
    [InlineData("b = CreateBoxBody(10,10,1) : Graphics 640,480,0,2 : Print BodyX(b)", "Body does not exist")]
    [InlineData("FreeBody 7", "Body does not exist")]
    [InlineData("b = CreateBoxBody(10,10,1) : FreeBody b : PositionBody b,1,1", "Body does not exist")]
    [InlineData("b = CreateBoxBody(10,10,1) : FreeBody b : FreeBody b", "Body does not exist")]
    [InlineData("i = CreateImage(8,8) : PositionBody i,1,1", "Body does not exist")]
    [InlineData("x# = 0 : PositionBody 3,x/x,0", "Body does not exist")]
    [InlineData("b = CreateBoxBody(10,10,1) : EndGraphics : Print BodyY(b)", "Body does not exist")]
    // mass below 0
    [InlineData("i = CreateImage(8,8) : b = CreateBody(i,-1)", "CreateBody: mass must be 0 or more")]
    [InlineData("b = CreateBoxBody(10,10,-1)", "CreateBoxBody: mass must be 0 or more")]
    [InlineData("b = CreateCircleBody(5,-0.5)", "CreateCircleBody: mass must be 0 or more")]
    // shape
    [InlineData("i = CreateImage(8,8) : b = CreateBody(i,1,2)", "CreateBody: shape must be 1 (circle) or 3 (box)")]
    [InlineData("i = CreateImage(8,8) : b = CreateBody(i,1,0)", "CreateBody: shape must be 1 (circle) or 3 (box)")]
    // sizes
    [InlineData("b = CreateBoxBody(0,10,1)", "CreateBoxBody: width and height must be more than 0")]
    [InlineData("b = CreateBoxBody(10,-1,1)", "CreateBoxBody: width and height must be more than 0")]
    [InlineData("b = CreateCircleBody(0,1)", "CreateCircleBody: radius must be more than 0")]
    [InlineData("b = CreateLineBody(5,6,5,6)", "CreateLineBody: the two ends must not be the same point")]
    // a static body moved as a dynamic one
    [InlineData("b = CreateBoxBody(10,10,0) : PushBody b,1,0", "PushBody: a static body (mass 0) cannot be moved this way")]
    [InlineData("b = CreateBoxBody(10,10,0) : ForceBody b,1,0,0,0", "ForceBody: a static body (mass 0) cannot be moved this way")]
    [InlineData("b = CreateLineBody(0,0,10,0) : BodyVelocity b,1,0", "BodyVelocity: a static body (mass 0) cannot be moved this way")]
    [InlineData("b = CreateCircleBody(5,0) : SpinBody b,10", "SpinBody: a static body (mass 0) cannot be moved this way")]
    // surface
    [InlineData("b = CreateBoxBody(10,10,1) : BodyFriction b,-0.1", "BodyFriction: friction must be 0 or more")]
    [InlineData("b = CreateBoxBody(10,10,1) : BodyBounce b,1.5", "BodyBounce: bounce must be between 0 and 1")]
    [InlineData("b = CreateBoxBody(10,10,1) : BodyBounce b,-0.5", "BodyBounce: bounce must be between 0 and 1")]
    // the scale
    [InlineData("PixelsPerUnit 0", "PixelsPerUnit: pixels must be more than 0")]
    [InlineData("PixelsPerUnit -5", "PixelsPerUnit: pixels must be more than 0")]
    [InlineData("b = CreateBoxBody(10,10,1) : PixelsPerUnit 64", "PixelsPerUnit: it can only be changed while no body exists")]
    // the image
    [InlineData("b = CreateBody(99,1)", "Image does not exist")]
    public void Errors(string program, string message) =>
        Assert.Equal(message, GraphicsRun.Fails(Header + program).BlitzMessage);

    /// <summary>What a static body allows: waking, friction, bounce, bullet; and reads velocity, spin and sleep as
    /// 0.</summary>
    [Fact]
    public void A_static_body_reads_still_and_takes_its_surface() =>
        Assert.Equal("0.0 0.0 0.0 0\n", Output("""
            s = CreateBoxBody(10,10,0)
            WakeBody s : BodyFriction s,1 : BodyBounce s,1 : BodyBullet s,1
            Print BodyVelocityX(s)+" "+BodyVelocityY(s)+" "+BodySpin(s)+" "+BodyAsleep(s)
            """));

    /// <summary>The 2D half of the loading check: a 2D program with images and no body loads no physics; one with a body
    /// loads Bolt.Physics and Aether but not Bepu; a 3D physics program does not load Aether.</summary>
    [Fact]
    public void A_2D_program_loads_Aether_and_not_Bepu_and_a_plain_one_neither()
    {
        using var runner = new LoadedAssembliesRunner();
        const string plain = "Graphics 320,240,0,2 : i=CreateImage(8,8) : RotateImage i,30 : DrawImage i,10,10 : Graphics 320,240,0,2 : Flip\n";
        string[] everything = ["Bolt.Physics", "BepuPhysics", "BepuUtilities", "Aether.Physics2D"];

        var without = runner.Run(plain, window: true);
        Assert.Equal("ENDED", without.Result);
        Assert.Contains("Bolt.Blitz", without.Loaded);
        Assert.Empty(without.Loaded.Intersect(everything));

        var with = runner.Run(plain + "b=CreateBoxBody(10,10,1) : UpdateBodies\n", window: true);
        Assert.Equal("ENDED", with.Result);
        Assert.Contains("Bolt.Physics", with.Loaded);
        Assert.Contains("Aether.Physics2D", with.Loaded);
        Assert.DoesNotContain("BepuPhysics", with.Loaded);

        var threeD = runner.Run("Graphics3D 320,240,0,2\nc = CreateCube()\nEntityBody c,1\nUpdateWorld\n", window: true);
        Assert.Equal("ENDED", threeD.Result);
        Assert.Contains("BepuPhysics", threeD.Loaded);
        Assert.DoesNotContain("Aether.Physics2D", threeD.Loaded);
    }

    #region DrawBody

    /// <summary>On the back buffer: <c>quad</c>, a 40 x 40 image whose quarters are red, green, blue and yellow from the
    /// top-left, clockwise, with its handle at its middle; the <c>Function</c> <c>Px$</c> prints a pixel of the current
    /// buffer as $RRGGBB in hexadecimal.</summary>
    const string Quad = """
        SetBuffer BackBuffer()
        quad = CreateImage(40,40)
        SetBuffer ImageBuffer(quad)
        Color 255,0,0 : Rect 0,0,20,20,1
        Color 0,255,0 : Rect 20,0,20,20,1
        Color 0,0,255 : Rect 20,20,20,20,1
        Color 255,255,0 : Rect 0,20,20,20,1
        SetBuffer BackBuffer()
        MidHandle quad

        """;

    const string Px = """

        Function Px$(x, y)
          Return Hex$(ReadPixel(x, y) And $FFFFFF)
        End Function
        """;

    const string Red = "00FF0000", Green = "0000FF00", Blue = "000000FF", Yellow = "00FFFF00", White = "00FFFFFF",
        Black = "00000000";

    /// <summary>The middles of the quarters red, green, blue, yellow (from the middle of the image) turned
    /// <paramref name="angle"/> degrees clockwise on screen, in whole pixels.</summary>
    static (int X, int Y)[] Probes(float angle)
    {
        var (sin, cos) = MathF.SinCos(angle * MathF.PI / 180);
        return [.. new (int X, int Y)[] { (-10, -10), (10, -10), (10, 10), (-10, 10) }.Select(p =>
            ((int)MathF.Round(p.X * cos - p.Y * sin), (int)MathF.Round(p.X * sin + p.Y * cos)))];
    }

    /// <summary>A body turned by RotateBody draws as RotateImage turns a copy of its image (no filtering): each quarter
    /// lands where the copy's does, in its own colour. At 90 degrees the red quarter is at the top right.</summary>
    [Theory]
    [InlineData(30f)]
    [InlineData(90f)]
    [InlineData(-135f)]
    public void DrawBody_turns_as_RotateImage_turns(float angle)
    {
        var a = angle.ToString(CultureInfo.InvariantCulture);
        var probes = Probes(angle);
        var reads = string.Concat(probes.Select(p => $"Print Px$(150+{p.X},200+{p.Y})+\" \"+Px$(450+{p.X},200+{p.Y})\n"));
        var lines = Lines(Quad + $"""
            TFormFilter 0
            b = CreateBody(quad,1) : PositionBody b,150,200 : RotateBody b,{a}
            DrawBody b
            copy = CopyImage(quad) : RotateImage copy,{a}
            DrawImage copy,450,200

            """ + reads + "End\n" + Px);
        Assert.Equal([$"{Red} {Red}", $"{Green} {Green}", $"{Blue} {Blue}", $"{Yellow} {Yellow}"], lines);
        if (angle == 90f)
            Assert.True(probes[0] is ( > 0, < 0), "the red quarter is at the top right");
    }

    /// <summary>At angle 0 the body lands on whole pixels as DrawImage at BodyX, BodyY would: every pixel of the 40 x 40
    /// area equals DrawImage's.</summary>
    [Fact]
    public void At_angle_0_DrawBody_draws_what_DrawImage_draws() =>
        Assert.Equal([Red, "0"], Lines(Quad + """
            b = CreateBody(quad,1) : PositionBody b,100.4,99.6
            DrawBody b
            DrawImage quad,300,100
            Print Px$(90,90)
            differ = 0
            For y = 60 To 139
              For x = 60 To 139
                If ReadPixel(x, y) <> ReadPixel(x + 200, y) Then differ = differ + 1
              Next
            Next
            Print differ
            End

            """ + Px));

    /// <summary>Review Focus 5: the mask colour (black) stays transparent in a turned quad; the white background shows
    /// through the turned black quarter, and the others draw.</summary>
    [Fact]
    public void The_mask_colour_stays_transparent() =>
        Assert.Equal([White, Green, Blue, Yellow], Lines(Quad + """
            SetBuffer ImageBuffer(quad) : Color 0,0,0 : Rect 0,0,20,20,1 : SetBuffer BackBuffer()
            ClsColor 255,255,255 : Cls
            b = CreateBody(quad,1) : PositionBody b,150,200 : RotateBody b,45
            DrawBody b
            Print Px$(150,186) : Print Px$(164,200) : Print Px$(150,214) : Print Px$(136,200)
            End

            """ + Px));

    /// <summary>Review Focus 5: the viewport clips a turned body on the GPU: the left half (yellow) draws, the right half
    /// (green) beyond the viewport's edge leaves the white background.</summary>
    [Fact]
    public void The_viewport_clips_a_turned_body() =>
        Assert.Equal([Yellow, White], Lines(Quad + """
            ClsColor 255,255,255 : Cls
            Viewport 0,0,150,480
            b = CreateBody(quad,1) : PositionBody b,150,200 : RotateBody b,45
            DrawBody b
            Viewport 0,0,640,480
            Print Px$(140,200) : Print Px$(160,200)
            End

            """ + Px));

    /// <summary>Review Focus 5: Origin moves a turned body as it moves DrawImage.</summary>
    [Fact]
    public void The_origin_moves_a_turned_body() =>
        Assert.Equal([Yellow, Green, Red, Blue, Black], Lines(Quad + """
            Origin 50,0
            b = CreateBody(quad,1) : PositionBody b,100,200 : RotateBody b,45
            DrawBody b
            Origin 0,0
            Print Px$(136,200) : Print Px$(164,200) : Print Px$(150,186) : Print Px$(150,214) : Print Px$(86,200)
            End

            """ + Px));

    /// <summary>A turned body drawn into an image buffer, the image then drawn on the back buffer.</summary>
    [Fact]
    public void DrawBody_into_an_image_buffer() =>
        Assert.Equal([Yellow, Green, Red, Blue], Lines(Quad + """
            target = CreateImage(100,100)
            b = CreateBody(quad,1) : PositionBody b,50,50 : RotateBody b,45
            SetBuffer ImageBuffer(target)
            DrawBody b
            SetBuffer BackBuffer()
            DrawImage target,300,300
            Print Px$(336,350) : Print Px$(364,350) : Print Px$(350,336) : Print Px$(350,364)
            End

            """ + Px));

    /// <summary>The owner's rule, GPU 2D with fast sprite batches: a hundred turned bodies of one image are a hundred
    /// quads in the open frame's batch, as a hundred DrawImages of it are, so the frame takes as many draw calls.</summary>
    [Fact]
    public void A_hundred_turned_bodies_cost_what_a_hundred_DrawImages_cost()
    {
        static int DrawCalls(string draw) => GraphicsRun.Run(Header + Quad + $"""
            b = CreateBody(quad,1)
            Cls
            For k = 0 To 99
              x = 40 + (k Mod 10) * 60 : y = 40 + (k / 10) * 44
              {draw}
            Next
            Flip

            """, h => h.CountDrawCalls = true).Host.MostDrawCallsInAPresent;
        var bodies = DrawCalls("PositionBody b,x,y : RotateBody b,k*3.6 : DrawBody b");
        var images = DrawCalls("DrawImage quad,x,y");
        Assert.Equal(images, bodies);
    }

    /// <summary>DrawBody draws the frame asked for.</summary>
    [Fact]
    public void DrawBody_of_a_frame() =>
        Assert.Equal([Green], Lines("""
            SetBuffer BackBuffer()
            i = CreateImage(20,20,2)
            SetBuffer ImageBuffer(i,1) : Color 0,255,0 : Rect 0,0,20,20,1 : SetBuffer BackBuffer()
            MidHandle i
            b = CreateBody(i,1) : PositionBody b,100,100 : RotateBody b,30
            DrawBody b,1
            Print Px$(100,100)
            End

            """ + Px));

    [Theory]
    [InlineData("b = CreateBoxBody(10,10,1) : DrawBody b", "DrawBody: this body has no image; make it with CreateBody")]
    [InlineData("i = CreateImage(8,8) : b = CreateBody(i,1) : FreeImage i : DrawBody b", "DrawBody: the body's image was freed")]
    [InlineData("i = CreateImage(8,8) : b = CreateBody(i,1) : DrawBody b,1", "Image frame out of range")]
    [InlineData("DrawBody 5", "Body does not exist")]
    public void DrawBody_errors(string program, string message) =>
        Assert.Equal(message, GraphicsRun.Fails(Header + program).BlitzMessage);

    #endregion
}

/// <summary>Commands that let a test hold the run's 2D world and look at it.</summary>
public static class BodyProbe
{
    /// <summary>The world kept by the last <see cref="ProbeKeep2D"/>.</summary>
    internal static IDisposable? Kept;

    /// <summary>Keeps the run's current 2D world (null when there is none).</summary>
    [BlitzCommand] public static void ProbeKeep2D(BlitzRuntime runtime) => Kept = BodyCommands.World2DOf(runtime);

    /// <summary>1 while the kept world is not disposed.</summary>
    [BlitzCommand] public static int ProbeAlive2D(BlitzRuntime runtime) =>
        Kept is Bolt.Physics.PhysicsWorld2D { IsDisposed: false } ? 1 : 0;
}

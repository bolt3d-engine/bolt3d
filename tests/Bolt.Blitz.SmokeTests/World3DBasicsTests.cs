using Bolt.Scene;

namespace Bolt.Blitz.SmokeTests;

/// <summary>Graphics3D, the run's world, RenderWorld mixed with 2D, the 3D handle checks and the "no effect" warning (Task
/// B1). Outputs compared with the oracle (GraphicsRun.Output) were confirmed on Blitz3D 1.98 (BOLT_ORACLE=1). Tests that
/// read 3D pixels or error texts are Bolt-only: 3D pictures are not expected to match real Blitz3D, and the oracle runs
/// Blitz3D's release build, which has no debug-mode error texts (those come from bbblitz3d.cpp).</summary>
[Collection(WindowCollection.Name)]
[Trait("Category", "Gpu")]
public sealed class World3DBasicsTests
{
    static readonly Type Probe = typeof(World3DProbe);

    static string[] Lines(string output) => output.TrimEnd('\n').Split('\n');

    /// <summary>Review Focus 3: Cls, 2D drawing, RenderWorld, Text, Flip in one frame. The camera is made while a 2D
    /// viewport is set, so it takes that viewport (as bbCreateCamera does) and 2D outside it stays visible.</summary>
    [Fact]
    public void RenderWorld_draws_between_2D_and_leaves_the_2D_state_as_it_was()
    {
        var lines = Lines(GraphicsRun.Run("""
            Graphics3D 160,120,0,2
            Viewport 40,30,80,60
            cam=CreateCamera()
            Viewport 0,0,160,120
            cube=CreateCube()
            PositionEntity cube,0,0,4
            EntityColor cube,0,255,0
            ClsColor 255,0,0
            Cls
            Color 0,0,255
            Rect 2,2,10,10
            early=ReadPixel(80,60)
            Origin 5,6
            Viewport 1,1,150,110
            Color 1,2,3
            ClsColor 4,5,6
            RenderWorld
            centre=ReadPixel(75,54)
            outside=ReadPixel(-5,-6)
            cr=ColorRed() : cg=ColorGreen() : cb=ColorBlue()
            back=GraphicsBuffer()=BackBuffer()
            Plot -4,-5
            Plot -5,-6
            Origin 0,0
            Viewport 150,0,10,10
            Cls
            Viewport 0,0,160,120
            Color 255,255,255
            Text 72,54,"WW"
            Flip 0
            LockBuffer
            white=0
            For y=54 To 70
                For x=72 To 100
                    If ReadPixelFast(x,y)=$FFFFFFFF Then white=white+1
                Next
            Next
            camCorner=ReadPixelFast(42,32)
            red=ReadPixelFast(150,110)
            blue=ReadPixelFast(5,5)
            p11=ReadPixelFast(1,1)
            p00=ReadPixelFast(0,0)
            cls2=ReadPixelFast(155,5)
            UnlockBuffer
            Print Hex(early)
            Print Hex(centre)
            Print Hex(outside)
            Print cr+" "+cg+" "+cb
            Print back
            Print white
            Print Hex(camCorner)
            Print Hex(red)
            Print Hex(blue)
            Print Hex(p11)
            Print Hex(p00)
            Print Hex(cls2)
            """).Output);

        Assert.Equal("FFFF0000", lines[0]);   // the CPU copy was valid (red) before RenderWorld
        var centre = Convert.ToUInt32(lines[1], 16);   // read through the origin (5,6): the cube, not the stale red
        Assert.True((centre & 0xFF00FF) == 0 && ((centre >> 8) & 0xFF) is >= 120 and <= 135, $"centre {lines[1]}");
        Assert.Equal("FF000000", lines[2]);   // outside the viewport: the mask colour, so the viewport is still 1,1,150,110
        Assert.Equal("1 2 3", lines[3]);
        Assert.Equal("1", lines[4]);
        Assert.True(int.Parse(lines[5]) > 0, "Text drawn after RenderWorld lands on top of the cube");
        Assert.Equal("FF000000", lines[6]);   // the camera cleared its own viewport to black
        Assert.Equal("FFFF0000", lines[7]);   // 2D outside the camera's viewport stays
        Assert.Equal("FF0000FF", lines[8]);
        Assert.Equal("FF010203", lines[9]);   // Plot -4,-5 went through the origin, in the colour set before RenderWorld
        Assert.Equal("FFFF0000", lines[10]);  // Plot -5,-6 fell outside the viewport
        Assert.Equal("FF040506", lines[11]);  // the cls colour set before RenderWorld
    }

    [Fact]
    public void RenderWorld_twice_with_cameras_of_different_viewports_keeps_the_2D_viewport()
    {
        var lines = Lines(GraphicsRun.Run("""
            Graphics3D 160,120,0,2
            AmbientLight 255,255,255
            ClsColor 255,0,0
            Cls
            Viewport 0,0,80,120
            cam1=CreateCamera()
            cube=CreateCube()
            PositionEntity cube,0,0,4
            RenderWorld
            Viewport 80,0,80,120
            cam2=CreateCamera()
            RenderWorld
            ClsColor 0,0,255
            Cls
            LockBuffer
            a=ReadPixelFast(40,60) : b=ReadPixelFast(2,2) : c=ReadPixelFast(120,60)
            UnlockBuffer
            Print Hex(a)+" "+Hex(b)+" "+Hex(c)
            """).Output);
        Assert.Equal("FFFFFFFF FF000000 FF0000FF", lines[^1]);
    }

    /// <summary>Real Blitz3D 1.98: Graphics3D makes the back buffer current (bbgraphics.cpp graphics() with GRAPHICS_3D);
    /// RenderWorld renders into the back buffer whatever buffer is current (gxScene's target is the back canvas; the
    /// manual: "Rendering to other buffers is currently not supported"); TrisRendered keeps the count of the last
    /// RenderWorld across Graphics and Graphics3D (a static of bbblitz3d.cpp).</summary>
    [Fact]
    public void Graphics3D_makes_the_back_buffer_current_and_RenderWorld_always_renders_into_it() =>
        Assert.Equal("1\n0\n12\nFF000000\nFF00FF00\nFF000000\n12\n12\n1\n", GraphicsRun.Output("""
            Graphics3D 320,240,0,2
            onBack=GraphicsBuffer()=BackBuffer()
            t0=TrisRendered()
            cam=CreateCamera()
            c=CreateCube()
            PositionEntity c,0,0,5
            ClsColor 255,0,0
            Cls
            RenderWorld
            t1=TrisRendered()
            p0=ReadPixel(0,0)
            img=CreateImage(32,32)
            SetBuffer ImageBuffer(img)
            ClsColor 0,255,0
            Cls
            SetBuffer BackBuffer()
            ClsColor 255,0,0
            Cls
            SetBuffer ImageBuffer(img)
            RenderWorld
            pimg=ReadPixel(0,0,ImageBuffer(img))
            pb=ReadPixel(0,0,BackBuffer())
            Print onBack
            Print t0
            Print t1
            Print Hex(p0)
            Print Hex(pimg)
            Print Hex(pb)
            Graphics 320,240,0,2
            Print TrisRendered()
            Graphics3D 320,240,0,2
            Print TrisRendered()
            Print GraphicsBuffer()=BackBuffer()
            End
            """));

    /// <summary>HWTexUnits answers 8 on Blitz3D 1.98 here too; GfxDriverCaps3D answers 110 there (cube maps supported),
    /// 100 in Bolt (no cube maps yet: docs/blitz-differences.md).</summary>
    [Fact]
    public void The_driver_queries_answer_fixed_values() =>
        Assert.Equal("8\n100\n", GraphicsRun.Run("""
            Graphics3D 160,120,0,2
            Print HWTexUnits()
            Print GfxDriverCaps3D()
            """).Output);

    /// <summary>The display opened by Graphics3D has a depth buffer, also after Print scrolled it (the scroll swaps the
    /// display's render target): the nearer cube, drawn first, stays in front of the farther one drawn after it.</summary>
    [Fact]
    public void The_3D_display_has_depth_also_after_Print_scrolled_it()
    {
        var lines = Lines(GraphicsRun.Run("""
            Graphics3D 160,120,0,2
            For i=1 To 20 : Print i : Next
            AmbientLight 255,255,255
            cam=CreateCamera()
            near=CreateCube()
            PositionEntity near,0,0,4
            EntityColor near,255,0,0
            far=CreateCube()
            PositionEntity far,0,0,8
            EntityColor far,0,255,0
            RenderWorld
            p=ReadPixel(80,60)
            Print Hex(p)
            """).Output);
        Assert.Equal("FFFF0000", lines[^1]);
    }

    [Fact]
    public void AmbientLight_CaptureWorld_UpdateWorld_and_RenderWorld_tween()
    {
        var lines = Lines(GraphicsRun.Run("""
            Graphics3D 160,120,0,2
            AmbientLight 255,255,255
            cam=CreateCamera()
            cube=CreateCube()
            PositionEntity cube,0,0,4
            CaptureWorld
            PositionEntity cube,-100,0,4
            UpdateWorld
            RenderWorld 0
            a=ReadPixel(80,60)
            RenderWorld
            b=ReadPixel(80,60)
            UpdateWorld 2
            Print Hex(a)+" "+Hex(b)
            """).Output);
        Assert.Equal("FFFFFFFF FF000000", lines[^1]);
    }

    /// <summary>WireFrame draws fewer pixels of the cube; AntiAlias gives edge pixels between the cube's white and the
    /// black background. TurnEntity turns the cube so its edges are not on pixel rows.</summary>
    [Fact]
    public void WireFrame_and_AntiAlias_change_the_picture()
    {
        var lines = Lines(GraphicsRun.Run("""
            Graphics3D 160,120,0,2
            AmbientLight 255,255,255
            cam=CreateCamera()
            cube=CreateCube()
            PositionEntity cube,0,0,4
            TurnEntity cube,20,30,10
            RenderWorld : Say()
            WireFrame 1
            RenderWorld : Say()
            WireFrame 0
            AntiAlias 1
            RenderWorld : Say()
            AntiAlias 0
            RenderWorld : Say()

            Function Say()
                LockBuffer
                lit=0 : between=0
                For y=0 To 119
                    For x=0 To 159
                        r=ReadPixelFast(x,y) And $FF
                        If r=255 Then lit=lit+1
                        If r>0 And r<255 Then between=between+1
                    Next
                Next
                UnlockBuffer
                Print lit+" "+between
            End Function
            """).Output);
        var counts = lines.Select(l => l.Split(' ').Select(int.Parse).ToArray()).ToArray();
        Assert.True(counts[0][0] > 500, $"solid cube: {lines[0]}");
        Assert.True(counts[1][0] < counts[0][0] / 2, $"wireframe: {lines[1]} against {lines[0]}");
        Assert.Equal(0, counts[0][1]);
        Assert.True(counts[2][1] > 10, $"antialiased: {lines[2]}");
        Assert.Equal(0, counts[3][1]);
    }

    // ----- errors: the texts of Blitz3D's debug build (bbblitz3d.cpp debug3d, debugEntity, debugParent, debugModel) -----

    [Theory]
    [InlineData("c=CreateCube()")]
    [InlineData("c=CreateCamera()")]
    [InlineData("RenderWorld")]
    [InlineData("WireFrame 1")]
    [InlineData("Print HWTexUnits()")]
    [InlineData("HWMultiTex 1")]
    [InlineData("Graphics 160,120,0,2 : c=CreateLight()")]
    [InlineData("Graphics3D 160,120,0,2 : Graphics 160,120,0,2 : AmbientLight 1,2,3")]
    [InlineData("Graphics3D 160,120,0,2 : EndGraphics : CaptureWorld")]
    public void A_3D_command_without_Graphics3D_is_an_error(string source)
    {
        Assert.Equal("3D Graphics mode not set", GraphicsRun.Fails(source).BlitzMessage);
        var release = Assert.Throws<BlitzRuntimeException>(() => GraphicsRun.RunWithOptions(o => o.Debug = false, source));
        Assert.Equal("3D Graphics mode not set", release.BlitzMessage);
    }

    [Theory]
    [InlineData("PositionEntity 1,0,0,0", "Entity does not exist")]   // debugEntity does not check the 3D mode first
    [InlineData("Graphics3D 160,120,0,2 : PositionEntity 0,0,0,0", "Entity does not exist")]
    [InlineData("Graphics3D 160,120,0,2 : c=CreateCube() : Graphics 160,120,0,2 : TurnEntity c,1,2,3", "Entity does not exist")]
    [InlineData("Graphics3D 160,120,0,2 : c=CreateCube() : Graphics3D 160,120,0,2 : PositionEntity c,1,2,3", "Entity does not exist")]
    [InlineData("Graphics3D 160,120,0,2 : c=CreateCube() : EndGraphics : PositionEntity c,1,2,3", "Entity does not exist")]
    [InlineData("Graphics3D 160,120,0,2 : c=CreateCube() : ClearWorld : PositionEntity c,1,2,3", "Entity does not exist")]
    [InlineData("Graphics3D 160,120,0,2 : i=CreateImage(4,4) : PositionEntity i,1,2,3", "Entity does not exist")]
    [InlineData("Graphics3D 160,120,0,2 : c=CreateCube(12345)", "Parent entity does not exist")]
    [InlineData("Graphics3D 160,120,0,2 : c=CreateCamera() : EntityColor c,1,2,3", "Entity is not a model")]
    public void A_bad_entity_handle_is_an_error(string source, string message) =>
        Assert.Equal(message, GraphicsRun.Fails(source).BlitzMessage);

    [Fact]
    public void ClearWorld_without_entities_keeps_them_and_entities_can_be_parents() =>
        Assert.Equal("", GraphicsRun.Run("""
            Graphics3D 160,120,0,2
            ClearWorld 0,1,1
            p=CreateCube()
            ClearWorld False
            c=CreateCube(p)
            l=CreateLight(2,c)
            cam=CreateCamera(p)
            PositionEntity c,1,2,3,True
            TurnEntity c,1,2,3,True
            EntityColor c,1,2,3
            RenderWorld
            """).Output);

    [Fact]
    public void ClearWorld_before_Graphics3D_does_nothing() =>
        Assert.Equal("ok\n", GraphicsRun.Run("ClearWorld\nPrint \"ok\"").Output);

    // ----- the "no effect" warning -----

    const string NoEffect = """
        Graphics3D 160,120,0,2
        HWMultiTex 1
        Dither 0
        HWMultiTex 0
        WBuffer 1
        Dither 1
        WBuffer 0
        Graphics3D 160,120,0,2
        HWMultiTex 1
        Print "done"
        """;

    static string DebugLogOf(bool debug)
    {
        var log = new StringWriter { NewLine = "\n" };
        var previous = Console.Error;
        GraphicsRun.OnGpu(() => Console.SetError(log));
        try
        {
            Assert.Equal("done\n", GraphicsRun.RunWithOptions(o => o.Debug = debug, NoEffect).Output);
        }
        finally
        {
            GraphicsRun.OnGpu(() => Console.SetError(previous));
        }
        return log.ToString();
    }

    [Fact]
    public void The_no_effect_warning_goes_to_the_debug_log_once_per_command_per_run_in_debug_mode() =>
        Assert.Equal("HWMultiTex has no effect in Bolt\nDither has no effect in Bolt\nWBuffer has no effect in Bolt\n",
            DebugLogOf(debug: true));

    [Fact]
    public void The_no_effect_warning_is_not_written_in_release_mode() =>
        Assert.Equal("", DebugLogOf(debug: false));

    // ----- run options -----

    [Theory]
    [InlineData(true, false, "8 0")]
    [InlineData(false, true, "32 1")]
    public void The_run_options_set_the_light_limit_and_the_lighting_mode(bool compatibility, bool pixelLighting, string expected)
    {
        var (_, output) = GraphicsRun.RunWithOptions(o =>
        {
            o.Compatibility3D = compatibility;
            o.PixelLighting = pixelLighting;
        }, """
            Graphics3D 160,120,0,2
            Print ProbeMaxLights()+" "+ProbePixelLighting()
            """, Probe);
        Assert.Equal(expected + "\n", output);
    }

    [Fact]
    public void The_run_options_default_to_compatibility_and_per_vertex_lighting()
    {
        var options = new BlitzRunOptions();
        Assert.True(options.Compatibility3D);
        Assert.False(options.PixelLighting);
    }
}

/// <summary>Commands that let a test look at the run's world.</summary>
public static class World3DProbe
{
    [BlitzCommand] public static int ProbeMaxLights(BlitzRuntime runtime) => Blitz3DState.Of(runtime).World.MaxLights;

    [BlitzCommand] public static int ProbePixelLighting(BlitzRuntime runtime) =>
        Blitz3DState.Of(runtime).World.Lighting == LightingMode.PerPixel ? 1 : 0;
}

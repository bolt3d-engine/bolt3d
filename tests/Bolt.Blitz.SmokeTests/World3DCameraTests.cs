using Bolt.Scene;

namespace Bolt.Blitz.SmokeTests;

/// <summary>The camera and light commands (Task B5) as Blitz programs after Graphics3D. The CameraProject numbers were
/// confirmed on Blitz3D 1.98 (tools/BlitzOracle, 2026-11-26) and are compared with it again under BOLT_ORACLE=1. Every
/// other test reads 3D pixels and is Bolt-only (3D pictures are never compared with real Blitz3D); error texts are
/// Blitz3D's debug-mode texts (bbblitz3d.cpp debugCamera, debugLight).</summary>
[Collection(WindowCollection.Name)]
[Trait("Category", "Gpu")]
public sealed class World3DCameraTests
{
    static string[] Lines(string output) => output.TrimEnd('\n').Split('\n');

    static uint Pixel(string hex) => Convert.ToUInt32(hex, 16);
    static int R(uint p) => (int)(p >> 16) & 255;
    static int G(uint p) => (int)(p >> 8) & 255;
    static int B(uint p) => (int)p & 255;

    // ---------------------------------------------------------------- CameraProject (oracle-compared)

    /// <summary>In front, behind, at and beyond the far distance, with a viewport (X and Y count from its corner, not the
    /// back buffer's), zoom, range, a moved and turned camera, orthographic (every point), mode 0 and an unknown mode
    /// (perspective), a camera under a scaled parent, a zero-size viewport (nothing projects); a new Graphics3D resets
    /// the result to 0 (blitz3d_open).</summary>
    [Fact]
    public void CameraProject_sets_ProjectedX_Y_Z_as_Blitz3D_does() =>
        Assert.Equal("""
            0.0 0.0 0.0
            160.0 120.0 1.0
            192.0 56.0 1.0
            91.4286 85.7143 1.0
            0.0 0.0 0.0
            0.0 0.0 0.0
            160.0 120.0 1.0
            0.0 0.0 0.0
            3360.0 6520.0 1.0
            60.0 5.0 1.0
            75.0 -25.0 1.0
            75.0 -25.0 0.5
            0.0 0.0 0.0
            1880.35 481.998 0.5
            0.0 0.0 0.0
            1284.08 333.123 0.5
            -1779.48 -3205.36 0.5
            1880.35 481.998 0.5
            1880.35 481.998 0.5
            195.556 72.5926 1.0
            0.0 0.0 0.0
            0.0 0.0 0.0

            """.Replace("\r\n", "\n"), GraphicsRun.Output("""
            Graphics3D 320,240,0,2
            P
            cam=CreateCamera()
            CameraProject cam,0,0,5 : P
            CameraProject cam,1,2,5 : P
            CameraProject cam,-3,1.5,7 : P
            CameraProject cam,1,2,-5 : P
            CameraProject cam,1,2,0 : P
            CameraProject cam,0,0,1000 : P
            CameraProject cam,0,0,1000.5 : P
            CameraProject cam,10,-20,0.5 : P
            CameraViewport cam,10,20,100,50
            CameraProject cam,1,2,5 : P
            CameraZoom cam,2.5
            CameraProject cam,1,2,5 : P
            CameraRange cam,0.5,20
            CameraProject cam,1,2,5 : P
            CameraProject cam,1,2,21 : P
            PositionEntity cam,3,-2,5 : RotateEntity cam,30,45,60
            CameraProject cam,4,1,9 : P
            CameraProject cam,-4,1,-9 : P
            CameraProjMode cam,2
            CameraProject cam,4,1,9 : P
            CameraProject cam,-4,1,-9 : P
            CameraProjMode cam,0
            CameraProject cam,4,1,9 : P
            CameraProjMode cam,7
            CameraProject cam,4,1,9 : P
            p=CreatePivot()
            PositionEntity p,1,1,1 : ScaleEntity p,2,3,4
            c2=CreateCamera(p)
            CameraProject c2,2,3,10 : P
            CameraViewport c2,0,0,0,0
            CameraProject c2,2,3,10 : P
            Graphics3D 320,240,0,2
            P
            End
            Function P()
            Print ProjectedX()+" "+ProjectedY()+" "+ProjectedZ()
            End Function
            """));

    /// <summary>Closing the world (Graphics, EndGraphics) keeps the last result: only blitz3d_open resets it (confirmed on
    /// Blitz3D 1.98).</summary>
    [Fact]
    public void The_projected_point_survives_Graphics_and_is_reset_by_the_next_Graphics3D() =>
        Assert.Equal("192.0 56.0 1.0\n0.0 0.0 0.0\n", GraphicsRun.Output("""
            Graphics3D 320,240,0,2
            cam=CreateCamera()
            CameraProject cam,1,2,5
            Graphics 320,240,0,2
            Print ProjectedX()+" "+ProjectedY()+" "+ProjectedZ()
            Graphics3D 320,240,0,2
            Print ProjectedX()+" "+ProjectedY()+" "+ProjectedZ()
            End
            """));

    // ---------------------------------------------------------------- GetCameraZoom (Bolt's own)

    /// <summary>GetCameraZoom (Bolt's own, decision 2 of the Milestone 5 report) reads what CameraZoom set: 1 for a new
    /// camera, each camera its own, any number kept as given; a camera placed by MirrorEntity keeps its own zoom, so the
    /// reader is how a program carries the main camera's zoom over. Not compared with Blitz3D, which has no such command.</summary>
    [Fact]
    public void GetCameraZoom_reads_the_zoom_CameraZoom_set_and_1_for_a_new_camera() =>
        Assert.Equal("1.0\n2.5 1.0\n0.5\n-3.0\n1.0 2.5\n", GraphicsRun.Run("""
            Graphics3D 160,120,0,2
            cam=CreateCamera()
            Print GetCameraZoom(cam)
            other=CreateCamera()
            CameraZoom cam,2.5
            Print GetCameraZoom(cam)+" "+GetCameraZoom(other)
            CameraZoom cam,0.5
            Print GetCameraZoom(cam)
            CameraZoom cam,-3
            Print GetCameraZoom(cam)
            CameraZoom cam,2.5
            glass=CreatePivot()
            MirrorEntity other,cam,glass
            a#=GetCameraZoom(other)
            CameraZoom other,GetCameraZoom(cam)
            Print a+" "+GetCameraZoom(other)
            """).Output);

    // ---------------------------------------------------------------- errors

    [Theory]
    [InlineData("c=CreateCube() : CameraZoom c,2", "Entity is not a camera")]
    [InlineData("c=CreateCube() : z#=GetCameraZoom(c)", "Entity is not a camera")]
    [InlineData("c=CreateCamera() : FreeEntity c : z#=GetCameraZoom(c)", "Entity does not exist")]
    [InlineData("l=CreateLight() : CameraViewport l,0,0,1,1", "Entity is not a camera")]
    [InlineData("p=CreatePivot() : CameraProject p,1,2,3", "Entity is not a camera")]
    [InlineData("c=CreateCamera() : LightColor c,1,2,3", "Entity is not a light")]
    [InlineData("c=CreateCube() : LightRange c,10", "Entity is not a light")]
    [InlineData("p=CreatePivot() : LightConeAngles p,1,2", "Entity is not a light")]
    [InlineData("c=CreateCamera() : FreeEntity c : CameraClsMode c,0,0", "Entity does not exist")]
    [InlineData("l=CreateLight() : Graphics3D 160,120,0,2 : LightColor l,1,2,3", "Entity does not exist")]
    public void A_camera_or_light_command_on_the_wrong_entity_is_an_error(string source, string message) =>
        Assert.Equal(message, GraphicsRun.Fails("Graphics3D 160,120,0,2\n" + source).BlitzMessage);

    [Theory]
    [InlineData(0, "Directional")]
    [InlineData(1, "Directional")]
    [InlineData(2, "Point")]
    [InlineData(3, "Spot")]
    [InlineData(7, "Directional")]
    public void CreateLight_makes_the_kind_of_its_type(int type, string kind) =>
        Assert.Equal(kind + "\n", GraphicsRun.Run($"""
            Graphics3D 160,120,0,2
            Print ProbeLightKind(CreateLight({type}))
            """, null, typeof(CameraProbe)).Output);

    [Fact]
    public void CreateLight_with_no_type_is_directional_and_the_light_settings_reach_the_world() =>
        Assert.Equal("Directional 2 -0.5 1 20 12 24\nSpot 1 1 1 1000 0 180\n", GraphicsRun.Run("""
            Graphics3D 160,120,0,2
            l=CreateLight()
            LightColor l,510,-127.5,255
            LightRange l,20
            LightConeAngles l,12,24
            Print ProbeLight(l)
            s=CreateLight(3)
            LightConeAngles s,-10,400
            Print ProbeLight(s)
            """, null, typeof(CameraProbe)).Output);

    [Fact]
    public void The_camera_settings_reach_the_world() =>
        Assert.Equal("10,20,30,40 255,0,127.5 0 1 0.5 50 3 2 1 0,255,-255 5 60\n", GraphicsRun.Run("""
            Graphics3D 160,120,0,2
            c=CreateCamera()
            CameraViewport c,10,20,30,40
            CameraClsColor c,255,0,127.5
            CameraClsMode c,False,True
            CameraRange c,0.5,50
            CameraZoom c,3
            CameraProjMode c,2
            CameraFogMode c,1
            CameraFogColor c,0,255,-255
            CameraFogRange c,5,60
            Print ProbeCamera(c)
            """, null, typeof(CameraProbe)).Output);

    // ---------------------------------------------------------------- pictures (Bolt-only)

    /// <summary>The multicam shape: three cameras under one pivot, each with its own viewport and clear colour; the
    /// quarter no camera covers keeps the 2D Cls colour.</summary>
    [Fact]
    public void Three_viewports_each_clear_to_their_own_colour()
    {
        var lines = Lines(GraphicsRun.Run("""
            Graphics3D 160,120,0,2
            AmbientLight 255,255,255
            ClsColor 40,40,40 : Cls
            cube=CreateCube()
            pivot=CreatePivot()
            z_cam=CreateCamera(pivot) : CameraViewport z_cam,0,0,80,60 : PositionEntity z_cam,0,0,-5
            CameraClsColor z_cam,255,0,0
            y_cam=CreateCamera(pivot) : CameraViewport y_cam,80,0,80,60 : PositionEntity y_cam,0,5,0 : TurnEntity y_cam,90,0,0
            CameraClsColor y_cam,0,255,0
            x_cam=CreateCamera(pivot) : CameraViewport x_cam,0,60,80,60 : TurnEntity x_cam,0,-90,0 : PositionEntity x_cam,-5,0,0
            CameraClsColor x_cam,0,0,255
            RenderWorld
            LockBuffer
            Print Hex(ReadPixelFast(1,1))+" "+Hex(ReadPixelFast(81,1))+" "+Hex(ReadPixelFast(1,61))+" "+Hex(ReadPixelFast(120,90))
            Print Hex(ReadPixelFast(40,30))+" "+Hex(ReadPixelFast(120,30))+" "+Hex(ReadPixelFast(40,90))
            UnlockBuffer
            """).Output);
        Assert.Equal("FFFF0000 FF00FF00 FF0000FF FF282828", lines[0]);
        Assert.Equal("FFFFFFFF FFFFFFFF FFFFFFFF", lines[1]);
    }

    /// <summary>Review Focus 3, the case deferred from B1: a camera with CameraClsMode colour off keeps the 2D drawn
    /// before RenderWorld (and a CPU write not yet uploaded); with colour on it is cleared.</summary>
    [Fact]
    public void A_camera_that_does_not_clear_colour_keeps_the_2D_drawn_before_RenderWorld()
    {
        var lines = Lines(GraphicsRun.Run("""
            Graphics3D 160,120,0,2
            AmbientLight 255,255,255
            cam=CreateCamera()
            CameraClsColor cam,0,255,0
            CameraClsMode cam,False,True
            cube=CreateCube() : PositionEntity cube,0,0,4
            For pass=0 To 1
                ClsColor 255,0,0 : Cls
                Color 0,0,255 : Rect 2,2,10,10
                WritePixel 150,5,$FF123456
                RenderWorld
                LockBuffer
                Print Hex(ReadPixelFast(150,110))+" "+Hex(ReadPixelFast(5,5))+" "+Hex(ReadPixelFast(150,5))+" "+Hex(ReadPixelFast(80,60))
                UnlockBuffer
                CameraClsMode cam,True,True
            Next
            """).Output);
        Assert.Equal("FFFF0000 FF0000FF FF123456 FFFFFFFF", lines[0]);
        Assert.Equal("FF00FF00 FF00FF00 FF00FF00 FFFFFFFF", lines[1]);
    }

    /// <summary>CameraClsMode with depth off: the second render's farther cube is hidden by the depth the first render
    /// left; with depth on it is drawn.</summary>
    [Fact]
    public void A_camera_that_does_not_clear_depth_keeps_the_depth_of_the_last_render()
    {
        var lines = Lines(GraphicsRun.Run("""
            Graphics3D 160,120,0,2
            AmbientLight 255,255,255
            cam=CreateCamera()
            CameraClsMode cam,True,False
            cube=CreateCube() : PositionEntity cube,0,0,4
            RenderWorld
            PositionEntity cube,0,0,8
            RenderWorld
            a=ReadPixel(80,60)
            CameraClsMode cam,True,True
            RenderWorld
            b=ReadPixel(80,60)
            Print Hex(a)+" "+Hex(b)
            """).Output);
        Assert.Equal("FF000000 FFFFFFFF", lines[^1]);
    }

    /// <summary>Linear fog: a cube just past the fog's start is nearly its own colour, one beyond the fog's end is the fog
    /// colour; fog mode 0 (and any value but 1) draws without fog.</summary>
    [Fact]
    public void Fog_colours_near_and_far()
    {
        var lines = Lines(GraphicsRun.Run("""
            Graphics3D 160,120,0,2
            AmbientLight 255,255,255
            cam=CreateCamera()
            CameraFogMode cam,1
            CameraFogRange cam,1,10
            CameraFogColor cam,255,0,0
            cube=CreateCube()
            PositionEntity cube,0,0,2.5 : Say()
            PositionEntity cube,0,0,30 : Say()
            CameraFogColor cam,0,0,255 : Say()
            CameraFogMode cam,0 : Say()
            CameraFogMode cam,2 : Say()

            Function Say()
                RenderWorld
                Print Hex(ReadPixel(80,60))
            End Function
            """).Output);
        var near = Pixel(lines[0]);
        Assert.True(R(near) == 255 && G(near) > 220 && B(near) > 220, $"near: {lines[0]}");
        var far = Pixel(lines[1]);
        Assert.True(R(far) > 250 && G(far) < 5 && B(far) < 5, $"far, red fog: {lines[1]}");
        var blue = Pixel(lines[2]);
        Assert.True(B(blue) > 250 && G(blue) < 5 && R(blue) < 5, $"far, blue fog: {lines[2]}");
        Assert.Equal("FFFFFFFF", lines[3]);
        Assert.Equal("FFFFFFFF", lines[4]);
    }

    /// <summary>Nine directional lights: eight black ones, then a red one. In compatibility mode only the first 8 light
    /// the cube, so it stays black; without, the ninth lights it red.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Nine_lights_light_with_8_in_compatibility_mode_and_all_without(bool compatibility)
    {
        var (_, output) = GraphicsRun.RunWithOptions(o => o.Compatibility3D = compatibility, """
            Graphics3D 160,120,0,2
            AmbientLight 0,0,0
            cam=CreateCamera()
            cube=CreateCube() : PositionEntity cube,0,0,4
            For i=1 To 8
                l=CreateLight() : LightColor l,0,0,0
            Next
            l9=CreateLight() : LightColor l9,255,0,0
            RenderWorld
            Print Hex(ReadPixel(80,60))
            """);
        var p = Pixel(Lines(output)[^1]);
        if (compatibility) Assert.Equal(0xFF000000u, p);
        else Assert.True(R(p) > 240 && G(p) == 0 && B(p) == 0, $"ninth light: {p:X8}");
    }

    /// <summary>LightColor above 255 lights brighter than white; a negative colour darkens what the ambient light lit
    /// (the engine keeps float, unclamped colours, as Direct3D does).</summary>
    [Fact]
    public void An_over_bright_light_brightens()
    {
        var lines = Lines(GraphicsRun.Run("""
            Graphics3D 160,120,0,2
            AmbientLight 0,0,0
            cam=CreateCamera()
            cube=CreateCube() : PositionEntity cube,0,0,4 : EntityColor cube,100,100,100
            l=CreateLight()
            RenderWorld : Print Hex(ReadPixel(80,60))
            LightColor l,510,510,510
            RenderWorld : Print Hex(ReadPixel(80,60))
            """).Output);
        var white = Pixel(lines[0]);
        var bright = Pixel(lines[1]);
        Assert.True(G(white) is >= 95 and <= 105, $"white light: {lines[0]}");
        Assert.True(G(bright) is >= 190 and <= 210, $"light at 510: {lines[1]}");
    }

    [Fact]
    public void A_negative_light_darkens()
    {
        var lines = Lines(GraphicsRun.Run("""
            Graphics3D 160,120,0,2
            AmbientLight 255,255,255
            cam=CreateCamera()
            cube=CreateCube() : PositionEntity cube,0,0,4 : EntityColor cube,200,200,200
            RenderWorld : Print Hex(ReadPixel(80,60))
            l=CreateLight() : LightColor l,-127.5,-127.5,-127.5
            RenderWorld : Print Hex(ReadPixel(80,60))
            LightColor l,-510,0,0
            RenderWorld : Print Hex(ReadPixel(80,60))
            """).Output);
        var lit = Pixel(lines[0]);
        var dark = Pixel(lines[1]);
        var noRed = Pixel(lines[2]);
        Assert.True(G(lit) is >= 195 and <= 205, $"ambient only: {lines[0]}");
        Assert.True(G(dark) is >= 95 and <= 105, $"with the dark light: {lines[1]}");
        Assert.True(R(noRed) == 0 && G(noRed) >= 195, $"red taken away: {lines[2]}");
    }

    /// <summary>LightRange: a point light's light falls off as range / distance, so a short range lights less.</summary>
    [Fact]
    public void A_point_light_with_a_short_range_lights_less()
    {
        var lines = Lines(GraphicsRun.Run("""
            Graphics3D 160,120,0,2
            AmbientLight 0,0,0
            cam=CreateCamera()
            cube=CreateCube() : PositionEntity cube,0,0,4
            l=CreateLight(2)
            RenderWorld : Print Hex(ReadPixel(80,60))
            LightRange l,0.6
            RenderWorld : Print Hex(ReadPixel(80,60))
            """).Output);
        var far = Pixel(lines[0]);
        var near = Pixel(lines[1]);
        Assert.True(G(far) > 240, $"range 1000: {lines[0]}");
        Assert.True(G(near) is > 20 and < 120, $"range 0.6: {lines[1]}");
    }

    /// <summary>A spot light at the camera lights a wall: full light inside the inner cone, less between the inner and
    /// outer cone, none outside the outer cone (per-pixel lighting, so the cone's edge does not depend on vertices).
    /// The view is 90 degrees across 160 pixels: x = 80 + 80*tan(angle).</summary>
    [Fact]
    public void A_spot_light_lights_inside_its_cone_and_fades_to_its_edge()
    {
        var (_, output) = GraphicsRun.RunWithOptions(o => o.PixelLighting = true, """
            Graphics3D 160,120,0,2
            AmbientLight 0,0,0
            cam=CreateCamera()
            wall=CreateCube() : ScaleEntity wall,20,20,1 : PositionEntity wall,0,0,10
            s=CreateLight(3)
            LightConeAngles s,20,40
            LightRange s,9
            RenderWorld
            LockBuffer
            Print Hex(ReadPixelFast(87,60))+" "+Hex(ReadPixelFast(101,60))+" "+Hex(ReadPixelFast(126,60))
            UnlockBuffer
            """);
        var px = Lines(output)[^1].Split(' ').Select(Pixel).ToArray();
        Assert.True(G(px[0]) > 200, $"inside the inner cone (5 degrees): {output}");
        Assert.True(G(px[1]) > 0 && G(px[1]) < G(px[0]), $"between the cones (15 degrees): {output}");
        Assert.Equal(0xFF000000u, px[2]);   // outside the outer cone (30 degrees)
    }

    /// <summary>CameraRange, CameraZoom and CameraProjMode change the picture: a cube beyond far is not drawn; zoom 2
    /// makes it twice as wide; mode 0 draws nothing, not even the clear; orthographic draws it.</summary>
    [Fact]
    public void Range_zoom_and_projection_mode_change_the_picture()
    {
        var lines = Lines(GraphicsRun.Run("""
            Graphics3D 160,120,0,2
            AmbientLight 255,255,255
            cam=CreateCamera()
            CameraClsColor cam,0,0,255
            cube=CreateCube() : PositionEntity cube,0,0,9
            Say()
            CameraRange cam,1,5 : Say()
            CameraRange cam,1,1000
            CameraZoom cam,2 : Say()
            CameraZoom cam,1
            ClsColor 255,0,0 : Cls
            CameraProjMode cam,0 : Say()
            CameraProjMode cam,2 : CameraZoom cam,0.1 : Say()

            Function Say()
                RenderWorld
                LockBuffer
                w=0
                For x=0 To 159
                    If ReadPixelFast(x,60)=$FFFFFFFF Then w=w+1
                Next
                c=ReadPixelFast(1,1)
                UnlockBuffer
                Print w+" "+Hex(c)
            End Function
            """).Output);
        var widths = lines.Select(l => int.Parse(l.Split(' ')[0])).ToArray();
        Assert.True(widths[0] is >= 18 and <= 21, lines[0]);   // 2 units at distance 8: 160*2/16 = 20 at the front face
        Assert.Equal("0 FF0000FF", lines[1]);
        Assert.True(Math.Abs(widths[2] - 2 * widths[0]) <= 2, $"{lines[2]} against {lines[0]}");
        Assert.Equal("0 FFFF0000", lines[3]);
        Assert.True(widths[4] is >= 14 and <= 18, lines[4]);   // orthographic: 20 units across 160 pixels, the cube 2 wide
    }

    /// <summary>CameraViewport is in pixels of the back buffer, whatever 2D viewport or origin is set.</summary>
    [Fact]
    public void CameraViewport_is_in_back_buffer_pixels()
    {
        var lines = Lines(GraphicsRun.Run("""
            Graphics3D 160,120,0,2
            ClsColor 255,0,0 : Cls
            cam=CreateCamera()
            CameraClsColor cam,0,255,0
            Origin 30,30 : Viewport 50,50,20,20
            CameraViewport cam,10,20,30,40
            RenderWorld
            Origin 0,0 : Viewport 0,0,160,120
            LockBuffer
            Print Hex(ReadPixelFast(9,20))+" "+Hex(ReadPixelFast(10,20))+" "+Hex(ReadPixelFast(39,59))+" "+Hex(ReadPixelFast(40,59))+" "+Hex(ReadPixelFast(39,60))
            UnlockBuffer
            """).Output);
        Assert.Equal("FFFF0000 FF00FF00 FF00FF00 FFFF0000 FFFF0000", lines[^1]);
    }
}

/// <summary>Commands that let a test look at cameras and lights in the world layer.</summary>
public static class CameraProbe
{
    static string F(float v) => v.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture);
    static string V(System.Numerics.Vector3 v) => $"{F(v.X * 255)},{F(v.Y * 255)},{F(v.Z * 255)}";

    [BlitzCommand] public static string ProbeLightKind(BlitzRuntime runtime, int light) =>
        Blitz3DState.Of(runtime).Light(light).Kind.ToString();

    [BlitzCommand] public static string ProbeLight(BlitzRuntime runtime, int light)
    {
        var l = Blitz3DState.Of(runtime).Light(light);
        return $"{l.Kind} {F(l.Rgb.X)} {F(l.Rgb.Y)} {F(l.Rgb.Z)} {F(l.Range)} {F(l.InnerConeDegrees)} {F(l.OuterConeDegrees)}";
    }

    [BlitzCommand] public static string ProbeCamera(BlitzRuntime runtime, int camera)
    {
        var c = Blitz3DState.Of(runtime).Camera(camera);
        var vp = c.Viewport;
        return $"{vp.X},{vp.Y},{vp.Width},{vp.Height} {V(c.ClearRgb)} {(c.ClearColorEnabled ? 1 : 0)} {(c.ClearDepthEnabled ? 1 : 0)} " +
            $"{F(c.Near)} {F(c.Far)} {F(c.Zoom)} {(int)c.Projection} {(int)c.Fog} {V(c.FogRgb)} {F(c.FogNear)} {F(c.FogFar)}";
    }
}

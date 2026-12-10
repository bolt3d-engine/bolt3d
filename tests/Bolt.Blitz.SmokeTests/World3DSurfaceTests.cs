using System.Globalization;

namespace Bolt.Blitz.SmokeTests;

/// <summary>The surface commands of Milestone 5 (task S5, Bolt's own): TextureRole, TextureDistortion, TextureFresnel,
/// EntitySway and TextureCoords 2 and 3. Their range errors, the values they leave in the world layer (read by probes),
/// and what they do to the picture: a program renders, prints a grid of display pixels, changes one thing and renders
/// again, and the test compares the grids. Review Focus 2: role textures freed while on a surface or a brush draw on (as
/// any freed texture does), a cube map or an animated texture given a role, a distortion texture used as a RenderCamera
/// target, a copied entity's own sway. There is no real Blitz3D to compare with: the numbers are Bolt's own. Pictures
/// of whole scenes are in World3DEffectSceneTests (EffectScenes/*.bb).</summary>
[Collection(WindowCollection.Name)]
[Trait("Category", "Gpu")]
public sealed class World3DSurfaceTests
{
    /// <summary>Test-only commands: what the world layer keeps, and a RenderWorld at a chosen time (RenderWorld itself
    /// sets the world's clock from MilliSecs, the host's real clock).</summary>
    public static class SurfaceProbe
    {
        static string F(float v) => v.ToString("0.###", CultureInfo.InvariantCulture);

        /// <summary>"role source set distortion fresnel" of a texture: the role and coordinate source as numbers, the
        /// raw coordinate set, the distortion strength, and "facing,power" or "off".</summary>
        [BlitzCommand] public static string ProbeTexture(BlitzRuntime runtime, int texture)
        {
            var t = Blitz3DState.Of(runtime).Texture(texture);
            var fresnel = t.Fresnel is { } f ? $"{F(f.Facing)},{F(f.Power)}" : "off";
            return $"{(int)t.Role} {(int)t.CoordSource} {t.CoordSet} {F(t.Distortion)} {fresnel}";
        }

        /// <summary>"amount speed" of a model's sway.</summary>
        [BlitzCommand] public static string ProbeSway(BlitzRuntime runtime, int entity)
        {
            var sway = Blitz3DState.Of(runtime).Model(entity).Sway;
            return $"{F(sway.Amount)} {F(sway.Speed)}";
        }

        /// <summary>RenderWorld with the world's clock at <paramref name="seconds"/> instead of MilliSecs: the steps of
        /// <see cref="World3DCommands.RenderWorld"/> (flush 2D drawing, sync texture buffers, set the clock, render),
        /// without its triangle count and audio. Keep the two in step if RenderWorld changes.</summary>
        [BlitzCommand] public static void ProbeRenderWorldAt(BlitzRuntime runtime, float seconds)
        {
            var world = Blitz3DState.Of(runtime).World;
            var graphics = runtime.Graphics;
            graphics.FlushDrawing();
            TextureBuffers.Of(runtime).Sync();
            world.Time = seconds;
            world.Render(graphics.DrawInto(graphics.Back));
        }
    }

    /// <summary>Grid$(): the display's pixels at x 90..230, y 50..190 every 10 pixels, as $RRGGBB, one line per call;
    /// Flat(r,g,b): a 16x16 texture of one colour; Quarters(): a 64x64 texture of four coloured quarters.</summary>
    const string Functions = """

        Function Grid$()
            g$=""
            For y=50 To 190 Step 10
                For x=90 To 230 Step 10
                    g$=g$+Hex(ReadPixel(x,y) And $FFFFFF)+" "
                Next
            Next
            Return g$
        End Function

        Function Flat(r,g,b)
            t=CreateTexture(16,16)
            SetBuffer TextureBuffer(t) : ClsColor r,g,b : Cls : SetBuffer BackBuffer()
            Return t
        End Function

        Function Quarters()
            t=CreateTexture(64,64)
            SetBuffer TextureBuffer(t)
            Color 220,40,40 : Rect 0,0,32,32
            Color 40,200,60 : Rect 32,0,32,32
            Color 50,60,220 : Rect 0,32,32,32
            Color 240,240,240 : Rect 32,32,32,32
            SetBuffer BackBuffer()
            Return t
        End Function

        """;

    /// <summary>A camera at the origin clearing to black, a point light in front of a cube at (0,0,3) whose front face
    /// covers (80,40)-(240,200) of the 320x240 display, and dim ambient light.</summary>
    const string CubeScene = """
        Graphics3D 320,240,0,2
        AmbientLight 30,30,30
        cam=CreateCamera()
        CameraClsColor cam,0,0,0
        light=CreateLight(2) : PositionEntity light,1.2,0.8,1.2 : LightRange light,4
        cube=CreateCube() : PositionEntity cube,0,0,3

        """;

    static string Run(string program) => GraphicsRun.Run(program + Functions, null, typeof(SurfaceProbe)).Output;

    static string[] Lines(string output) => output.TrimEnd('\n').Split('\n');

    /// <summary>The grids a program printed, in order.</summary>
    static int[][] Grids(string output) =>
        Lines(output).Select(l => l.Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Select(h => int.Parse(h, NumberStyles.HexNumber, CultureInfo.InvariantCulture)).ToArray()).ToArray();

    static int Channel(int rgb, int shift) => (rgb >> shift) & 0xFF;

    /// <summary>How many points of two grids differ by more than <paramref name="tolerance"/> in a channel.</summary>
    static int Differ(int[] a, int[] b, int tolerance = 2)
    {
        Assert.Equal(a.Length, b.Length);
        var count = 0;
        for (var i = 0; i < a.Length; i++)
            if (new[] { 0, 8, 16 }.Any(s => Math.Abs(Channel(a[i], s) - Channel(b[i], s)) > tolerance)) count++;
        return count;
    }

    static void Same(int[] a, int[] b, string what, int tolerance = 2) => Assert.True(Differ(a, b, tolerance) == 0, $"{what}: {Differ(a, b, tolerance)} points differ");

    static void NotSame(int[] a, int[] b, string what, int atLeast = 20) => Assert.True(Differ(a, b, 8) >= atLeast, $"{what}: only {Differ(a, b, 8)} points differ");

    // ----- errors -----

    [Theory]
    [InlineData("TextureRole t,4", "TextureRole must be 0 to 3")]
    [InlineData("TextureRole t,-1", "TextureRole must be 0 to 3")]
    [InlineData("TextureRole t,2147483647", "TextureRole must be 0 to 3")]
    [InlineData("TextureDistortion t,Sqr(-1)", "TextureDistortion: amount must be a number")]
    [InlineData("TextureDistortion t,1/z", "TextureDistortion: amount must be a number")]
    [InlineData("TextureDistortion t,-1/z", "TextureDistortion: amount must be a number")]
    [InlineData("TextureFresnel t,Sqr(-1),2", "TextureFresnel: facing and power must be numbers")]
    [InlineData("TextureFresnel t,0.5,Sqr(-1)", "TextureFresnel: facing and power must be numbers")]
    [InlineData("TextureFresnel t,0.5,1/z", "TextureFresnel: facing and power must be numbers")]
    [InlineData("TextureFresnel t,0.5,-1/z", "TextureFresnel: facing and power must be numbers")]
    [InlineData("EntitySway c,Sqr(-1),1", "EntitySway: amount and speed must be numbers")]
    [InlineData("EntitySway c,0.1,Sqr(-1)", "EntitySway: amount and speed must be numbers")]
    [InlineData("EntitySway c,1/z,1", "EntitySway: amount and speed must be numbers")]
    [InlineData("EntitySway c,0.1,-1/z", "EntitySway: amount and speed must be numbers")]
    [InlineData("EntitySway c,1000001,1", "EntitySway: amount and speed must be between -1000000 and 1000000")]
    [InlineData("EntitySway c,0.1,-2000000", "EntitySway: amount and speed must be between -1000000 and 1000000")]
    [InlineData("EntitySway c,1000000.0*1000000.0*1000000.0,1", "EntitySway: amount and speed must be between -1000000 and 1000000")]
    [InlineData("EntitySway CreateCamera(),0.1,1", "Entity is not a model")]
    [InlineData("EntitySway CreateLight(),0.1,1", "Entity is not a model")]
    [InlineData("EntitySway CreatePivot(),0.1,1", "Entity is not a model")]
    [InlineData("FreeEntity c : EntitySway c,0.1,1", "Entity does not exist")]
    [InlineData("FreeTexture t : TextureRole t,1", "Texture does not exist")]
    [InlineData("FreeTexture t : TextureCoords t,2", "Texture does not exist")]
    public void Bad_arguments_are_runtime_errors(string command, string message)
    {
        var source = $"Graphics3D 160,120,0,2 : z#=0 : t=CreateTexture(4,4) : c=CreateCube()\n{command}";
        Assert.Equal(message, GraphicsRun.Fails(source).BlitzMessage);
        var release = Assert.Throws<BlitzRuntimeException>(() => GraphicsRun.RunWithOptions(o => o.Debug = false, source));
        Assert.Equal(message, release.BlitzMessage);
    }

    // ----- what the commands keep -----

    /// <summary>Every handle shares the settings, the frames of an animated texture share one role, fresnel's facing
    /// is clamped (an infinite facing too) and a power of 0 or less switches it off, a cube map keeps the role it is given.</summary>
    [Fact]
    public void The_texture_settings_are_kept_and_shared_by_every_handle() =>
        Assert.Equal("""
            0 0 0 0.02 off
            3 0 0 -0.25 1,2
            3 0 0 -0.25 1,2
            3 0 0 -0.25 0,0.5
            3 0 0 -0.25 off
            3 0 0 -0.25 0.3,7
            3 0 0 -0.25 off
            3 0 0 -0.25 1,2
            3 0 0 -0.25 0,2
            3 0 0 0 0.3,7
            0 0 0 0 0.3,7
            1
            2

            """.ReplaceLineEndings("\n"), Run("""
            Graphics3D 160,120,0,2
            t=CreateTexture(8,8,0,3)
            Print ProbeTexture(t)
            TextureRole t,3 : TextureDistortion t,-0.25 : TextureFresnel t,1.5,2
            Print ProbeTexture(t)
            b=CreateBrush() : BrushTexture b,t,2 : g=GetBrushTexture(b)
            Print ProbeTexture(g)
            TextureFresnel g,-0.5,0.5 : Print ProbeTexture(t)
            TextureFresnel t,0.3,0 : Print ProbeTexture(t)
            TextureFresnel t,0.3,7 : Print ProbeTexture(t)
            TextureFresnel t,0.3,-2 : Print ProbeTexture(t)
            z#=0 : TextureFresnel t,1/z,2 : Print ProbeTexture(t)
            TextureFresnel t,-1/z,2 : Print ProbeTexture(t)
            TextureFresnel t,0.3,7 : TextureDistortion t,0 : Print ProbeTexture(t)
            TextureRole t,0 : Print ProbeTexture(t)
            c=CreateTexture(16,16,128) : TextureRole c,1 : Print Left(ProbeTexture(c),1)
            TextureRole c,2 : Print Left(ProbeTexture(c),1)
            """));

    /// <summary>Two LoadTexture calls of the same file share the pixels but not the role (a texture's own setting, as
    /// TextureBlend is).</summary>
    [Fact]
    public void Two_loads_of_one_file_share_pixels_but_not_the_role()
    {
        var dir = Path.Combine(Path.GetTempPath(), "bolt-s5-surfaces");
        Directory.CreateDirectory(dir);
        var file = Path.Combine(dir, "one.bmp");
        var data = new byte[58];
        data[0] = (byte)'B'; data[1] = (byte)'M';
        BitConverter.TryWriteBytes(data.AsSpan(2, 4), data.Length); BitConverter.TryWriteBytes(data.AsSpan(10, 4), 54);
        BitConverter.TryWriteBytes(data.AsSpan(14, 4), 40); BitConverter.TryWriteBytes(data.AsSpan(18, 4), 1);
        BitConverter.TryWriteBytes(data.AsSpan(22, 4), 1); data[26] = 1; data[28] = 24;
        data[54] = 0x30; data[55] = 0x20; data[56] = 0x10;
        File.WriteAllBytes(file, data);
        Assert.Equal("1 0\nFFAABBCC FFAABBCC\n", Run($"""
            Graphics3D 160,120,0,2
            a=LoadTexture("{file}") : b=LoadTexture("{file}")
            TextureRole a,1
            Print Left(ProbeTexture(a),1)+" "+Left(ProbeTexture(b),1)
            WritePixel 0,0,$FFAABBCC,TextureBuffer(a)
            Print Hex(ReadPixel(0,0,TextureBuffer(a)))+" "+Hex(ReadPixel(0,0,TextureBuffer(b)))
            """));
    }

    /// <summary>TextureCoords 2 and 3 select the screen and the world from above; every other number is kept as
    /// given and draws with the set its lowest bit picks, as before (source 0 or 1).</summary>
    [Fact]
    public void TextureCoords_2_and_3_select_the_new_sources_and_other_numbers_keep_Blitz3Ds_reading()
    {
        var output = Run("""
            Graphics3D 160,120,0,2
            t=CreateTexture(8,8)
            For v=-1 To 6
                TextureCoords t,v
                p$=ProbeTexture(t)
                Print v+": "+Mid(p$,3,Instr(p$," ",Instr(p$," ",3)+1)-3)
            Next
            TextureCoords t,$10002 : p$=ProbeTexture(t) : Print Mid(p$,3,7)
            """);
        Assert.Equal("""
            -1: 1 -1
            0: 0 0
            1: 1 1
            2: 2 2
            3: 3 3
            4: 0 4
            5: 1 5
            6: 0 6
            0 65538

            """.ReplaceLineEndings("\n"), output);
    }

    [Fact]
    public void EntitySway_is_kept_in_the_entity_and_a_copy_has_its_own() =>
        Assert.Equal("""
            0 0
            0.25 1.5
            0.25 1.5
            0.25 1.5 -0.5 3
            -1000000 1000000
            0.3 2

            """.ReplaceLineEndings("\n"), Run("""
            Graphics3D 160,120,0,2
            c=CreateCube()
            Print ProbeSway(c)
            EntitySway c,0.25,1.5 : Print ProbeSway(c)
            d=CopyEntity(c) : Print ProbeSway(d)
            EntitySway d,-0.5,3 : Print ProbeSway(c)+" "+ProbeSway(d)
            EntitySway c,-1000000,1000000 : Print ProbeSway(c)
            s=CreateSprite() : EntitySway s,0.3,2 : Print ProbeSway(s)
            """));

    // ----- pictures -----

    /// <summary>A normal map bends the lighting (the surface is lit per pixel even with LightingMode 0), a flat one
    /// (128,128,255) changes nothing against per-pixel lighting, and the same texture as a colour layer looks
    /// different again.</summary>
    [Fact]
    public void A_normal_map_bends_the_lighting_and_a_flat_one_changes_nothing()
    {
        var g = Grids(Run(CubeScene + """
            LightingMode 1
            RenderWorld : Print Grid()
            n=Flat(128,128,255) : TextureRole n,1 : EntityTexture cube,n
            RenderWorld : Print Grid()
            b=Flat(240,128,180) : TextureRole b,1 : EntityTexture cube,b
            RenderWorld : Print Grid()
            LightingMode 0
            RenderWorld : Print Grid()
            TextureRole b,0
            RenderWorld : Print Grid()
            """));
        Same(g[0], g[1], "flat normal map");
        NotSame(g[0], g[2], "bent normal map");
        Same(g[2], g[3], "normal map under LightingMode 0");
        NotSame(g[2], g[4], "the same texture as colour");
    }

    /// <summary>A specular map scales the shininess by its red channel: full red is the shininess as set, black none;
    /// with shininess 0 it does nothing. The light sits at the camera, so the highlight is in the middle of the dark grey face.</summary>
    [Fact]
    public void A_specular_map_scales_the_shininess_by_its_red_channel()
    {
        var g = Grids(Run(CubeScene + """
            LightingMode 1
            PositionEntity light,0,0,0
            EntityShininess cube,1 : EntityColor cube,60,60,60
            RenderWorld : Print Grid()
            s=Flat(255,0,0) : TextureRole s,2 : EntityTexture cube,s
            RenderWorld : Print Grid()
            s0=Flat(0,255,255) : TextureRole s0,2 : EntityTexture cube,s0
            RenderWorld : Print Grid()
            FreeEntity cube : cube=CreateCube() : PositionEntity cube,0,0,3 : EntityColor cube,60,60,60
            RenderWorld : Print Grid()
            EntityTexture cube,s
            RenderWorld : Print Grid()
            """));
        Same(g[0], g[1], "full red");
        NotSame(g[0], g[2], "black red channel", atLeast: 5);
        Same(g[2], g[3], "no red: as shininess 0");
        Same(g[3], g[4], "a specular map on shininess 0");
    }

    static string DebugLogOf(string source, bool debug)
    {
        var log = new StringWriter { NewLine = "\n" };
        var previous = Console.Error;
        GraphicsRun.OnGpu(() => Console.SetError(log));
        try
        {
            Assert.Equal("done\n", GraphicsRun.RunWithOptions(o => o.Debug = debug, source).Output);
        }
        finally
        {
            GraphicsRun.OnGpu(() => Console.SetError(previous));
        }
        return log.ToString();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_specular_map_on_a_surface_without_shininess_warns_once_in_debug_mode(bool debug)
    {
        var log = DebugLogOf(CubeScene + """
            s=CreateTexture(8,8) : TextureRole s,2 : EntityTexture cube,s
            RenderWorld : RenderWorld
            c2=CopyEntity(cube) : RenderWorld
            Print "done"
            """, debug);
        const string warning = "A specular map has no effect on a surface with shininess 0: give the surface some shininess";
        Assert.Equal(debug ? 1 : 0, log.Split('\n').Count(l => l.Contains(warning, StringComparison.Ordinal)));
    }

    /// <summary>The owner's rule for commands kept but doing nothing: EntitySway on a sprite, plane or terrain and a
    /// role other than colour on a cube map warn once per command in debug mode, never in release; on a mesh, and role 0
    /// on a cube map, nothing is written.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void EntitySway_on_a_sprite_plane_or_terrain_and_TextureRole_on_a_cube_map_warn_once_in_debug_mode(bool debug)
    {
        var log = DebugLogOf("""
            Graphics3D 160,120,0,2
            m=CreateCube() : EntitySway m,0.2,1
            c=CreateTexture(16,16,128) : TextureRole c,0
            t=CreateTexture(16,16) : TextureRole t,1
            EntitySway CreateSprite(),0.2,1
            EntitySway CreatePlane(),0.2,1
            EntitySway CreateTerrain(16),0.2,1
            TextureRole c,1 : TextureRole c,3
            Print "done"
            """, debug);
        var lines = log.Split('\n', StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal(debug ? 1 : 0, lines.Count(l => l.Contains("EntitySway has no effect on a sprite, plane, terrain or BSP level", StringComparison.Ordinal)));
        Assert.Equal(debug ? 1 : 0, lines.Count(l => l.Contains("TextureRole has no effect on a cube map", StringComparison.Ordinal)));
        Assert.Equal(debug ? 2 : 0, lines.Length);
    }

    /// <summary>The text of the sway limit follows the engine's limit.</summary>
    [Fact]
    public void The_sway_limit_in_the_error_text_is_the_engines() =>
        Assert.Equal($"EntitySway: amount and speed must be between {-Material.MaxSway:0} and {Material.MaxSway:0}",
            GraphicsRun.Fails($"Graphics3D 160,120,0,2 : EntitySway CreateCube(),{Material.MaxSway * 2:0},1").BlitzMessage);

    /// <summary>Review Focus 2: a normal map, specular map or distortion texture freed while on a surface, or on a brush
    /// that is then freed, draws on as before, as a freed colour texture does.</summary>
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void A_role_texture_freed_while_on_a_surface_or_a_brush_draws_on(int role)
    {
        var (setup, make, layer, brush) = role switch
        {
            1 => ("LightingMode 1", "Flat(240,128,180)", 0, ""),
            2 => ("LightingMode 1 : EntityShininess cube,1 : EntityColor cube,60,60,60 : PositionEntity light,0,0,0", "Flat(40,0,0)", 0,
                " : BrushShininess br,1 : BrushColor br,60,60,60"),
            _ => ("q=Quarters() : TextureCoords q,2 : EntityTexture cube,q,0,0 : EntityFX cube,1", "Flat(230,40,128)", 1,
                " : BrushTexture br,q,0,0 : BrushFX br,1"),
        };
        var g = Grids(Run(CubeScene + $"""
            {setup}
            RenderWorld : Print Grid()
            t={make} : TextureRole t,{role} : TextureDistortion t,0.1
            EntityTexture cube,t,0,{layer}
            RenderWorld : Print Grid()
            FreeTexture t
            RenderWorld : Print Grid()
            u={make} : TextureRole u,{role} : TextureDistortion u,0.1
            br=CreateBrush(){brush} : BrushTexture br,u,0,{layer}
            FreeTexture u
            PaintEntity cube,br
            FreeBrush br
            RenderWorld : Print Grid()
            """));
        NotSame(g[0], g[1], "the role texture", atLeast: 5);
        Same(g[1], g[2], "freed on the surface");
        Same(g[1], g[3], "freed on a freed brush");
    }

    /// <summary>A cube map always adds colour: given a role, it draws as it did.</summary>
    [Fact]
    public void A_cube_map_with_a_role_draws_as_a_colour_layer()
    {
        var g = Grids(Run(CubeScene + """
            EntityFX cube,1
            c=CreateTexture(16,16,1+128)
            For f=0 To 5
                SetCubeFace c,f
                SetBuffer TextureBuffer(c) : ClsColor f*40,255-f*40,100 : Cls
            Next
            SetBuffer BackBuffer()
            EntityTexture cube,c
            RenderWorld : Print Grid()
            For r=1 To 3
                TextureRole c,r
                RenderWorld : Print Grid()
            Next
            """));
        for (var r = 1; r <= 3; r++)
            Same(g[0], g[r], $"cube map with role {r}");
    }

    /// <summary>A distortion texture can be a RenderCamera target: its buffer reads the picture, and it then distorts.</summary>
    [Fact]
    public void A_distortion_texture_can_be_rendered_into_and_then_distorts()
    {
        var output = Run(CubeScene + """
            q=Quarters() : TextureCoords q,2 : EntityTexture cube,q,0,0 : EntityFX cube,1
            RenderWorld : Print Grid()
            helper=CreateCamera() : HideEntity helper : CameraViewport helper,0,0,64,64 : CameraClsColor helper,230,40,128
            PositionEntity helper,0,0,-50
            d=CreateTexture(64,64) : TextureRole d,3 : TextureDistortion d,0.1
            RenderCamera helper,d
            Print Hex(ReadPixel(2,2,TextureBuffer(d)))
            EntityTexture cube,d,0,1
            RenderWorld : Print Grid()
            """);
        var lines = Lines(output);
        Assert.Equal("FFE62880", lines[1]);
        var g = Grids(lines[0] + "\n" + lines[2]);
        NotSame(g[0], g[1], "the rendered distortion", atLeast: 5);
    }

    /// <summary>TextureCoords 2: a camera rendered into a texture with the same view, shown on a tilted box placed by
    /// the screen, lines up with the direct view (the texture is larger than the picture after power-of-two rounding,
    /// so ScaleTexture takes the part the camera drew: every lookup still lands on a texel's centre); with its vertex
    /// coordinates the box shows the picture squeezed.</summary>
    [Fact]
    public void A_screen_placed_picture_from_the_same_view_lines_up_with_the_direct_view()
    {
        var output = Run("""
            Graphics3D 320,240,0,2
            light=CreateLight() : RotateEntity light,45,30,0
            cam=CreateCamera() : CameraClsColor cam,20,20,60
            box=CreateCube() : PositionEntity box,-1,0,5 : TurnEntity box,20,30,0 : EntityColor box,220,40,40
            ball=CreateSphere(16) : PositionEntity ball,1.5,0.5,6 : EntityColor ball,40,200,60
            RenderWorld : Print Grid()
            helper=CreateCamera() : HideEntity helper : CameraViewport helper,0,0,320,240 : CameraClsColor helper,20,20,60
            tex=CreateTexture(320,240) : ScaleTexture tex,TextureWidth(tex)/320.0,TextureHeight(tex)/240.0
            TextureCoords tex,2
            glass=CreateCube() : ScaleEntity glass,2,1.5,0.01 : PositionEntity glass,0,0,3 : TurnEntity glass,25,-20,0
            EntityTexture glass,tex : EntityFX glass,1
            RenderCamera helper,tex
            RenderWorld : Print Grid()
            TextureCoords tex,0
            RenderWorld : Print Grid()
            """);
        var g = Grids(output);
        Same(g[0], g[1], "screen-placed picture", tolerance: 1);
        NotSame(g[0], g[2], "the picture by vertex coordinates");
    }

    /// <summary>TextureCoords 2, pixel for pixel: on a 256x256 display, a 256x256 texture rendered by RenderCamera from
    /// the main camera's view and shown full-bright and white on a tilted box placed by the screen equals the direct
    /// view at every pixel, exactly.</summary>
    [Fact]
    public void A_screen_placed_picture_of_the_whole_display_equals_the_direct_view_at_every_pixel()
    {
        var output = GraphicsRun.Run("""
            Graphics3D 256,256,0,2
            light=CreateLight() : RotateEntity light,45,30,0
            cam=CreateCamera() : CameraClsColor cam,20,20,60
            box=CreateCube() : PositionEntity box,-1,0,5 : TurnEntity box,20,30,0 : EntityColor box,220,40,40
            ball=CreateSphere(16) : PositionEntity ball,1.5,0.5,6 : EntityColor ball,40,200,60
            RenderWorld
            Dim direct(255,255)
            For y=0 To 255 : For x=0 To 255 : direct(x,y)=ReadPixel(x,y) : Next : Next
            helper=CreateCamera() : HideEntity helper : CameraViewport helper,0,0,256,256 : CameraClsColor helper,20,20,60
            tex=CreateTexture(256,256) : TextureCoords tex,2
            glass=CreateCube() : ScaleEntity glass,2,1.5,0.01 : PositionEntity glass,0,0,3 : TurnEntity glass,25,-20,0
            EntityTexture glass,tex : EntityFX glass,1
            RenderCamera helper,tex
            RenderWorld
            differ=0 : covered=0
            For y=0 To 255 : For x=0 To 255
                If ReadPixel(x,y)<>direct(x,y) Then differ=differ+1
            Next : Next
            TextureCoords tex,0 : RenderWorld
            For y=0 To 255 : For x=0 To 255
                If ReadPixel(x,y)<>direct(x,y) Then covered=covered+1
            Next : Next
            Print differ+" "+(covered>2000)
            """).Output;
        Assert.Equal("0 1\n", output);
    }

    /// <summary>The scene texture (SceneTexture()) placed by the screen (TextureCoords 2) on a tilted box is invisible
    /// against what is behind it, exactly, at every pixel of a 256x256 display; a distortion layer beside it shifts the
    /// picture behind; ScaleTexture and TextureRole work on it as on any texture (role 0 back to colour).</summary>
    [Fact]
    public void The_scene_texture_placed_by_the_screen_is_invisible_and_a_distortion_layer_shifts_it()
    {
        var output = Run("""
            Graphics3D 256,256,0,2
            light=CreateLight() : RotateEntity light,45,30,0
            cam=CreateCamera() : CameraClsColor cam,20,20,60
            box=CreateCube() : PositionEntity box,-1,0,5 : TurnEntity box,20,30,0 : EntityColor box,220,40,40
            ball=CreateSphere(16) : PositionEntity ball,1.5,0.5,6 : EntityColor ball,40,200,60
            RenderWorld
            Dim direct(255,255)
            For y=0 To 255 : For x=0 To 255 : direct(x,y)=ReadPixel(x,y) : Next : Next
            st=SceneTexture() : TextureCoords st,2
            Print ProbeTexture(st)
            glass=CreateCube() : ScaleEntity glass,2,1.5,0.01 : PositionEntity glass,0,0,3 : TurnEntity glass,25,-20,0
            EntityTexture glass,st : EntityFX glass,1
            RenderWorld : Print Differ()
            d=Flat(230,40,128) : TextureRole d,3 : TextureDistortion d,0.05 : EntityTexture glass,d,0,1
            RenderWorld : Print Differ()>500
            TextureDistortion d,0 : RenderWorld : Print Differ()
            ScaleTexture st,2,2 : RenderWorld : Print Differ()>500
            ScaleTexture st,1,1 : TextureRole st,1 : TextureRole st,0 : RenderWorld : Print Differ()

            Function Differ()
                n=0
                For y=0 To 255 : For x=0 To 255
                    If ReadPixel(x,y)<>direct(x,y) Then n=n+1
                Next : Next
                Return n
            End Function
            """);
        Assert.Equal("0 2 2 0.02 off\n0\n1\n0\n1\n0\n", output);
    }

    /// <summary>The scene texture clamps at the picture's edge: a distortion layer that shifts the lookup past the right
    /// edge reads the picture's right edge (red), not the other side (green).</summary>
    [Fact]
    public void The_scene_texture_clamps_where_a_distortion_layer_shifts_past_the_edge() =>
        Assert.Equal("FFFF0000 FFFF0000 FF00FF00\n", Run("""
            Graphics3D 256,256,0,2
            cam=CreateCamera()
            leftwall=CreateCube() : ScaleEntity leftwall,5,10,1 : PositionEntity leftwall,-5,0,10 : EntityFX leftwall,1 : EntityColor leftwall,0,255,0
            rightwall=CreateCube() : ScaleEntity rightwall,5,10,1 : PositionEntity rightwall,5,0,10 : EntityFX rightwall,1 : EntityColor rightwall,255,0,0
            st=SceneTexture() : TextureCoords st,2
            glass=CreateCube() : ScaleEntity glass,3,3,0.01 : PositionEntity glass,0,0,1.5 : EntityFX glass,1
            EntityTexture glass,st,0,0
            d=Flat(255,128,128) : TextureRole d,3 : TextureDistortion d,0.3 : EntityTexture glass,d,0,1
            RenderWorld
            Print Hex(ReadPixel(250,128))+" "+Hex(ReadPixel(100,128))+" "+Hex(ReadPixel(10,128))
            """));

    /// <summary>A surface that samples a RenderCamera target through a role layer (a normal map alone, or a distortion
    /// layer after a colour layer) is left out of the render into that texture, as one showing it as colour is: a draw
    /// cannot sample what it draws into.</summary>
    [Theory]
    [InlineData("TextureRole d,1 : EntityTexture cube,d,0,0")]
    [InlineData("TextureRole d,3 : q=Quarters() : TextureCoords q,2 : EntityTexture cube,q,0,0 : EntityTexture cube,d,0,1")]
    [InlineData("TextureRole d,2 : EntityShininess cube,1 : EntityTexture cube,d,0,3")]
    [InlineData("EntityTexture cube,d,0,0")]
    public void A_surface_sampling_the_target_through_a_role_layer_is_left_out_of_the_render_into_it(string texturing)
    {
        var output = Run(CubeScene + $"""
            EntityFX cube,1
            helper=CreateCamera() : HideEntity helper : CameraViewport helper,0,0,64,64 : CameraClsColor helper,0,0,160
            d=CreateTexture(64,64)
            {texturing}
            RenderCamera helper,d
            Print Hex(ReadPixel(32,32,TextureBuffer(d)))
            HideEntity cube
            other=CreateCube() : PositionEntity other,0,0,3 : EntityFX other,1 : EntityColor other,255,255,0
            RenderCamera helper,d
            Print Hex(ReadPixel(32,32,TextureBuffer(d)))
            """);
        Assert.Equal("FF0000A0\nFFFFFF00\n", output);
    }

    /// <summary>A distortion layer shifts the screen-placed layer of its surface: a flat (128,128) texture or strength 0
    /// shifts nothing; a negative strength shifts the other way.</summary>
    [Fact]
    public void A_distortion_layer_shifts_the_screen_placed_layer_and_a_flat_one_shifts_nothing()
    {
        var g = Grids(Run(CubeScene + """
            q=Quarters() : TextureCoords q,2 : EntityTexture cube,q,0,0 : EntityFX cube,1
            RenderWorld : Print Grid()
            flat=Flat(128,128,255) : TextureRole flat,3 : TextureDistortion flat,0.5 : EntityTexture cube,flat,0,1
            RenderWorld : Print Grid()
            d=Flat(230,40,128) : TextureRole d,3 : TextureDistortion d,0 : EntityTexture cube,d,0,1
            RenderWorld : Print Grid()
            TextureDistortion d,0.1
            RenderWorld : Print Grid()
            TextureDistortion d,-0.1
            RenderWorld : Print Grid()
            """));
        Same(g[0], g[1], "flat distortion");
        Same(g[0], g[2], "strength 0");
        NotSame(g[0], g[3], "strength 0.1", atLeast: 5);
        NotSame(g[3], g[4], "strength -0.1", atLeast: 5);
    }

    /// <summary>TextureFresnel: facing 1 is the layer at full strength (as off); facing 0 face-on leaves the layer out
    /// in the middle of a face seen straight on; power 0 or less is off; facing above 1 is clamped to 1.</summary>
    [Fact]
    public void TextureFresnel_follows_the_viewing_angle_and_power_0_is_off()
    {
        var g = Grids(Run(CubeScene + """
            EntityFX cube,1
            t=Flat(40,40,200) : EntityTexture cube,t
            RenderWorld : Print Grid()
            TextureFresnel t,1,3 : RenderWorld : Print Grid()
            TextureFresnel t,0,4 : RenderWorld : Print Grid()
            TextureFresnel t,0.3,0 : RenderWorld : Print Grid()
            TextureFresnel t,5,2 : RenderWorld : Print Grid()
            Print Hex(ReadPixel(160,120) And $FFFFFF)
            TextureFresnel t,0,4 : RenderWorld
            Print Hex(ReadPixel(160,120) And $FFFFFF)
            """));
        Same(g[0], g[1], "facing 1");
        NotSame(g[0], g[2], "facing 0");
        Same(g[0], g[3], "power 0");
        Same(g[0], g[4], "facing 5");
        Assert.Equal(0x2828C8, g[5][0]);
        Assert.True(Channel(g[6][0], 16) > 240 && Channel(g[6][0], 8) > 240, $"face-on with facing 0: {g[6][0]:X6}");
    }

    /// <summary>EntitySway: at time 0 a model at the world's origin is as modelled; later its top has moved and its
    /// base has not; amount 0 stops it. The clock is set by a test probe, since RenderWorld's is the host's.</summary>
    [Fact]
    public void A_swaying_model_moves_with_the_worlds_time_and_amount_0_stops_it()
    {
        var g = Grids(Run("""
            Graphics3D 320,240,0,2
            cam=CreateCamera() : CameraClsColor cam,0,0,0 : PositionEntity cam,0,0,-4
            plant=CreateCube() : ScaleEntity plant,0.3,1.2,0.3 : PositionEntity plant,0,-1.2,0 : EntityFX plant,1
            ProbeRenderWorldAt 0 : Print Grid()
            EntitySway plant,0.4,1.5
            ProbeRenderWorldAt 0 : Print Grid()
            ProbeRenderWorldAt 1 : Print Grid()
            EntitySway plant,0,1.5
            ProbeRenderWorldAt 1 : Print Grid()
            """));
        Same(g[0], g[1], "time 0");
        NotSame(g[0], g[2], "time 1", atLeast: 5);
        Same(g[0], g[3], "amount 0");
    }

    /// <summary>A copy has its own sway: swaying the copy leaves the original as modelled.</summary>
    [Fact]
    public void A_copied_entity_sways_on_its_own()
    {
        var g = Grids(Run("""
            Graphics3D 320,240,0,2
            cam=CreateCamera() : CameraClsColor cam,0,0,0 : PositionEntity cam,0,0,-4
            plant=CreateCube() : ScaleEntity plant,0.3,1.2,0.3 : PositionEntity plant,0,-1.2,0 : EntityFX plant,1
            ProbeRenderWorldAt 1 : Print Grid()
            copy=CopyEntity(plant) : HideEntity plant
            EntitySway copy,0.4,1.5
            ProbeRenderWorldAt 1 : Print Grid()
            HideEntity copy : ShowEntity plant
            ProbeRenderWorldAt 1 : Print Grid()
            """));
        NotSame(g[0], g[1], "the copy sways", atLeast: 5);
        Same(g[0], g[2], "the original");
    }
}

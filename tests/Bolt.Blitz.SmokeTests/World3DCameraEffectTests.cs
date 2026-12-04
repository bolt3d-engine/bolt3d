using Bolt.Scene;

namespace Bolt.Blitz.SmokeTests;

/// <summary>The camera effect commands (Milestone 5, Bolt's own: CameraEffectCommands) with a 3D mode: handles, errors,
/// values, the effects' lifetime with cameras, lights, textures, ClearWorld and the 3D mode, loaded effects and their
/// parameters, and the plan's Review Focus 2 (an effect freed while on three cameras, a god-rays light freed, a wobble
/// texture freed), 3 (absurd numbers) and 4 (hostile effect files at the Blitz level). The pictures of each effect are
/// the scenes of <see cref="World3DEffectSceneTests"/>. There is no real Blitz3D to compare with: the numbers are
/// Bolt's own.</summary>
[Collection(WindowCollection.Name)]
[Trait("Category", "Gpu")]
public sealed class World3DCameraEffectTests : IDisposable
{
    /// <summary>A camera at the origin clearing to $0000A0 and a full-bright cube of $C86432 straight ahead at z = 5:
    /// (160,120) shows the cube, (5,5) the clear colour. <c>nan#</c> is NaN and <c>inf#</c> positive infinity.</summary>
    const string Setup = """
        Graphics3D 320,240,0,2
        cam=CreateCamera()
        CameraClsColor cam,0,0,160
        cube=CreateCube()
        PositionEntity cube,0,0,5
        EntityColor cube,200,100,50
        EntityFX cube,1
        nan#=Sqr(-1)
        inf#=2.0^200
        huge#=2.0^100

        """;

    /// <summary>P$(): the display at the middle and at (5,5) as "RRGGBB RRGGBB"; Grid$(): the display every 20 pixels.</summary>
    const string Functions = """

        Function P$()
            Return Right(Hex(ReadPixel(160,120)),6)+" "+Right(Hex(ReadPixel(5,5)),6)
        End Function

        Function Grid$()
            g$=""
            For y=10 To 230 Step 20
                For x=10 To 310 Step 20
                    g=g+Right(Hex(ReadPixel(x,y)),6)
                Next
            Next
            Return g
        End Function
        """;

    public static class Probes
    {
        /// <summary>How many GPU objects are alive.</summary>
        [BlitzCommand] public static int ProbeLiveResources(BlitzRuntime runtime) => Diagnostics.LiveGraphicsResources;

        /// <summary>RenderWorld with the world's clock at <paramref name="seconds"/> instead of MilliSecs (what
        /// World3DCommands.RenderWorld does, without the sound and the triangle count).</summary>
        [BlitzCommand] public static void ProbeRenderWorldAt(BlitzRuntime runtime, float seconds)
        {
            var world = Blitz3DState.Of(runtime).World;
            var graphics = runtime.Graphics;
            graphics.FlushDrawing();
            TextureBuffers.Of(runtime).Sync();
            world.Time = seconds;
            world.Render(graphics.DrawInto(graphics.Back));
        }

        /// <summary>The engine's radius of a glow.</summary>
        [BlitzCommand] public static float ProbeGlowRadius(BlitzRuntime runtime, int glow) =>
            Blitz3DState.Of(runtime).Effect<Glow>(glow, "not a glow").Radius;

        /// <summary>The engine's length of god rays.</summary>
        [BlitzCommand] public static float ProbeGodRaysLength(BlitzRuntime runtime, int rays) =>
            Blitz3DState.Of(runtime).Effect<GodRays>(rays, "not god rays").Length;

        /// <summary>1 when the god rays have a light.</summary>
        [BlitzCommand] public static int ProbeGodRaysHasLight(BlitzRuntime runtime, int rays) =>
            Blitz3DState.Of(runtime).Effect<GodRays>(rays, "not god rays").Light is null ? 0 : 1;

        /// <summary>1 when the wobble has a texture.</summary>
        [BlitzCommand] public static int ProbeWobbleHasTexture(BlitzRuntime runtime, int wobble) =>
            Blitz3DState.Of(runtime).Effect<Wobble>(wobble, "not a wobble").Texture is null ? 0 : 1;

        /// <summary>How many effects the camera has.</summary>
        [BlitzCommand] public static int ProbeCameraEffects(BlitzRuntime runtime, int camera) =>
            Blitz3DState.Of(runtime).Camera(camera).Effects.Count;
    }

    static string Run(string program, Action<BlitzRunOptions>? configure = null) =>
        GraphicsRun.RunWithOptions(o => configure?.Invoke(o), Setup + program + Functions, typeof(Probes)).Output;

    /// <summary>The runtime error's text without its "m.bb(line): " prefix.</summary>
    static string Fails(string program) =>
        System.Text.RegularExpressions.Regex.Replace(GraphicsRun.Fails(Setup + program + Functions, typeof(Probes)).Message, @"^m\.bb\(\d+\): ", "");

    /// <summary>What the program prints and what goes to the debug log (debug mode unless <paramref name="debug"/> is
    /// false).</summary>
    static (string Output, string Log) RunLogged(string program, bool debug = true)
    {
        var log = new StringWriter { NewLine = "\n" };
        var previous = Console.Error;
        GraphicsRun.OnGpu(() => Console.SetError(log));
        try
        {
            return (Run(program, o => o.Debug = debug), log.ToString());
        }
        finally
        {
            GraphicsRun.OnGpu(() => Console.SetError(previous));
        }
    }

    // ----- effect files written for a test -----

    readonly string folder = Path.Combine(Path.GetTempPath(), "bolt-camera-effects-" + Guid.NewGuid().ToString("N"));

    public World3DCameraEffectTests() => Directory.CreateDirectory(folder);

    public void Dispose()
    {
        try { Directory.Delete(folder, true); } catch (IOException) { }
    }

    /// <summary>Writes an effect file into the test's folder and returns its full path.</summary>
    string Glsl(string name, string text)
    {
        var path = Path.Combine(folder, name);
        File.WriteAllText(path, text);
        return path;
    }

    /// <summary>A loaded effect that makes the picture the colour <c>vec4(uA.x, uB.y, uC.z, 1)</c> with a float, a vec2,
    /// a vec3, a vec4 and a texture parameter.</summary>
    string Parameters() => Glsl("parameters.glsl", """
        uniform float uF;
        uniform vec2 uA;
        uniform vec3 uB;
        uniform vec4 uC;
        uniform sampler2D uT;

        vec4 effect(vec2 uv)
        {
            return vec4(uA.x + uF, uB.y, uC.z, 1.0) * texture(uT, topDown(uv));
        }
        """);

    // ================================================================ handles and errors

    [Theory]
    [InlineData("b=CreateBlur() : GlowThreshold b,0.5", "Camera effect is not a glow")]
    [InlineData("b=CreateBlur() : GlowStrength b,1", "Camera effect is not a glow")]
    [InlineData("b=CreateBlur() : GlowRadius b,4", "Camera effect is not a glow")]
    [InlineData("g=CreateGlow() : BlurRadius g,4", "Camera effect is not a blur")]
    [InlineData("g=CreateGlow() : DepthOfFieldFocus g,4", "Camera effect is not a depth of field")]
    [InlineData("g=CreateGlow() : DepthOfFieldRange g,4", "Camera effect is not a depth of field")]
    [InlineData("g=CreateGlow() : DepthOfFieldRadius g,4", "Camera effect is not a depth of field")]
    [InlineData("g=CreateGlow() : ColorFilterTint g,1,2,3", "Camera effect is not a colour filter")]
    [InlineData("g=CreateGlow() : ColorFilterBrightness g,1", "Camera effect is not a colour filter")]
    [InlineData("g=CreateGlow() : ColorFilterContrast g,1", "Camera effect is not a colour filter")]
    [InlineData("g=CreateGlow() : ColorFilterSaturation g,1", "Camera effect is not a colour filter")]
    [InlineData("g=CreateGlow() : WobbleTexture g,0", "Camera effect is not a wobble")]
    [InlineData("g=CreateGlow() : WobbleStrength g,1", "Camera effect is not a wobble")]
    [InlineData("g=CreateGlow() : WobbleSpeed g,1", "Camera effect is not a wobble")]
    [InlineData("g=CreateGlow() : GodRaysLight g,0", "Camera effect is not god rays")]
    [InlineData("g=CreateGlow() : GodRaysStrength g,1", "Camera effect is not god rays")]
    [InlineData("g=CreateGlow() : GodRaysLength g,1", "Camera effect is not god rays")]
    [InlineData("g=CreateEdgeSmoothing() : EffectFloat g,\"uF\",1", "Camera effect is not a loaded effect")]
    [InlineData("g=CreateGlow() : EffectVector g,\"uA\",1,2", "Camera effect is not a loaded effect")]
    [InlineData("g=CreateGlow() : EffectColor g,\"uB\",1,2,3", "Camera effect is not a loaded effect")]
    [InlineData("g=CreateGlow() : EffectTexture g,\"uT\",0", "Camera effect is not a loaded effect")]
    [InlineData("AddCameraEffect cube,CreateGlow()", "Entity is not a camera")]
    [InlineData("AddCameraEffect cam,999", "Camera effect does not exist")]
    [InlineData("t=CreateTexture(8,8) : AddCameraEffect cam,t", "Camera effect does not exist")]
    [InlineData("AddCameraEffect cam,cube", "Camera effect does not exist")]
    [InlineData("RemoveCameraEffect cam,999", "Camera effect does not exist")]
    [InlineData("g=CreateGlow() : FreeEffect g : EffectEnable g,1", "Camera effect does not exist")]
    [InlineData("g=CreateGlow() : FreeEffect g : FreeEffect g", "Camera effect does not exist")]
    [InlineData("g=CreateGlow() : FreeEffect g : AddCameraEffect cam,g", "Camera effect does not exist")]
    [InlineData("w=CreateWobble() : WobbleTexture w,999", "Texture does not exist")]
    [InlineData("w=CreateWobble() : WobbleTexture w,CreateTexture(32,32,128)", "Texture is a cube map")]
    [InlineData("w=CreateWobble() : WobbleTexture w,SceneTexture()", "The scene texture cannot be used here")]
    [InlineData("w=CreateWobble() : t=CreateTexture(8,8) : FreeTexture t : WobbleTexture w,t", "Texture does not exist")]
    [InlineData("r=CreateGodRays() : GodRaysLight r,cube", "Entity is not a light")]
    [InlineData("r=CreateGodRays() : GodRaysLight r,999", "Entity does not exist")]
    public void Bad_handles_are_runtime_errors(string program, string message) => Assert.Equal(message, Fails(program));

    /// <summary>Values the engine refuses: NaN and negatives, 0 where the value must be positive, infinity where it must
    /// be a number; fractions and radii are clamped instead of refused when too large.</summary>
    [Theory]
    [InlineData("g=CreateGlow() : GlowThreshold g,-1", "GlowThreshold: value must be 0 or more")]
    [InlineData("g=CreateGlow() : GlowThreshold g,nan", "GlowThreshold: value must be 0 or more")]
    [InlineData("g=CreateGlow() : GlowThreshold g,inf", "GlowThreshold: value must be a number")]
    [InlineData("g=CreateGlow() : GlowStrength g,-0.5", "GlowStrength: value must be 0 or more")]
    [InlineData("g=CreateGlow() : GlowStrength g,-inf", "GlowStrength: value must be a number")]
    [InlineData("g=CreateGlow() : GlowRadius g,-1", "GlowRadius: value must be 0 or more")]
    [InlineData("g=CreateGlow() : GlowRadius g,nan", "GlowRadius: value must be 0 or more")]
    [InlineData("b=CreateBlur() : BlurRadius b,nan", "BlurRadius: value must be 0 or more")]
    [InlineData("d=CreateDepthOfField() : DepthOfFieldFocus d,0", "DepthOfFieldFocus: value must be more than 0")]
    [InlineData("d=CreateDepthOfField() : DepthOfFieldFocus d,nan", "DepthOfFieldFocus: value must be more than 0")]
    [InlineData("d=CreateDepthOfField() : DepthOfFieldFocus d,inf", "DepthOfFieldFocus: value must be a number")]
    [InlineData("d=CreateDepthOfField() : DepthOfFieldRange d,-1", "DepthOfFieldRange: value must be 0 or more")]
    [InlineData("d=CreateDepthOfField() : DepthOfFieldRadius d,-1", "DepthOfFieldRadius: value must be 0 or more")]
    [InlineData("f=CreateColorFilter() : ColorFilterTint f,255,-1,0", "ColorFilterTint: value must be 0 or more")]
    [InlineData("f=CreateColorFilter() : ColorFilterTint f,255,0,nan", "ColorFilterTint: value must be 0 or more")]
    [InlineData("f=CreateColorFilter() : ColorFilterTint f,inf,0,0", "ColorFilterTint: value must be a number")]
    [InlineData("f=CreateColorFilter() : ColorFilterBrightness f,-1", "ColorFilterBrightness: value must be 0 or more")]
    [InlineData("f=CreateColorFilter() : ColorFilterContrast f,nan", "ColorFilterContrast: value must be 0 or more")]
    [InlineData("f=CreateColorFilter() : ColorFilterSaturation f,-2", "ColorFilterSaturation: value must be 0 or more")]
    [InlineData("w=CreateWobble() : WobbleStrength w,-1", "WobbleStrength: value must be 0 or more")]
    [InlineData("w=CreateWobble() : WobbleSpeed w,nan", "WobbleSpeed: value must be a number")]
    [InlineData("w=CreateWobble() : WobbleSpeed w,inf", "WobbleSpeed: value must be a number")]
    [InlineData("r=CreateGodRays() : GodRaysStrength r,nan", "GodRaysStrength: value must be 0 or more")]
    [InlineData("r=CreateGodRays() : GodRaysLength r,-0.1", "GodRaysLength: value must be 0 to 1")]
    [InlineData("r=CreateGodRays() : GodRaysLength r,nan", "GodRaysLength: value must be 0 to 1")]
    public void Refused_values_are_runtime_errors(string program, string message) => Assert.Equal(message, Fails(program));

    /// <summary>Review Focus 3: a glow radius of 10000 is clamped to 64 without an error (so is an infinite one), a
    /// length above 1 to 1, a negative wobble speed and huge strengths are allowed; the render does not fail.</summary>
    [Fact]
    public void Absurd_but_allowed_values_are_clamped_or_kept() =>
        Assert.Equal("64.0 64.0 1.0\ndone\n", Run("""
            g=CreateGlow() : GlowRadius g,10000 : a#=ProbeGlowRadius(g)
            GlowRadius g,inf : GlowStrength g,huge : GlowThreshold g,0
            r=CreateGodRays() : GodRaysLength r,1000 : GodRaysStrength r,huge
            w=CreateWobble() : WobbleSpeed w,-huge : WobbleStrength w,huge
            b=CreateBlur() : BlurRadius b,10000
            d=CreateDepthOfField() : DepthOfFieldRadius d,10000 : DepthOfFieldFocus d,huge : DepthOfFieldRange d,huge
            f=CreateColorFilter() : ColorFilterBrightness f,huge : ColorFilterTint f,huge,0,0
            l=CreateLight() : GodRaysLight r,l
            Print a+" "+ProbeGlowRadius(g)+" "+ProbeGodRaysLength(r)
            AddCameraEffect cam,g : AddCameraEffect cam,r : AddCameraEffect cam,w : AddCameraEffect cam,b
            AddCameraEffect cam,d : AddCameraEffect cam,f
            RenderWorld
            Print "done"
            """));

    // ================================================================ attaching, switching off, removing

    [Fact]
    public void An_effect_changes_the_picture_until_switched_off_or_removed() =>
        Assert.Equal("C86432 0000A0\n006432 0000A0\n006432 0000A0\nC86432 0000A0\n006432 0000A0\nC86432 0000A0\n1 0\n", Run("""
            RenderWorld : Print P()
            f=CreateColorFilter() : ColorFilterTint f,0,255,255
            AddCameraEffect cam,f : RenderWorld : Print P()
            AddCameraEffect cam,f : RenderWorld : Print P()
            EffectEnable f,0 : RenderWorld : Print P()
            EffectEnable f,1 : RenderWorld : Print P()
            a=ProbeCameraEffects(cam)
            RemoveCameraEffect cam,f : RemoveCameraEffect cam,f : RenderWorld : Print P()
            Print a+" "+ProbeCameraEffects(cam)
            """));

    /// <summary>Effects run in the order attached, each on the picture the one before left: a tint without red then
    /// contrast 0 (everything middle grey) gives grey; the other order gives grey without red.</summary>
    [Fact]
    public void Effects_run_in_the_order_attached() =>
        Assert.Equal("grey\nno red\n", Run("""
            cyan=CreateColorFilter() : ColorFilterTint cyan,0,255,255
            grey=CreateColorFilter() : ColorFilterContrast grey,0
            AddCameraEffect cam,cyan : AddCameraEffect cam,grey
            RenderWorld : Say()
            RemoveCameraEffect cam,cyan : AddCameraEffect cam,cyan
            RenderWorld : Say()
            Function Say()
                c=ReadPixel(160,120)
                If (c Shr 16 And 255)>120 And (c Shr 8 And 255)>120 Then Print "grey"
                If (c Shr 16 And 255)=0 And (c Shr 8 And 255)>120 Then Print "no red"
            End Function
            """));

    /// <summary>Review Focus 2: an effect freed while it is on three cameras leaves all three, and the next RenderWorld
    /// draws them without it.</summary>
    [Fact]
    public void An_effect_freed_while_on_three_cameras_leaves_them_all() =>
        Assert.Equal("000000 000000 000000\n0000A0 0000A0 0000A0\n0 0 0\n", Run("""
            CameraViewport cam,0,0,160,240
            c2=CreateCamera() : CameraViewport c2,160,0,160,120 : CameraClsColor c2,0,0,160
            c3=CreateCamera() : CameraViewport c3,160,120,160,120 : CameraClsColor c3,0,0,160
            f=CreateColorFilter() : ColorFilterBrightness f,0
            AddCameraEffect cam,f : AddCameraEffect c2,f : AddCameraEffect c3,f
            RenderWorld : Print Three()
            FreeEffect f
            RenderWorld : Print Three()
            Print ProbeCameraEffects(cam)+" "+ProbeCameraEffects(c2)+" "+ProbeCameraEffects(c3)
            Function Three$()
                Return Right(Hex(ReadPixel(5,5)),6)+" "+Right(Hex(ReadPixel(165,5)),6)+" "+Right(Hex(ReadPixel(165,125)),6)
            End Function
            """));

    /// <summary>RenderCamera runs the camera's effects into the texture.</summary>
    [Fact]
    public void RenderCamera_runs_the_cameras_effects() =>
        Assert.Equal("FF006432\n", Run("""
            tex=CreateTexture(64,64)
            CameraViewport cam,0,0,64,64
            f=CreateColorFilter() : ColorFilterTint f,0,255,255
            AddCameraEffect cam,f
            RenderCamera cam,tex
            Print Hex(ReadPixel(32,32,TextureBuffer(tex)))
            """));

    // ================================================================ lifetime

    /// <summary>Review Focus 2: freeing the god rays' light (FreeEntity, or ClearWorld) takes it from the rays, and
    /// RenderWorld goes on; GodRaysLight 0 takes it too.</summary>
    [Fact]
    public void A_god_rays_light_freed_leaves_the_rays_without_one() =>
        Assert.Equal("1 0\n1 0\n1 0\n", Run("""
            r=CreateGodRays() : AddCameraEffect cam,r
            l=CreateLight() : PointEntity l,cube : GodRaysLight r,l
            RenderWorld : a=ProbeGodRaysHasLight(r)
            FreeEntity l
            RenderWorld : Print a+" "+ProbeGodRaysHasLight(r)
            l=CreateLight() : GodRaysLight r,l : a=ProbeGodRaysHasLight(r)
            GodRaysLight r,0 : Print a+" "+ProbeGodRaysHasLight(r)
            GodRaysLight r,l : a=ProbeGodRaysHasLight(r)
            ClearWorld
            Print a+" "+ProbeGodRaysHasLight(r)
            """));

    /// <summary>Review Focus 2: a wobble whose texture is freed goes back to its own pattern: the picture is the one of a
    /// wobble that never had a texture. A texture of (128,128) shifts nothing.</summary>
    [Fact]
    public void A_wobble_texture_freed_gives_the_wobbles_own_pattern()
    {
        var lines = Run("""
            light=CreateLight() : RotateEntity light,30,20,0
            ball=CreateSphere(24) : PositionEntity ball,0,0,2.5 : EntityColor ball,250,250,250
            ProbeRenderWorldAt 1 : Print Grid()
            w=CreateWobble() : WobbleStrength w,0.04 : AddCameraEffect cam,w
            ProbeRenderWorldAt 1 : Print Grid()
            t=CreateTexture(16,16) : SetBuffer TextureBuffer(t) : ClsColor 128,128,0 : Cls : SetBuffer BackBuffer()
            WobbleTexture w,t
            ProbeRenderWorldAt 1 : Print Grid()
            a=ProbeWobbleHasTexture(w)
            FreeTexture t
            ProbeRenderWorldAt 1 : Print Grid()
            Print a+" "+ProbeWobbleHasTexture(w)
            """).Split('\n');
        Assert.NotEqual(lines[0], lines[1]);
        Assert.Equal(lines[0], lines[2]);
        Assert.Equal(lines[1], lines[3]);
        Assert.Equal("1 0", lines[4]);
    }

    /// <summary>A wobble moves with the world's time times its speed; at speed 0 it stands still.</summary>
    [Fact]
    public void A_wobble_moves_with_time_unless_its_speed_is_0()
    {
        var lines = Run("""
            light=CreateLight() : RotateEntity light,30,20,0
            ball=CreateSphere(24) : PositionEntity ball,0,0,2.5 : EntityColor ball,250,250,250
            w=CreateWobble() : WobbleStrength w,0.04 : AddCameraEffect cam,w
            ProbeRenderWorldAt 0 : Print Grid()
            ProbeRenderWorldAt 1.5 : Print Grid()
            WobbleSpeed w,0
            ProbeRenderWorldAt 0 : Print Grid()
            ProbeRenderWorldAt 1.5 : Print Grid()
            """).Split('\n');
        Assert.NotEqual(lines[0], lines[1]);
        Assert.Equal(lines[2], lines[3]);
    }

    /// <summary>ClearWorld frees entities (the cameras with them), brushes and textures; camera effects are not entities:
    /// they stay, with their handles and settings, on no camera, and go on a new camera as before.</summary>
    [Fact]
    public void ClearWorld_keeps_camera_effects_but_frees_the_cameras_they_were_on() =>
        Assert.Equal("2\n64.0\n006432 0000A0\n", Run("""
            g=CreateGlow() : GlowRadius g,100
            f=CreateColorFilter() : ColorFilterTint f,0,255,255
            AddCameraEffect cam,f : AddCameraEffect cam,g
            Print ProbeCameraEffects(cam)
            ClearWorld
            Print ProbeGlowRadius(g)
            EffectEnable g,0
            cam=CreateCamera() : CameraClsColor cam,0,0,160
            cube=CreateCube() : PositionEntity cube,0,0,5 : EntityColor cube,200,100,50 : EntityFX cube,1
            AddCameraEffect cam,f : AddCameraEffect cam,g
            RenderWorld : Print P()
            """));

    /// <summary>Graphics3D again (and EndGraphics) frees every camera effect: their handles are gone.</summary>
    [Theory]
    [InlineData("Graphics3D 320,240,0,2")]
    [InlineData("EndGraphics : Graphics3D 320,240,0,2")]
    public void Closing_the_3D_mode_frees_the_camera_effects(string close) =>
        Assert.Equal("Camera effect does not exist", Fails($"""
            g=CreateGlow() : AddCameraEffect cam,g : RenderWorld
            {close}
            GlowRadius g,3
            """));

    /// <summary>The GPU objects of camera effects, built-in and loaded, are freed when the 3D mode closes (Graphics3D
    /// again, EndGraphics) and when the program ends.</summary>
    [Theory]
    [InlineData("Graphics3D 320,240,0,2")]
    [InlineData("EndGraphics : Graphics3D 320,240,0,2")]
    public void Closing_the_3D_mode_frees_the_GPU_objects_of_camera_effects(string close)
    {
        var file = Parameters();
        var scene = $$"""
            cam=CreateCamera() : CameraClsColor cam,0,0,160
            c=CreateCube() : PositionEntity c,0,0,5
            g=CreateGlow() : GlowThreshold g,0 : AddCameraEffect cam,g
            b=CreateBlur() : AddCameraEffect cam,b
            e=LoadEffect("{{file}}") : AddCameraEffect cam,e
            RenderWorld

            """;
        Assert.Equal("0\n", GraphicsRun.Run($"""
            Graphics3D 320,240,0,2
            {scene}
            {close}
            RenderWorld
            a=ProbeLiveResources()
            {scene}
            {close}
            RenderWorld
            Print ProbeLiveResources()-a
            """, null, typeof(Probes)).Output);
    }

    // ================================================================ loaded effects

    /// <summary>LoadEffect resolves the file name from the current directory (ChangeDir), as the loading commands do.</summary>
    [Fact]
    public void LoadEffect_finds_a_file_in_the_current_directory()
    {
        Parameters();
        Assert.Equal("1 0\n", Run($"""
            ChangeDir "{folder}"
            a=LoadEffect("parameters.glsl")
            b=LoadEffect("missing.glsl")
            Print (a<>0)+" "+b
            """));
    }

    /// <summary>Review Focus 4 at the Blitz level: a missing file, a file with a while loop and one the driver does not
    /// compile give 0, the program goes on, and in debug mode the reason goes to the debug log once per call; in
    /// release mode nothing is written.</summary>
    [Fact]
    public void A_file_that_cannot_be_loaded_gives_0_and_the_reason_in_debug_mode()
    {
        var loop = Glsl("loop.glsl", "vec4 effect(vec2 uv)\n{\n    while (true) { }\n    return picture(uv);\n}\n");
        var bad = Glsl("bad.glsl", "vec4 effect(vec2 uv)\n{\n    return 1;\n}\n");
        var missing = Path.Combine(folder, "missing.glsl");
        var program = $"""
            Print LoadEffect("{missing}")
            Print LoadEffect("{loop}")
            Print LoadEffect("{bad}")
            Print LoadEffect("{loop}")
            Print LoadEffect("")
            Print "on"
            """;
        var (output, log) = RunLogged(program);
        Assert.Equal("0\n0\n0\n0\n0\non\n", output);
        var lines = log.Split('\n', StringSplitOptions.RemoveEmptyEntries).Where(l => l.StartsWith("LoadEffect: ")).ToList();
        Assert.Equal(5, lines.Count);
        Assert.StartsWith($"LoadEffect: {missing}: Camera effect file '{missing}' was not found.", lines[0]);
        Assert.StartsWith($"LoadEffect: {loop}: Camera effect file '{loop}': Line 3: while loops are not allowed", lines[1]);
        Assert.StartsWith($"LoadEffect: {bad}: Camera effect file '{bad}': The camera effect does not compile: ", lines[2]);
        Assert.Equal(lines[1], lines[3]);
        Assert.Equal("LoadEffect: : No camera effect file was named.", lines[4]);

        (output, log) = RunLogged(program, debug: false);
        Assert.Equal("0\n0\n0\n0\n0\non\n", output);
        Assert.DoesNotContain("LoadEffect", log);
    }

    /// <summary>EffectVector sets as many components as the parameter declares, whatever the number of arguments
    /// (those left out are 0); EffectFloat, EffectColor (0-255) and EffectTexture set theirs; nothing is warned.</summary>
    [Fact]
    public void The_parameters_of_a_loaded_effect_are_set_by_name()
    {
        var file = Parameters();
        var (output, log) = RunLogged($"""
            e=LoadEffect("{file}") : AddCameraEffect cam,e
            RenderWorld : Print P()
            EffectVector e,"uA",0.4,0.75,0.25,1
            EffectColor e,"uB",0,255,0
            EffectVector e,"uC",1,1
            RenderWorld : Print P()
            EffectVector e,"uC",0,0,1
            EffectFloat e,"uF",0.6
            RenderWorld : Print P()
            t=CreateTexture(16,16) : SetBuffer TextureBuffer(t) : ClsColor 255,0,255 : Cls : SetBuffer BackBuffer()
            EffectTexture e,"uT",t
            RenderWorld : Print P()
            FreeTexture t
            RenderWorld : Print P()
            EffectTexture e,"uT",0
            RenderWorld : Print P()
            """);
        Assert.Equal("000000 000000\n66FF00 66FF00\nFFFFFF FFFFFF\nFF00FF FF00FF\nFFFFFF FFFFFF\nFFFFFF FFFFFF\n", output);
        Assert.Equal("", log);
    }

    /// <summary>A name the effect has no parameter of that kind for is ignored, with one debug warning per effect, command
    /// and name (none in release mode).</summary>
    [Fact]
    public void An_unknown_parameter_is_ignored_with_one_warning_per_effect_and_name()
    {
        var file = Parameters();
        var program = $"""
            e=LoadEffect("{file}") : e2=LoadEffect("{file}")
            EffectFloat e,"uNone",1 : EffectFloat e,"uNone",2 : EffectFloat e2,"uNone",1
            EffectFloat e,"uA",1
            EffectVector e,"uF",1,2,3,4
            EffectVector e,"ua",1,2
            EffectColor e,"uA",1,2,3
            EffectTexture e,"uB",0
            EffectFloat e,"uT",1
            Print "done"
            """;
        var (output, log) = RunLogged(program);
        Assert.Equal("done\n", output);
        Assert.Equal("""
            EffectFloat: the effect has no number parameter 'uNone'
            EffectFloat: the effect has no number parameter 'uNone'
            EffectFloat: the effect has no number parameter 'uA'
            EffectVector: the effect has no vector parameter 'uF'
            EffectVector: the effect has no vector parameter 'ua'
            EffectColor: the effect has no colour parameter 'uA'
            EffectTexture: the effect has no texture parameter 'uB'
            EffectFloat: the effect has no number parameter 'uT'

            """, log.Replace("\r\n", "\n"));
        Assert.Equal("", RunLogged(program, debug: false).Log);
    }

    /// <summary>Values a loaded effect cannot take are runtime errors, as for the built-in effects: a texture that is a
    /// cube map or the scene texture, or freed; a number that is NaN or infinite.</summary>
    [Theory]
    [InlineData("EffectTexture e,\"uT\",CreateTexture(32,32,128)", "Texture is a cube map")]
    [InlineData("EffectTexture e,\"uT\",SceneTexture()", "The scene texture cannot be used here")]
    [InlineData("EffectTexture e,\"uT\",999", "Texture does not exist")]
    [InlineData("EffectFloat e,\"uF\",nan", "EffectFloat: value must be a number")]
    [InlineData("EffectFloat e,\"uF\",inf", "EffectFloat: value must be a number")]
    [InlineData("EffectVector e,\"uA\",1,nan", "EffectVector: value must be a number")]
    [InlineData("EffectVector e,\"uC\",1,2,3,-inf", "EffectVector: value must be a number")]
    [InlineData("EffectColor e,\"uB\",nan,0,0", "EffectColor: value must be a number")]
    public void Bad_values_for_a_loaded_effect_are_runtime_errors(string command, string message) =>
        Assert.Equal(message, Fails($"e=LoadEffect(\"{Parameters()}\")\n{command}"));

    /// <summary>Review Focus 4: 200 loads of a good file, each freed, leave no GPU object behind.</summary>
    [Fact]
    public void Two_hundred_loads_each_freed_leave_no_GPU_objects() =>
        Assert.Equal("0\n", Run($"""
            e=LoadEffect("{Parameters()}") : FreeEffect e
            a=ProbeLiveResources()
            For i=1 To 200
                e=LoadEffect("{Parameters()}")
                If e=0 Then RuntimeError "not loaded"
                FreeEffect e
            Next
            Print ProbeLiveResources()-a
            """));
}

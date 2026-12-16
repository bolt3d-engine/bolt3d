using System.Runtime.CompilerServices;
using Bolt.Scene;
using Bolt.SmokeTests;
using Bolt.Testing;

namespace Bolt.Blitz.SmokeTests;

/// <summary>The shadow commands (Milestone 5 task H5, <see cref="ShadowCommands"/>) with a world: what each sets on the
/// engine's light and entities, the runtime errors for absurd numbers (Review Focus 3), the debug warnings of a command
/// with no effect, shadows seen in the picture, and lights freed or cleared while they cast. Bolt-only: Blitz3D has no
/// shadows. The pictures of whole scenes are the <c>EffectScenes/shadow-*.bb</c> baselines.</summary>
[Collection(WindowCollection.Name)]
[Trait("Category", "Gpu")]
public sealed class World3DShadowTests
{
    /// <summary>Reads back what the commands set on the engine's objects.</summary>
    public static class ShadowProbe
    {
        static Entity E(BlitzRuntime runtime, int handle) => Blitz3DState.Of(runtime).Entity(handle);
        static LightEntity L(BlitzRuntime runtime, int handle) => Blitz3DState.Of(runtime).Light(handle);

        /// <summary>"shadows size softness distance" of a light.</summary>
        [BlitzCommand] public static string ProbeLightShadows(BlitzRuntime runtime, int light)
        {
            var l = L(runtime, light);
            return FormattableString.Invariant($"{(l.Shadows ? 1 : 0)} {l.ShadowSize} {l.ShadowSoftness} {l.ShadowDistance}");
        }

        /// <summary>"casts set receives" of an entity (each 0 or 1).</summary>
        [BlitzCommand] public static string ProbeEntityShadows(BlitzRuntime runtime, int entity)
        {
            var e = E(runtime, entity);
            return $"{(e.CastsShadows ? 1 : 0)} {(e.CastsShadowsSet ? 1 : 0)} {(e.ReceivesShadows ? 1 : 0)}";
        }
    }

    static string Output(string source) => GraphicsRun.Run(source, null, typeof(ShadowProbe)).Output;

    static string Fails(string source) => GraphicsRun.Fails(source, typeof(ShadowProbe)).BlitzMessage;

    /// <summary>What the program wrote to the debug log (run in debug mode); the program must print "done".</summary>
    static string DebugLogOf(string source, bool debug = true)
    {
        var log = new StringWriter { NewLine = "\n" };
        var previous = Console.Error;
        GraphicsRun.OnGpu(() => Console.SetError(log));
        try
        {
            Assert.Equal("done\n", GraphicsRun.RunWithOptions(o => o.Debug = debug, source, typeof(ShadowProbe)).Output);
        }
        finally
        {
            GraphicsRun.OnGpu(() => Console.SetError(previous));
        }
        return log.ToString();
    }

    // ----- what the commands set -----

    [Fact]
    public void LightShadows_switches_the_light_on_for_any_value_but_0() =>
        Assert.Equal("0 1024 1 100\n1 1024 1 100\n0 1024 1 100\n1 1024 1 100\n", Output("""
            Graphics3D 320,240,0,2
            l=CreateLight(3)
            Print ProbeLightShadows(l)
            LightShadows l,1 : Print ProbeLightShadows(l)
            LightShadows l,0 : Print ProbeLightShadows(l)
            LightShadows l,-7 : Print ProbeLightShadows(l)
            """));

    [Fact]
    public void Size_softness_and_distance_are_kept_and_the_size_rounded_to_a_power_of_two() =>
        Assert.Equal("0 64 1 100\n0 2048 1 100\n0 128 1 100\n0 64 0 100\n0 64 100 100\n0 64 2.5 0.5\n0 64 2.5 1E+12\n",
            Output("""
            Graphics3D 320,240,0,2
            l=CreateLight()
            LightShadowSize l,64 : Print ProbeLightShadows(l)
            LightShadowSize l,2048 : Print ProbeLightShadows(l)
            LightShadowSize l,100 : Print ProbeLightShadows(l)
            LightShadowSize l,95 : LightShadowSoftness l,0 : Print ProbeLightShadows(l)
            LightShadowSoftness l,100 : Print ProbeLightShadows(l)
            LightShadowSoftness l,2.5 : LightShadowDistance l,0.5 : Print ProbeLightShadows(l)
            LightShadowDistance l,1000000.0*1000000.0 : Print ProbeLightShadows(l)
            """));

    [Theory]
    [InlineData(0)]
    [InlineData(3)]
    [InlineData(63)]
    [InlineData(2049)]
    [InlineData(100000)]
    [InlineData(-64)]
    public void LightShadowSize_outside_64_to_2048_is_an_error(int pixels) =>
        Assert.Equal("LightShadowSize must be 64 to 2048", Fails($"""
            Graphics3D 320,240,0,2
            l=CreateLight()
            LightShadowSize l,{pixels}
            """));

    [Theory]
    [InlineData("-1")]
    [InlineData("-0.001")]
    [InlineData("z/z")]
    [InlineData("Sqr(-1)")]
    public void LightShadowSoftness_negative_or_NaN_is_an_error(string amount) =>
        Assert.Equal("LightShadowSoftness: amount must be 0 or more", Fails($"""
            Graphics3D 320,240,0,2
            l=CreateLight() : z#=0
            LightShadowSoftness l,{amount}
            """));

    [Theory]
    [InlineData("0")]
    [InlineData("-1")]
    [InlineData("z/z")]
    [InlineData("Sqr(-1)")]
    [InlineData("1.0/z")]
    [InlineData("-1.0/z")]
    public void LightShadowDistance_zero_negative_NaN_or_infinite_is_an_error(string distance) =>
        Assert.Equal("LightShadowDistance: distance must be more than 0", Fails($"""
            Graphics3D 320,240,0,2
            l=CreateLight() : z#=0
            LightShadowDistance l,{distance}
            """));

    /// <summary>Infinite softness acts as the engine's largest (<see cref="Bolt.ShadowSet.MaxSoftness"/>); the picture is
    /// drawn without an error.</summary>
    [Fact]
    public void Infinite_softness_is_kept_and_renders() =>
        Assert.Equal("1 1024 Infinity 100\ndone\n", Output("""
            Graphics3D 320,240,0,2
            l=CreateLight() : LightShadows l,1 : z#=0 : LightShadowSoftness l,1.0/z
            cam=CreateCamera() : PositionEntity cam,0,2,-5
            c=CreateCube()
            RenderWorld
            Print ProbeLightShadows(l)
            Print "done"
            """));

    [Theory]
    [InlineData("LightShadows")]
    [InlineData("LightShadowSize")]
    [InlineData("LightShadowSoftness")]
    [InlineData("LightShadowDistance")]
    public void A_light_command_on_another_entity_is_Entity_is_not_a_light(string command)
    {
        foreach (var make in new[] { "CreateCube()", "CreateCamera()", "CreatePivot()", "CreateSprite()" })
            Assert.Equal("Entity is not a light", Fails($"""
                Graphics3D 320,240,0,2
                e={make}
                {command} e,100
                """));
    }

    [Fact]
    public void EntityCastShadows_and_EntityReceiveShadows_set_the_entity_and_children_keep_their_own() =>
        Assert.Equal("1 0 1\n0 1 1\n1 1 0\n1 0 1\n1 1 1\n", Output("""
            Graphics3D 320,240,0,2
            m=CreateCube() : child=CreateSphere(8,m)
            Print ProbeEntityShadows(m)
            EntityCastShadows m,0 : Print ProbeEntityShadows(m)
            EntityCastShadows m,5 : EntityReceiveShadows m,0 : Print ProbeEntityShadows(m)
            Print ProbeEntityShadows(child)
            EntityReceiveShadows m,-1 : Print ProbeEntityShadows(m)
            """));

    /// <summary>A sprite casts only when switched on, and a plane receives; these work without a warning.</summary>
    [Fact]
    public void A_sprite_is_switched_on_to_cast_and_a_plane_receives()
    {
        const string source = """
            Graphics3D 320,240,0,2
            s=CreateSprite() : a$=ProbeEntityShadows(s)
            EntityCastShadows s,1 : b$=ProbeEntityShadows(s)
            p=CreatePlane() : EntityReceiveShadows p,0 : c$=ProbeEntityShadows(p)
            t=CreateTerrain(16) : EntityCastShadows t,0 : EntityReceiveShadows t,0 : d$=ProbeEntityShadows(t)
            If a+"/"+b+"/"+c+"/"+d <> "1 0 1/1 1 1/1 0 0/0 1 0" Then RuntimeError a+"/"+b+"/"+c+"/"+d
            Print "done"
            """;
        Assert.Equal("", DebugLogOf(source));
    }

    /// <summary>On a kind where the setting can have no effect the command does nothing and warns once per command and
    /// kind, in debug mode only.</summary>
    [Fact]
    public void A_setting_with_no_effect_does_nothing_and_warns_once_per_command_and_kind()
    {
        const string source = """
            Graphics3D 320,240,0,2
            cam=CreateCamera() : l=CreateLight() : pv=CreatePivot() : mr=CreateMirror() : ls=CreateListener(0)
            s=CreateSprite() : p=CreatePlane()
            For i=1 To 2
                EntityCastShadows cam,0 : EntityReceiveShadows cam,0
                EntityCastShadows l,0 : EntityReceiveShadows l,0
                EntityCastShadows pv,0 : EntityReceiveShadows pv,0
                EntityCastShadows mr,0 : EntityReceiveShadows mr,0
                EntityCastShadows ls,0 : EntityReceiveShadows ls,0
                EntityReceiveShadows s,0 : EntityCastShadows p,0
            Next
            If ProbeEntityShadows(cam)+ProbeEntityShadows(l)+ProbeEntityShadows(pv)+ProbeEntityShadows(mr)+ProbeEntityShadows(ls) <> "1 0 11 0 11 0 11 0 11 0 1" Then RuntimeError "changed"
            If ProbeEntityShadows(s)+ProbeEntityShadows(p) <> "1 0 11 0 1" Then RuntimeError "changed"
            Print "done"
            """;
        Assert.Equal("""
            EntityCastShadows has no effect on a camera
            EntityReceiveShadows has no effect on a camera
            EntityCastShadows has no effect on a light
            EntityReceiveShadows has no effect on a light
            EntityCastShadows has no effect on a pivot
            EntityReceiveShadows has no effect on a pivot
            EntityCastShadows has no effect on a mirror
            EntityReceiveShadows has no effect on a mirror
            EntityCastShadows has no effect on a listener
            EntityReceiveShadows has no effect on a listener
            EntityReceiveShadows has no effect on a sprite
            EntityCastShadows has no effect on a plane

            """, DebugLogOf(source));
        Assert.Equal("", DebugLogOf(source, debug: false));
    }

    // ----- shadows in the picture -----

    /// <summary>A white floor lit straight down by a white sun, a box above it: the red channel of the floor under the
    /// box (seen past the box) and of the floor beside it.</summary>
    const string Floor = """
        Graphics3D 320,240,0,2
        AmbientLight 40,40,40
        cam=CreateCamera() : PositionEntity cam,0,6,-6 : RotateEntity cam,45,0,0
        sun=CreateLight() : RotateEntity sun,90,0,0
        floor=CreateCube() : ScaleEntity floor,5,0.1,5 : PositionEntity floor,0,-0.1,0
        box=CreateCube() : ScaleEntity box,0.6,0.6,0.6 : PositionEntity box,0,1.5,0
        ;SETUP
        RenderWorld
        Print Probe(cam,0,0,0)+" "+Probe(cam,3,0,0)
        End
        Function Probe(cam,x#,y#,z#)
            CameraProject cam,x,y,z
            Return (ReadPixel(ProjectedX(),ProjectedY()) Shr 16) And 255
        End Function
        """;

    static (int Under, int Beside) FloorProbe(string setup)
    {
        var parts = Output(Floor.Replace(";SETUP", setup)).Trim().Split(' ');
        return (int.Parse(parts[0]), int.Parse(parts[1]));
    }

    [Fact]
    public void A_shadow_light_darkens_the_floor_under_the_box_and_the_opt_outs_remove_it()
    {
        var none = FloorProbe("");
        Assert.True(none.Under > 200 && none.Beside > 200, $"without shadows {none}");

        var on = FloorProbe("LightShadows sun,1");
        Assert.True(on.Under < 80 && on.Beside > 200, $"with shadows {on}");

        var noCast = FloorProbe("LightShadows sun,1 : EntityCastShadows box,0");
        Assert.True(noCast.Under > 200, $"box not casting {noCast}");

        var noReceive = FloorProbe("LightShadows sun,1 : EntityReceiveShadows floor,0");
        Assert.True(noReceive.Under > 200, $"floor not receiving {noReceive}");

        var offAgain = FloorProbe("LightShadows sun,1 : LightShadows sun,0");
        Assert.Equal(none, offAgain);
    }

    /// <summary>A short-range point light (near 0.02, far 20) 10000 units from the origin, above a box on a floor: the
    /// lit floor is as lit as without shadows, per pixel (no acne: the shader's depth numbers come from the map's near and far,
    /// not from rounded matrix elements) and the floor under the box is in shadow.</summary>
    [Fact]
    public void A_short_range_point_light_far_from_the_origin_shadows_without_acne()
    {
        const string scene = """
            Graphics3D 320,240,0,2
            AmbientLight 20,20,20
            cam=CreateCamera() : PositionEntity cam,10000,4,-4 : RotateEntity cam,45,0,0
            bulb=CreateLight(2) : PositionEntity bulb,10000,3,0 : LightRange bulb,2 : LightColor bulb,255*4,255*4,255*4
            floor=CreateCube() : ScaleEntity floor,5,0.1,5 : PositionEntity floor,10000,-0.1,0
            box=CreateCube() : ScaleEntity box,0.3,0.3,0.3 : PositionEntity box,10000,1.5,0
            ;SETUP
            RenderWorld
            s$=""
            For x=-6 To 6 : s=s+Probe(cam,10000+x*0.25,0,-1.2)+" " : Next
            Print Probe(cam,10000,0,0)+" "+s
            End
            Function Probe(cam,x#,y#,z#)
                CameraProject cam,x,y,z
                Return (ReadPixel(ProjectedX(),ProjectedY()) Shr 16) And 255
            End Function
            """;
        int[] Run(string setup) => Output(scene.Replace(";SETUP", setup)).Trim().Split(' ').Select(int.Parse).ToArray();
        var off = Run("LightingMode 1");   // receivers are lit per pixel while a shadow light reaches them
        var on = Run("LightShadows bulb,1");
        Assert.True(on[0] < off[0] / 2, $"under the box: {on[0]} with shadows, {off[0]} without");
        for (var i = 1; i < off.Length; i++)
            Assert.True(Math.Abs(on[i] - off[i]) <= 4, $"lit floor sample {i}: {on[i]} with shadows, {off[i]} without");
    }

    /// <summary>The brief's regression check: switching shadows off on every light of the <c>lights</c> scene (or never
    /// switching them on, the scene's own baseline) gives the picture recorded before the shadows track, per vertex and
    /// per pixel.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_light_with_shadows_off_gives_the_lights_scene_as_recorded(bool perPixel)
    {
        var scenes = Path.Combine(SourceFolder(), "Scenes");
        var source = File.ReadAllText(Path.Combine(scenes, "lights.bb"));
        const string lastLight = "LightConeAngles s,10,30 : LightRange s,6";
        Assert.Contains(lastLight, source);
        source = source.Replace(lastLight, lastLight + "\nLightShadows d,0 : LightShadows p,0 : LightShadows s,0");
        var (host, output) = GraphicsRun.RunWith(source, o => o.PixelLighting = perPixel, h => h.CaptureDisplayAtEnd = true);
        Assert.Equal("", output);
        var (width, height, pixels) = host.DisplayAtEnd!.Value;
        PictureBaseline.Check($"lights-{(perPixel ? "per-pixel" : "per-vertex")}", pixels, width, height,
            Path.Combine(scenes, "Baselines"), Path.Combine(AppContext.BaseDirectory, "BaselineFailures"),
            record: false, sourceBaselines: null, PictureBaseline.PlatformVariant);
    }

    static string SourceFolder([CallerFilePath] string thisFile = "") => RepositoryFolders.SourceFolder(thisFile);

    // ----- absurd numbers and things freed while in use (Review Focus 2 and 3) -----

    /// <summary>50 shadow-casting lights of every kind: those that fit get shadows, the rest light without them, and the
    /// debug log has the one warning that says so, however many frames are drawn.</summary>
    [Fact]
    public void Fifty_shadow_lights_render_with_a_single_warning()
    {
        var log = DebugLogOf("""
            Graphics3D 320,240,0,2
            cam=CreateCamera() : PositionEntity cam,0,8,-12 : RotateEntity cam,30,0,0
            floor=CreateCube() : ScaleEntity floor,30,0.1,30
            For i=0 To 9 : c=CreateCube() : PositionEntity c,i*3-13,1,0 : Next
            For i=1 To 50
                l=CreateLight(i Mod 3 + 1) : PositionEntity l,i-25,4,2 : RotateEntity l,60,i*7,0 : LightRange l,5
                LightShadows l,1
            Next
            For f=1 To 3 : RenderWorld : Flip 0 : Next
            Print "done"
            """);
        var lines = log.TrimEnd('\n').Split('\n');
        Assert.Single(lines);
        Assert.StartsWith("More lights cast shadows than can be drawn at once", lines[0]);
    }

    [Fact]
    public void A_shadow_light_freed_between_renders_is_gone_and_the_next_render_draws() =>
        Assert.Equal("done\n", Output("""
            Graphics3D 320,240,0,2
            cam=CreateCamera() : PositionEntity cam,0,3,-6 : PointEntity cam,CreatePivot()
            floor=CreateCube() : ScaleEntity floor,5,0.1,5 : c=CreateCube() : PositionEntity c,0,1.5,0
            sun=CreateLight() : LightShadows sun,1
            spot=CreateLight(3) : PositionEntity spot,0,4,0 : RotateEntity spot,90,0,0 : LightShadows spot,1
            RenderWorld
            FreeEntity sun : FreeEntity spot
            RenderWorld
            Print "done"
            """));

    [Fact]
    public void A_freed_shadow_light_is_Entity_does_not_exist() =>
        Assert.Equal("Entity does not exist", Fails("""
            Graphics3D 320,240,0,2
            l=CreateLight() : LightShadows l,1 : FreeEntity l
            LightShadowSize l,256
            """));

    [Fact]
    public void ClearWorld_with_shadow_lights_then_RenderWorld_draws() =>
        Assert.Equal("done\n", Output("""
            Graphics3D 320,240,0,2
            For k=1 To 2
                cam=CreateCamera() : PositionEntity cam,0,3,-6 : PointEntity cam,CreatePivot()
                floor=CreateCube() : ScaleEntity floor,5,0.1,5 : c=CreateCube() : PositionEntity c,0,1.5,0
                For t=1 To 3 : l=CreateLight(t) : PositionEntity l,t,3,0 : RotateEntity l,90,0,0 : LightShadows l,1 : Next
                RenderWorld
                ClearWorld
                RenderWorld
            Next
            Print "done"
            """));

    [Fact]
    public void RenderCamera_into_a_1x1_texture_with_shadows_on_draws() =>
        Assert.Equal("done\n", Output("""
            Graphics3D 320,240,0,2
            cam=CreateCamera() : PositionEntity cam,0,3,-6 : PointEntity cam,CreatePivot()
            floor=CreateCube() : ScaleEntity floor,5,0.1,5 : c=CreateCube() : PositionEntity c,0,1.5,0
            For t=1 To 3 : l=CreateLight(t) : PositionEntity l,t,3,0 : RotateEntity l,90,0,0 : LightShadows l,1 : Next
            tex=CreateTexture(1,1)
            RenderCamera cam,tex
            RenderWorld
            RenderCamera cam,tex
            Print "done"
            """));
}

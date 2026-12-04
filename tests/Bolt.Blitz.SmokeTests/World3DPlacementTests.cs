using System.Globalization;
using Bolt.Scene;

namespace Bolt.Blitz.SmokeTests;

/// <summary>
/// MirrorEntity and CopyEntityInstance (Milestone 5, Bolt's own commands; there is no real Blitz3D to compare with): where
/// MirrorEntity puts the entity, its errors and its NaN rule; the handles CopyEntityInstance gives and what instances share;
/// and the plan's Review Focus 2 (the surface freed after MirrorEntity; the original of 200 instances freed; every member
/// freed; ClearWorld with instances alive; copies and instances of an instance). The maths in detail is in Bolt.Tests'
/// MirrorOfTests and InstanceTests; the pictures are the effect scenes <c>mirrorentity.bb</c> and <c>instances.bb</c>
/// (<see cref="World3DEffectSceneTests"/>).
/// </summary>
[Collection(WindowCollection.Name)]
[Trait("Category", "Gpu")]
public sealed class World3DPlacementTests
{
    public static class Probes
    {
        /// <summary>The handle of the camera's clip surface, 0 for none.</summary>
        [BlitzCommand] public static int ProbeClipSurface(BlitzRuntime runtime, int camera)
        {
            var state = Blitz3DState.Of(runtime);
            return state.Camera(camera).ClipSurface is { } surface ? state.HandleOf(surface) : 0;
        }

        /// <summary>1 when MirrorEntity left the mark on the entity.</summary>
        [BlitzCommand] public static int ProbeMirrored(BlitzRuntime runtime, int entity) =>
            Blitz3DState.Of(runtime).Entity(entity).IsMirrored ? 1 : 0;

        /// <summary>The model's colour as $RRGGBB.</summary>
        [BlitzCommand] public static int ProbeColor(BlitzRuntime runtime, int entity)
        {
            var c = Blitz3DState.Of(runtime).Model(entity).Color;
            return (c.R << 16) | (c.G << 8) | c.B;
        }

        /// <summary>1 when the model shares its drawing with instances.</summary>
        [BlitzCommand] public static int ProbeInstanced(BlitzRuntime runtime, int entity) =>
            Blitz3DState.Of(runtime).Model(entity).IsInstanced ? 1 : 0;

        /// <summary>The mesh draw calls of the last RenderWorld.</summary>
        [BlitzCommand] public static int ProbeDrawCalls(BlitzRuntime runtime) => Blitz3DState.Of(runtime).World.DrawCallsLastRender;

        /// <summary>How many GPU objects are alive.</summary>
        [BlitzCommand] public static int ProbeLiveResources(BlitzRuntime runtime) => Diagnostics.LiveGraphicsResources;
    }

    static string Output(string source) => GraphicsRun.Run(source, null, typeof(Probes)).Output;

    /// <summary>The program's output and what it wrote to the debug log (standard error).</summary>
    static (string Output, string Log) OutputAndLog(string source, bool debug = true)
    {
        var log = new StringWriter { NewLine = "\n" };
        var previous = Console.Error;
        GraphicsRun.OnGpu(() => Console.SetError(log));
        try
        {
            return (GraphicsRun.RunWithOptions(o => o.Debug = debug, source, typeof(Probes)).Output, log.ToString());
        }
        finally
        {
            GraphicsRun.OnGpu(() => Console.SetError(previous));
        }
    }

    /// <summary>Each line of <paramref name="actual"/> holds the numbers of the same line of
    /// <paramref name="expected"/>, within 1e-4 (relative above 1).</summary>
    static void Numbers(string expected, string actual)
    {
        var e = expected.Trim().Split('\n');
        var a = actual.Replace("\r\n", "\n").Trim().Split('\n');
        Assert.True(e.Length == a.Length, $"expected {e.Length} lines, got:\n{actual}");
        for (var n = 0; n < e.Length; n++)
        {
            var ev = e[n].Trim().Split(' ').Select(s => float.Parse(s, CultureInfo.InvariantCulture)).ToArray();
            var av = a[n].Trim().Split(' ').Select(s => float.Parse(s, CultureInfo.InvariantCulture)).ToArray();
            Assert.True(ev.Length == av.Length, $"line {n + 1}: expected [{e[n]}], got [{a[n]}]");
            for (var i = 0; i < ev.Length; i++)
                Assert.True(MathF.Abs(ev[i] - av[i]) <= 1e-4f * MathF.Max(1, MathF.Abs(ev[i])),
                    $"line {n + 1}: expected [{e[n]}], got [{a[n]}]");
        }
    }

    // ----- MirrorEntity -----

    /// <summary>A camera turned (30, 40, 0) at (1, 2, 3), mirrored in a level surface at y = 0.5: the image is at
    /// (1, -1, 3), its angles (-30, 40, 0), its scale's Y negative, and it carries the mark. A pivot under a moved parent
    /// lands at the same world place.</summary>
    [Fact]
    public void MirrorEntity_places_the_entity_at_the_mirror_image() => Numbers("""
        1 -1 3
        -30 40 0
        1
        1 -1 3
        """, Output("""
        Graphics3D 320,240,0,2
        cam=CreateCamera() : PositionEntity cam,1,2,3 : RotateEntity cam,30,40,0
        floor=CreatePivot() : PositionEntity floor,7,0.5,-2
        cam2=CreateCamera()
        MirrorEntity cam2,cam,floor
        Print EntityX(cam2,1)+" "+EntityY(cam2,1)+" "+EntityZ(cam2,1)
        Print EntityPitch(cam2,1)+" "+EntityYaw(cam2,1)+" "+EntityRoll(cam2,1)
        Print ProbeMirrored(cam2)
        p=CreatePivot() : PositionEntity p,5,6,7 : TurnEntity p,0,30,0
        e=CreatePivot(p)
        MirrorEntity e,cam,floor
        Print EntityX(e,1)+" "+EntityY(e,1)+" "+EntityZ(e,1)
        """));

    /// <summary>The source may be the entity itself: it is mirrored in place.</summary>
    [Fact]
    public void An_entity_may_be_its_own_source() => Numbers("""
        0 -2 0
        """, Output("""
        Graphics3D 320,240,0,2
        e=CreatePivot() : PositionEntity e,0,2,0
        floor=CreatePivot()
        MirrorEntity e,e,floor
        Print EntityX(e,1)+" "+EntityY(e,1)+" "+EntityZ(e,1)
        """));

    [Theory]
    [InlineData("MirrorEntity 999,src,floor", "Entity does not exist")]
    [InlineData("MirrorEntity e,999,floor", "Entity does not exist")]
    [InlineData("MirrorEntity e,src,999", "Entity does not exist")]
    [InlineData("MirrorEntity e,999,0", "Entity does not exist")]
    [InlineData("FreeEntity e : MirrorEntity e,src,floor", "Entity does not exist")]
    [InlineData("FreeEntity src : MirrorEntity e,src,floor", "Entity does not exist")]
    [InlineData("FreeEntity floor : MirrorEntity e,src,floor", "Entity does not exist")]
    [InlineData("MirrorEntity e,src,e", "MirrorEntity: an entity cannot be mirrored in itself")]
    [InlineData("MirrorEntity e,e,e", "MirrorEntity: an entity cannot be mirrored in itself")]
    public void MirrorEntity_errors_in_both_modes(string line, string message)
    {
        var source = "Graphics3D 320,240,0,2\ne=CreateCamera()\nsrc=CreatePivot()\nfloor=CreatePivot()\n" + line;
        Assert.Equal(message, GraphicsRun.Fails(source).BlitzMessage);
        var release = Assert.Throws<BlitzRuntimeException>(() => GraphicsRun.RunWithOptions(o => o.Debug = false, source));
        Assert.Equal(message, release.BlitzMessage);
    }

    [Fact]
    public void Without_Graphics3D_there_is_no_entity() =>
        Assert.Equal("Entity does not exist", GraphicsRun.Fails("Graphics 160,120,0,2\nMirrorEntity 1,2,3").BlitzMessage);

    /// <summary>A surface scaled to 0 on an axis has no plane: the entity stays as it was, and the debug log says so once
    /// (in debug mode only).</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_degenerate_mirror_leaves_the_entity_alone_and_warns_once_in_debug_mode(bool debug)
    {
        var (output, log) = OutputAndLog("""
            Graphics3D 320,240,0,2
            cam=CreateCamera() : PositionEntity cam,1,2,3
            floor=CreatePivot() : ScaleEntity floor,1,0,1
            e=CreatePivot() : PositionEntity e,4,5,6 : RotateEntity e,10,20,30
            MirrorEntity e,cam,floor
            MirrorEntity e,cam,floor
            Print EntityX(e,1)+" "+EntityY(e,1)+" "+EntityZ(e,1)
            Print EntityPitch(e,1)+" "+EntityYaw(e,1)+" "+EntityRoll(e,1)
            Print ProbeMirrored(e)
            zero#=0 : src=CreatePivot() : PositionEntity src,0,0/zero,0
            ok=CreatePivot()
            MirrorEntity e,src,ok
            Print EntityX(e,1)+" "+EntityY(e,1)+" "+EntityZ(e,1)
            """, debug);
        Numbers("4 5 6\n10 20 30\n0\n4 5 6", output);
        var lines = log.Split('\n').Where(l => l.StartsWith("MirrorEntity", StringComparison.Ordinal)).ToArray();
        if (debug)
            Assert.Equal(["MirrorEntity produced NaN: the surface, the source or an entity above the entity is scaled to 0 on an axis, or a position is not a number"], lines);
        else
            Assert.Empty(lines);
    }

    /// <summary>Review Focus 2: the surface freed after MirrorEntity. The mirrored camera keeps its last place, the camera
    /// whose clip surface it was stops clipping, and both render.</summary>
    [Fact]
    public void The_surface_freed_after_MirrorEntity_leaves_the_camera_where_it_was() => Numbers("""
        0 -2 -5
        0
        1
        """, Output("""
        Graphics3D 320,240,0,2
        cam=CreateCamera() : PositionEntity cam,0,2,-5
        cube=CreateCube()
        floor=CreatePivot()
        cam2=CreateCamera() : CameraViewport cam2,0,0,64,64
        tex=CreateTexture(64,64)
        MirrorEntity cam2,cam,floor
        CameraClipPlane cam2,floor
        RenderCamera cam2,tex
        FreeEntity floor
        RenderCamera cam2,tex
        RenderWorld
        Print EntityX(cam2,1)+" "+EntityY(cam2,1)+" "+EntityZ(cam2,1)
        Print ProbeClipSurface(cam2)
        Print ProbeMirrored(cam2)
        """));

    // ----- CopyEntityInstance -----

    /// <summary>The instance's handle, shared colour, own place, EntityClass; children get handles and are instances
    /// too; the parent argument.</summary>
    [Fact]
    public void CopyEntityInstance_gives_a_handle_of_an_instance_of_the_whole_hierarchy() =>
        Assert.Equal("""
            1 Mesh 1 1
            FF0000 FF0000
            0.0 3.0
            1 Mesh 1 Pivot
            00FF00
            1 1
            Sprite Pivot

            """.ReplaceLineEndings("\n"), Output("""
            Graphics3D 320,240,0,2
            m=CreateCube() : EntityColor m,255,0,0
            c=CreateSphere(8,m) : NameEntity c,"kid" : EntityColor c,0,0,255
            i=CopyEntityInstance(m)
            Print (i<>0 And i<>m)+" "+EntityClass(i)+" "+ProbeInstanced(i)+" "+ProbeInstanced(m)
            PositionEntity i,0,3,0
            Print Right(Hex(ProbeColor(i)),6)+" "+Right(Hex(ProbeColor(m)),6)
            Print EntityY(m)+" "+EntityY(i)
            k=GetChild(i,1)
            Print CountChildren(i)+" "+EntityClass(k)+" "+ProbeInstanced(k)+" "+EntityClass(CopyEntityInstance(CreatePivot()))
            EntityColor k,0,255,0
            Print Right(Hex(ProbeColor(c)),6)
            p=CreatePivot()
            j=CopyEntityInstance(m,p)
            Print (GetParent(j)=p)+" "+(FindChild(j,"kid")<>0)
            Print EntityClass(CopyEntityInstance(CreateSprite()))+" "+EntityClass(CopyEntityInstance(CreateCamera()))
            """));

    [Theory]
    [InlineData("x=CopyEntityInstance(999)", "Entity does not exist")]
    [InlineData("x=CopyEntityInstance(999,999)", "Entity does not exist")]
    [InlineData("x=CopyEntityInstance(m,999)", "Parent entity does not exist")]
    [InlineData("FreeEntity m : x=CopyEntityInstance(m)", "Entity does not exist")]
    [InlineData("p=CreatePivot() : FreeEntity p : x=CopyEntityInstance(m,p)", "Parent entity does not exist")]
    public void CopyEntityInstance_errors_as_CopyEntity(string line, string message)
    {
        var source = "Graphics3D 320,240,0,2\nm=CreateCube()\n" + line;
        Assert.Equal(message, GraphicsRun.Fails(source).BlitzMessage);
        Assert.Equal(message, GraphicsRun.Fails(source.Replace("CopyEntityInstance", "CopyEntity")).BlitzMessage);
    }

    /// <summary>A model with bones gives an ordinary copy; the engine's warning reaches the debug log once.</summary>
    [Fact]
    public void An_animated_source_gives_a_copy_and_one_debug_warning()
    {
        var folder = Path.Combine(Path.GetTempPath(), "bolt-p5-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            File.Copy(Recordings.Loading(Path.Combine("b3d", "bend.b3d")), Path.Combine(folder, "bend.b3d"));
            var source = $"""
                Graphics3D 320,240,0,2
                ChangeDir "{folder}"
                a=LoadAnimMesh("bend.b3d")
                i=CopyEntityInstance(a)
                j=CopyEntityInstance(a)
                Print (i<>0)+" "+EntityClass(i)+" "+EntityClass(a)
                """;
            var (output, log) = OutputAndLog(source);
            var (copyOutput, _) = OutputAndLog(source.Replace("CopyEntityInstance", "CopyEntity"));
            Assert.Equal(copyOutput, output);
            var lines = log.Split('\n').Where(l => l.Contains("bones", StringComparison.Ordinal)).ToArray();
            Assert.Single(lines);
            Assert.StartsWith("An instance of a model with bones is an ordinary copy", lines[0]);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    /// <summary>200 instances of a red cube in a grid in front of the camera; the original behind it. <c>{0}</c> is
    /// where the test goes on.</summary>
    const string Grid = """
        Graphics3D 320,240,0,2
        Global cam=CreateCamera() : PositionEntity cam,0,0,-40
        orig=CreateCube() : EntityFX orig,1 : EntityColor orig,255,0,0 : PositionEntity orig,0,0,-100
        Dim inst(199)
        For n=0 To 199
            inst(n)=CopyEntityInstance(orig)
            PositionEntity inst(n),(n Mod 20)*2.5-23.75,(n/20)*2.5-11.25,0
        Next
        Function Pixel$(e)
            CameraProject cam,EntityX(e,1),EntityY(e,1),EntityZ(e,1)
            Return Right(Hex(ReadPixel(ProjectedX(),ProjectedY())),6)
        End Function

        """;

    /// <summary>Review Focus 2: the original of 200 instances freed; the survivors render with one draw call, and
    /// EntityColor on one of them colours all of them.</summary>
    [Fact]
    public void The_original_of_200_instances_freed_leaves_them_drawn_and_shared() =>
        Assert.Equal("FF0000 FF0000 1\nFF0000 1\n00FF00 00FF00 1\n", Output(Grid + """
            RenderWorld
            Print Pixel(inst(0))+" "+Pixel(inst(199))+" "+ProbeDrawCalls()
            FreeEntity orig
            RenderWorld
            Print Pixel(inst(57))+" "+ProbeDrawCalls()
            EntityColor inst(123),0,255,0
            RenderWorld
            Print Pixel(inst(0))+" "+Pixel(inst(199))+" "+ProbeDrawCalls()
            """));

    /// <summary>Per instance: a hidden instance is not drawn, the others are; HideEntity on the original hides only it.</summary>
    [Fact]
    public void Hiding_is_per_instance() =>
        Assert.Equal("FF0000 000000 FF0000\n", Output(Grid + """
            PositionEntity orig,0,0,0 : HideEntity orig
            HideEntity inst(57)
            RenderWorld
            Print Pixel(inst(56))+" "+Pixel(inst(57))+" "+Pixel(inst(58))
            """));

    /// <summary>Review Focus 2: FreeEntity on every member releases the shared mesh and its texture: the GPU objects alive
    /// are as many as before the model was made. The first pass makes what stays for later renders (shader programs, the
    /// instance buffer); the second is measured. Nothing is printed before the end: Print makes the font's GPU objects.</summary>
    [Fact]
    public void Freeing_every_member_releases_the_mesh_and_the_textures() =>
        Assert.Equal("1 1\n0\n", Output("""
            Graphics3D 320,240,0,2
            cam=CreateCamera() : PositionEntity cam,0,0,-40
            Dim inst(199)
            For pass=1 To 2
                a=ProbeLiveResources()
                tex=CreateTexture(32,32)
                orig=CreateCube() : EntityTexture orig,tex
                FreeTexture tex
                For n=0 To 199
                    inst(n)=CopyEntityInstance(orig)
                    PositionEntity inst(n),(n Mod 20)*2.5-23.75,(n/20)*2.5-11.25,0
                Next
                RenderWorld
                drawn=ProbeLiveResources()>a
                FreeEntity orig
                RenderWorld
                kept=ProbeLiveResources()>a
                For n=0 To 199 : FreeEntity inst(n) : Next
                RenderWorld
            Next
            remaining=ProbeLiveResources()-a
            Print drawn+" "+kept
            Print remaining
            """));

    /// <summary>Review Focus 2: ClearWorld with instances alive forgets them all; new instances work afterwards.</summary>
    [Fact]
    public void ClearWorld_with_instances_alive() =>
        Assert.Equal("FF0000 1 Mesh\n", Output(Grid + """
            RenderWorld
            ClearWorld
            RenderWorld
            cam=CreateCamera() : PositionEntity cam,0,0,-40
            orig=CreateCube() : EntityFX orig,1 : EntityColor orig,255,0,0 : PositionEntity orig,0,0,-100
            i=CopyEntityInstance(orig) : PositionEntity i,0,0,0
            RenderWorld
            Print Pixel(i)+" "+ProbeDrawCalls()+" "+EntityClass(i)
            """));

    [Fact]
    public void A_handle_of_an_instance_after_ClearWorld_does_not_exist() =>
        Assert.Equal("Entity does not exist", GraphicsRun.Fails(Grid + "ClearWorld\nEntityColor inst(5),1,2,3", typeof(Probes)).BlitzMessage);

    /// <summary>Review Focus 2: CopyEntity of an instance is an ordinary copy (its colour its own); CopyEntityInstance of
    /// an instance is another instance of the same original.</summary>
    [Fact]
    public void A_copy_of_an_instance_is_ordinary_and_an_instance_of_it_shares() =>
        Assert.Equal("""
            0 FF0000
            0000FF 0000FF
            1 0000FF

            """.ReplaceLineEndings("\n"), Output("""
            Graphics3D 320,240,0,2
            orig=CreateCube() : EntityColor orig,255,0,0
            i=CopyEntityInstance(orig)
            c=CopyEntity(i)
            EntityColor orig,0,0,255
            Print ProbeInstanced(c)+" "+Right(Hex(ProbeColor(c)),6)
            j=CopyEntityInstance(i)
            Print Right(Hex(ProbeColor(j)),6)+" "+Right(Hex(ProbeColor(i)),6)
            FreeEntity orig : FreeEntity i
            Print ProbeInstanced(j)+" "+Right(Hex(ProbeColor(j)),6)
            """));
}

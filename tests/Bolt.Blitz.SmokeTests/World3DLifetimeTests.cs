namespace Bolt.Blitz.SmokeTests;

/// <summary>RenderWorld against the 2D pixel paths, and the lifetime of the world's GPU objects (items routed from the B1
/// review). Bolt-only: they read 3D pixels or count GPU objects.</summary>
[Collection(WindowCollection.Name)]
[Trait("Category", "Gpu")]
public sealed class World3DLifetimeTests
{
    static readonly Type Probe = typeof(LifetimeProbe);

    static string[] Lines(string output) => output.TrimEnd('\n').Split('\n');

    // ---------------------------------------------------------------- CPU writes and reads around RenderWorld

    /// <summary>WritePixel and WritePixelFast outside the camera's viewport leave the CPU copy newer than the GPU's;
    /// RenderWorld uploads it before rendering, so both written pixels and the 3D picture are there afterwards.</summary>
    [Fact]
    public void Pixels_written_on_the_CPU_before_RenderWorld_stay_beside_the_3D_picture()
    {
        var lines = Lines(GraphicsRun.Run("""
            Graphics3D 160,120,0,2
            AmbientLight 255,255,255
            cam=CreateCamera() : CameraViewport cam,40,30,80,60
            cube=CreateCube() : PositionEntity cube,0,0,4
            ClsColor 255,0,0 : Cls
            x=ReadPixel(0,0)
            WritePixel 5,5,$FF123456
            LockBuffer
            WritePixelFast 150,110,$FF654321
            UnlockBuffer
            RenderWorld
            Print Hex(ReadPixel(5,5))+" "+Hex(ReadPixel(150,110))+" "+Hex(ReadPixel(80,60))+" "+Hex(ReadPixel(42,32))+" "+Hex(ReadPixel(1,1))
            """).Output);
        Assert.Equal("FF123456 FF654321 FFFFFFFF FF000000 FFFF0000", lines[^1]);
    }

    /// <summary>After RenderWorld the 3D picture reaches images through GrabImage, through CopyRect into an image buffer,
    /// and through SaveBuffer to a BMP loaded again.</summary>
    [Fact]
    public void The_3D_picture_can_be_grabbed_copied_and_saved()
    {
        var file = Path.Combine(Path.GetTempPath(), $"bolt-3d-{Guid.NewGuid():N}.bmp");
        try
        {
            var lines = Lines(GraphicsRun.Run($"""
                Graphics3D 160,120,0,2
                AmbientLight 255,255,255
                cam=CreateCamera() : CameraViewport cam,40,30,80,60
                cube=CreateCube() : PositionEntity cube,0,0,4
                ClsColor 255,0,0 : Cls
                x=ReadPixel(0,0)
                RenderWorld
                img=CreateImage(20,20)
                GrabImage img,70,50
                a=ReadPixel(10,10,ImageBuffer(img))
                img2=CreateImage(20,20)
                CopyRect 70,50,20,20,0,0,BackBuffer(),ImageBuffer(img2)
                b=ReadPixel(10,10,ImageBuffer(img2))
                SaveBuffer BackBuffer(),"{file}"
                img3=LoadImage("{file}")
                c=ReadPixel(80,60,ImageBuffer(img3))
                d=ReadPixel(42,32,ImageBuffer(img3))
                e=ReadPixel(1,1,ImageBuffer(img3))
                Print Hex(a)+" "+Hex(b)+" "+Hex(c)+" "+Hex(d)+" "+Hex(e)
                """).Output);
            Assert.Equal("FFFFFFFF FFFFFFFF FFFFFFFF FF000000 FFFF0000", lines[^1]);
        }
        finally
        {
            File.Delete(file);
        }
    }

    // ---------------------------------------------------------------- Print's scroll and depth

    /// <summary>Print's scroll swaps the display's render target; the target swapped in has its depth cleared, so a
    /// camera that does not clear depth still draws a cube farther than one drawn before the scroll (into either target:
    /// an odd and an even number of scrolls).</summary>
    [Theory]
    [InlineData(20)]
    [InlineData(21)]
    public void After_Print_scrolled_a_camera_that_does_not_clear_depth_still_draws(int prints)
    {
        var lines = Lines(GraphicsRun.Run($"""
            Graphics3D 160,120,0,2
            AmbientLight 255,255,255
            cam=CreateCamera()
            CameraClsMode cam,True,False
            cube=CreateCube() : PositionEntity cube,0,0,3
            RenderWorld
            For i=1 To 3 : Print i : Next
            RenderWorld
            For i=1 To {prints} : Print i : Next
            PositionEntity cube,0,0,8
            EntityColor cube,0,255,0
            RenderWorld
            Print Hex(ReadPixel(80,60))
            """).Output);
        Assert.Equal("FF00FF00", lines[^1]);
    }

    // ---------------------------------------------------------------- GPU objects freed

    static int Live()
    {
        var count = 0;
        GraphicsRun.OnGpu(() => count = Diagnostics.LiveGraphicsResources);
        return count;
    }

    const string Scene = """
        Graphics3D 160,120,0,2
        cam=CreateCamera()
        For i=1 To 5
            c=CreateCube() : PositionEntity c,i,0,8
            l=CreateLight()
        Next
        AntiAlias 1
        RenderWorld
        img=CreateImage(16,16)
        GrabImage img,0,0
        For i=1 To 20 : Print i : Next
        RenderWorld

        """;

    /// <summary>The world's GPU objects (meshes, the renderer, the antialiasing target) and the 2D ones are freed when the
    /// program ends, when it stops with a runtime error, and when End stops it inside a loop.</summary>
    [Theory]
    [InlineData("ends")]
    [InlineData("error")]
    [InlineData("End in a loop")]
    public void The_GPU_objects_of_the_world_are_freed_when_the_run_ends(string how)
    {
        GraphicsRun.Run(Scene);   // anything made once per process is made by now
        var before = Live();
        switch (how)
        {
            case "ends":
                GraphicsRun.Run(Scene);
                break;
            case "error":
                Assert.Equal("Entity does not exist", GraphicsRun.Fails(Scene + "PositionEntity 12345,0,0,0").BlitzMessage);
                break;
            default:
                GraphicsRun.Run(Scene + """
                    n=0
                    While True
                        RenderWorld : Flip 0
                        n=n+1
                        If n=3 Then End
                    Wend
                    """);
                break;
        }
        Assert.Equal(before, Live());
    }

    /// <summary>When the display-closing hook throws, the 2D cleanup still runs (images, the display, fonts) and the
    /// hook's exception is raised afterwards.</summary>
    [Fact]
    public void A_display_closing_hook_that_throws_does_not_leak_the_2D_resources()
    {
        GraphicsRun.Run(Scene);
        var before = Live();
        var error = Assert.Throws<InvalidOperationException>(() => GraphicsRun.Run(Scene + "ProbeThrowOnClose()", null, Probe));
        Assert.Equal("closing hook failed", error.Message);
        Assert.Equal(before, Live());
    }

    /// <summary>When disposing the graphics throws (a display-closing hook), the run's other states are still released:
    /// a file the program left open is closed.</summary>
    [Fact]
    public void A_display_closing_hook_that_throws_still_closes_open_files()
    {
        var path = Path.Combine(Path.GetTempPath(), $"bolt-close-{Guid.NewGuid():N}.txt");
        try
        {
            var error = Assert.Throws<InvalidOperationException>(() =>
                GraphicsRun.Run(Scene + $"f=WriteFile(\"{path}\")\nWriteLine f,\"x\"\nProbeThrowOnClose()", null, Probe));
            Assert.Equal("closing hook failed", error.Message);
            using var reopened = File.Open(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None);   // closed by the run
        }
        finally
        {
            File.Delete(path);
        }
    }

    // ---------------------------------------------------------------- small checks

    /// <summary>BlitzSurface.SwapTarget takes only a target of the surface's size and depth.</summary>
    [Fact]
    public void A_swapped_in_target_must_have_the_surfaces_depth() =>
        Assert.Equal("1\n", GraphicsRun.Run("Graphics3D 160,120,0,2\nPrint ProbeSwapWithoutDepth()", null, Probe).Output);

    /// <summary>FreeEntity forgets the surface handles of the meshes it frees (CreateSurface, GetSurface, FindSurface),
    /// so a program that makes and frees a mesh every frame does not grow; a surface still shared by a copy keeps its
    /// handle until the copy goes.</summary>
    [Fact]
    public void FreeEntity_forgets_the_surface_handles_of_the_meshes_it_frees()
    {
        var (_, output) = GraphicsRun.Run("""
            Graphics3D 160,120,0,2
            b=CreateBrush()
            n0=ProbeHandleCount()
            For k=1 To 1000
                p=CreatePivot()
                m=CreateMesh(p) : s=CreateSurface(m) : AddVertex s,0,0,0
                s2=CreateSurface(m,b) : t=GetSurface(m,2) : u=FindSurface(m,b)
                FreeEntity p
            Next
            Print ProbeHandleCount()-n0
            m=CreateMesh() : s=CreateSurface(m) : c=CopyEntity(m)
            FreeEntity m
            Print ProbeKnown(s)+" "+CountVertices(s)
            FreeEntity c
            Print ProbeKnown(s)
            """, null, Probe);
        Assert.Equal("0\n1 0\n0\n", output);
    }

    /// <summary>A parent handle whose entity was freed some other way than FreeEntity is forgotten, as
    /// Blitz3DState.Entity forgets one.</summary>
    [Fact]
    public void A_freed_parent_handle_is_forgotten()
    {
        var (_, output) = GraphicsRun.Run("""
            Graphics3D 160,120,0,2
            p=CreatePivot()
            ProbeFreeQuietly(p)
            Print ProbeKnown(p)
            Print ProbeTryParent(p)
            Print ProbeKnown(p)
            """, null, Probe);
        Assert.Equal("1\nParent entity does not exist\n0\n", output);
    }
}

/// <summary>Commands that reach inside the runtime for the lifetime tests.</summary>
public static class LifetimeProbe
{
    /// <summary>Adds a display-closing hook that throws (after Blitz3DState's, which was added by Graphics3D).</summary>
    [BlitzCommand] public static void ProbeThrowOnClose(BlitzRuntime runtime) =>
        runtime.Graphics.DisplayClosing += () => throw new InvalidOperationException("closing hook failed");

    /// <summary>1 when SwapTarget refuses a target of the right size without the display's depth buffer.</summary>
    [BlitzCommand] public static int ProbeSwapWithoutDepth(BlitzRuntime runtime)
    {
        var surface = runtime.Graphics.Display.Surface;
        using var target = RenderTarget.Create(surface.Width, surface.Height, depth: !surface.HasDepth);
        try
        {
            surface.SwapTarget(surface.SwapTarget(target));   // taken: put the display's own target back
            return 0;
        }
        catch (ArgumentException)
        {
            return 1;
        }
    }

    /// <summary>Frees an entity in the world layer only, leaving its handle as a freed parent would.</summary>
    [BlitzCommand] public static void ProbeFreeQuietly(BlitzRuntime runtime, int entity)
    {
        runtime.Graphics.PrepareToFree();
        Blitz3DState.Of(runtime).Entity(entity).Free();
    }

    [BlitzCommand] public static int ProbeHandleCount(BlitzRuntime runtime) => runtime.Handles.All<object>().Count();

    [BlitzCommand] public static int ProbeKnown(BlitzRuntime runtime, int handle) =>
        runtime.Handles.TryGet<object>(handle, out _) ? 1 : 0;

    [BlitzCommand] public static string ProbeTryParent(BlitzRuntime runtime, int handle)
    {
        try
        {
            Blitz3DState.Of(runtime).Parent(handle);
            return "found";
        }
        catch (BlitzRuntimeException e)
        {
            return e.BlitzMessage;
        }
    }
}

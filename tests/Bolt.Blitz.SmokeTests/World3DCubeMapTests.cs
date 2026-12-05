using System.Runtime.CompilerServices;
using Bolt.SmokeTests;

namespace Bolt.Blitz.SmokeTests;

/// <summary>Cube maps through the Blitz commands (Milestone 3 task B5): texture flag 128, SetCubeFace, SetCubeMode and
/// the texture buffer of a cube texture, which addresses the selected face. Outputs compared with the oracle
/// (<see cref="GraphicsRun.Output"/>) are numbers a program reads back and were confirmed on Blitz3D 1.98
/// (BOLT_ORACLE=1). Error texts, the debug log and the 3D picture are Bolt-only.
///
/// Real Blitz3D 1.98 on the reference machine leaves a texture black when CopyRect copies the back buffer into it unless
/// the texture has flag 256 (video memory), as the manual's SetCubeFace example uses; the CopyRect programs compared with
/// it use 1+128+256.</summary>
[Collection(WindowCollection.Name)]
[Trait("Category", "Gpu")]
public sealed class World3DCubeMapTests
{
    static string Folder([CallerFilePath] string thisFile = "") => Path.Combine(Path.GetDirectoryName(thisFile)!, "World3DCubeMap");

    static string[] Lines(string output) => output.TrimEnd('\n').Split('\n');

    /// <summary>A 24-bit BMP of <paramref name="width"/> x <paramref name="height"/> whose pixel (x, y) (top row first) is
    /// <paramref name="rgb"/>(x, y) as $RRGGBB, written to a temporary folder.</summary>
    static string Bmp(string name, int width, int height, Func<int, int, int> rgb)
    {
        var dir = Path.Combine(Path.GetTempPath(), "bolt-b5-cubes");
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, name);
        var stride = (width * 3 + 3) & ~3;
        var data = new byte[54 + stride * height];
        void U32(int at, int v) => BitConverter.TryWriteBytes(data.AsSpan(at, 4), v);
        data[0] = (byte)'B'; data[1] = (byte)'M';
        U32(2, data.Length); U32(10, 54); U32(14, 40); U32(18, width); U32(22, height);
        data[26] = 1; data[28] = 24; U32(34, stride * height);
        for (var y = 0; y < height; y++)
            for (var x = 0; x < width; x++)
            {
                var c = rgb(x, y);
                var at = 54 + (height - 1 - y) * stride + x * 3;
                data[at] = (byte)c; data[at + 1] = (byte)(c >> 8); data[at + 2] = (byte)(c >> 16);
            }
        File.WriteAllBytes(path, data);
        return path;
    }

    /// <summary>Six 16x16 squares in a row: square k is $10*(k+1) red, with a white pixel at (1, 2) of the square as a
    /// marker of its orientation.</summary>
    static string Strip(string name, int width, int height) =>
        Bmp(name, width, height, (x, y) => x % height == 1 && y == 2 ? 0xFFFFFF : (0x10 * (x / height + 1)) << 16);

    // ----- sizes and loading (numbers, compared with real Blitz3D) -----

    static string SizesProgram => $"""
        Graphics3D 320,240,0,2
        t=CreateTexture(32,32,1+128)
        Print TextureWidth(t)+" "+TextureHeight(t)
        t=CreateTexture(20,20,1+128)
        Print TextureWidth(t)+" "+TextureHeight(t)
        t=CreateTexture(64,64,128,2)
        Print TextureWidth(t)+" "+TextureHeight(t)+" "+(TextureBuffer(t,1)<>0)
        l=LoadTexture("{Strip("strip96.bmp", 96, 16)}",1+128)
        Print TextureWidth(l)+" "+TextureHeight(l)
        For f=0 To 5
            SetCubeFace l,f
            Print Hex(ReadPixel(0,0,TextureBuffer(l)))+" "+Hex(ReadPixel(1,2,TextureBuffer(l)))
        Next
        l=LoadTexture("{Strip("strip120.bmp", 120, 20)}",1+128)
        Print TextureWidth(l)+" "+TextureHeight(l)
        b=LoadBrush("{Strip("strip96b.bmp", 96, 16)}",1+128)
        Print TextureWidth(GetBrushTexture(b))
        Print LoadTexture("{Strip("wide100.bmp", 100, 16)}",1+128)
        Print LoadTexture("{Strip("tall96.bmp", 96, 32)}",1+128)
        Print LoadTexture("{Strip("square16.bmp", 16, 16)}",1+128)
        Print LoadAnimTexture("{Strip("wide100b.bmp", 100, 16)}",1+128,16,16,0,2)
        """;

    /// <summary>Compatibility on (the default): sides rounded up to powers of two; a loaded strip of six squares gives
    /// one face per square, the same way round (marker at (1,2)); a file that is not six squares in a row gives 0.</summary>
    [Fact]
    public void Cube_texture_sizes_and_loads_are_Blitz3Ds() =>
        Assert.Equal("""
            32 32
            32 32
            64 64 1
            16 16
            FF100000 FFFFFFFF
            FF200000 FFFFFFFF
            FF300000 FFFFFFFF
            FF400000 FFFFFFFF
            FF500000 FFFFFFFF
            FF600000 FFFFFFFF
            32 32
            16
            0
            0
            0
            0

            """.ReplaceLineEndings("\n"), GraphicsRun.Output(SizesProgram));

    /// <summary>Compatibility off (Bolt only): the sizes asked for.</summary>
    [Fact]
    public void Cube_texture_sizes_are_as_asked_without_compatibility_mode()
    {
        var lines = Lines(GraphicsRun.RunWithOptions(o => o.Compatibility3D = false, SizesProgram).Output);
        Assert.Equal("32 32", lines[0]);
        Assert.Equal("20 20", lines[1]);
        Assert.Equal("20 20", lines[10]);
    }

    // ----- the texture buffer of a cube texture (numbers, compared with real Blitz3D) -----

    /// <summary>TextureBuffer of a cube texture is one buffer whose pixels follow SetCubeFace (gxcanvas.cpp setCubeFace
    /// changes the canvas's surface): the handle stays the same, a buffer made current once writes into whichever face is
    /// selected, the origin and viewport set on it survive a face change, and the six-CopyRect loop of the manual's
    /// SetCubeFace example fills each face from the back buffer. Frames other than 0 have buffers of their own.</summary>
    [Fact]
    public void The_texture_buffer_addresses_the_selected_face() =>
        Assert.Equal("""
            1 1
            FF000010 FF000010
            FF000011 FF000011
            FF000012 FF000012
            FF000013 FF000013
            FF000014 FF000014
            FF000015 FF000015
            FF00141E FFFFFFFF FF00141E
            FF0A151E FFFFFFFF FF0A151E
            FF14161E FFFFFFFF FF14161E
            FF1E171E FFFFFFFF FF1E171E
            FF28181E FFFFFFFF FF28181E
            FF32191E FFFFFFFF FF32191E
            FFFF0000 FF28181E FF28181E
            FF14161E FF14161E
            1
            1

            """.ReplaceLineEndings("\n"), GraphicsRun.Output("""
            Graphics3D 320,240,0,2
            t=CreateTexture(32,32,1+128+256)
            h0=TextureBuffer(t)
            SetCubeFace t,3
            h3=TextureBuffer(t)
            Print (h0=h3)+" "+(h0<>0)
            SetBuffer TextureBuffer(t)
            For f=0 To 5
                SetCubeFace t,f
                WritePixel 1,2,$FF000010+f
            Next
            For f=0 To 5
                SetCubeFace t,f
                Print Hex(ReadPixel(1,2))+" "+Hex(ReadPixel(1,2,h0))
            Next
            SetBuffer BackBuffer()
            For f=0 To 5
                ClsColor 10*f,20+f,30 : Cls
                Color 255,255,255 : Plot 3,4
                SetCubeFace t,f
                CopyRect 0,0,32,32,0,0,BackBuffer(),TextureBuffer(t)
            Next
            For f=0 To 5
                SetCubeFace t,f
                Print Hex(ReadPixel(0,0,TextureBuffer(t)))+" "+Hex(ReadPixel(3,4,TextureBuffer(t)))+" "+Hex(ReadPixel(1,2,TextureBuffer(t)))
            Next
            SetCubeFace t,2
            SetBuffer TextureBuffer(t)
            Origin 2,2 : Viewport 0,0,16,16
            SetCubeFace t,4
            Color 255,0,0 : Plot 1,1 : Plot 20,20
            SetBuffer TextureBuffer(t)
            Print Hex(ReadPixel(3,3))+" "+Hex(ReadPixel(22,22))+" "+Hex(ReadPixel(1,1))
            SetCubeFace t,2
            Print Hex(ReadPixel(3,3))+" "+Hex(ReadPixel(22,22))
            Print (TextureBuffer(t,0)=h0)
            t2=CreateTexture(32,32,1+128,2)
            Print (TextureBuffer(t2,0)<>TextureBuffer(t2,1))
            """));

    /// <summary>The buffer of a cube texture's frame above 0 is its own buffer and addresses that frame's forward face,
    /// whatever SetCubeFace selects for frame 0. Real Blitz3D 1.98: a pixel written into frame 1's buffer reads back
    /// there after SetCubeFace changes, and never shows in frame 0's buffer (confirmed through the oracle). The faces of
    /// frame 1 are given different colours through the engine first (no Blitz command can), so the buffer must read
    /// Forward's and write back into Forward only.</summary>
    [Fact]
    public void The_buffer_of_a_later_frame_addresses_its_forward_face() =>
        Assert.Equal("""
            FF000011 FF000011
            FFFF0000 FF00FF00
            FF000000
            FFFF0000 FF000010

            """.ReplaceLineEndings("\n"), GraphicsRun.Run("""
            Graphics3D 320,240,0,2
            t=CreateTexture(32,32,1+128,2)
            For f=0 To 5 : ProbeFillCubeFace t,1,f,$FF000010+f : Next
            b=TextureBuffer(t,1)
            Print Hex(ReadPixel(5,5,b))+" "+Hex(ProbeCubeFacePixel(t,1,1,5,5))
            WritePixel 0,0,$FFFF0000,b
            SetCubeFace t,3
            WritePixel 1,0,$FF00FF00,b
            Print Hex(ReadPixel(0,0,b))+" "+Hex(ReadPixel(1,0,b))
            Print Hex(ReadPixel(0,0,TextureBuffer(t,0)))
            RenderWorld
            Print Hex(ProbeCubeFacePixel(t,1,1,0,0))+" "+Hex(ProbeCubeFacePixel(t,1,0,0,0))
            """, null, typeof(CubeProbe)).Output);

    /// <summary>LockBuffer and UnlockBuffer count on the buffer, not on the face (gxCanvas locked_cnt): a lock taken on
    /// one face and released after SetCubeFace leaves the buffer unlocked, and pixels stay right.</summary>
    [Fact]
    public void A_lock_belongs_to_the_buffer_across_face_changes() =>
        Assert.Equal("0 FF123456 FF654321\n", GraphicsRun.Run("""
            Graphics3D 320,240,0,2
            t=CreateTexture(16,16,1+128)
            b=TextureBuffer(t)
            LockBuffer b
            WritePixelFast 0,0,$FF123456,b
            SetCubeFace t,4
            WritePixelFast 0,0,$FF654321,b
            UnlockBuffer b
            l=ProbeBufferLocks(b)
            SetCubeFace t,1
            p$=Hex(ReadPixel(0,0,b))
            SetCubeFace t,4
            Print l+" "+p+" "+Hex(ReadPixel(0,0,b))
            """, null, typeof(CubeProbe)).Output);

    // ----- lifetime (Bolt only) -----

    /// <summary>A cube map's buffer that is the current buffer when its frames go (FreeTexture, ClearWorld, EndGraphics,
    /// a second Graphics3D), with a face other than the first selected and two face surfaces made: the program goes on,
    /// drawing lands on a display buffer, and the old handle is no buffer any more.</summary>
    [Theory]
    [InlineData("FreeTexture t : Rect 0,0,4,4 : RenderWorld", "1 0")]
    [InlineData("ClearWorld : Rect 0,0,4,4 : RenderWorld", "1 0")]
    [InlineData("EndGraphics : Rect 0,0,4,4", "1 0")]
    [InlineData("Graphics3D 160,120,0,2 : Rect 0,0,4,4 : cam=CreateCamera() : RenderWorld", "0 1")]
    public void A_cube_buffer_that_is_current_when_its_frames_go_gives_way_to_a_display_buffer(string ending, string current)
    {
        var program = $"""
            Graphics3D 320,240,0,2
            cam=CreateCamera()
            t=CreateTexture(16,16,1+128)
            Global tb=TextureBuffer(t)
            SetBuffer tb : Rect 0,0,4,4
            SetCubeFace t,3 : Rect 0,0,4,4
            {ending}
            Print (GraphicsBuffer()=FrontBuffer())+" "+(GraphicsBuffer()=BackBuffer())
            """;
        Assert.Equal(current + "\n", GraphicsRun.Run(program).Output);
        Assert.Equal("Buffer does not exist", GraphicsRun.Fails(program + "\nSetBuffer tb").BlitzMessage);
    }

    /// <summary>Two loads of one file share frames, and so the buffer: after FreeTexture of the texture the buffer was
    /// made through, SetCubeFace through the other still turns the same buffer to the face, drawing into it reaches that
    /// face at RenderWorld, and the first face is untouched.</summary>
    [Fact]
    public void SetCubeFace_through_a_second_texture_still_works_after_the_first_handle_was_freed() =>
        Assert.Equal("1\nFF400000 FFFFFFFF\nFF00FF00 FFFFFFFF\nFF100000\n", GraphicsRun.Run($"""
            Graphics3D 320,240,0,2
            cam=CreateCamera()
            a=LoadTexture("{Strip("strip96shared.bmp", 96, 16)}",1+128)
            b=LoadTexture("{Strip("strip96shared.bmp", 96, 16)}",1+128)
            tb=TextureBuffer(a)
            FreeTexture a
            SetCubeFace b,3
            Print TextureBuffer(b)=tb
            Print Hex(ReadPixel(0,0,tb))+" "+Hex(ReadPixel(1,2,tb))
            SetBuffer tb : Color 0,255,0 : Rect 0,0,1,1 : SetBuffer BackBuffer()
            RenderWorld
            Print Hex(ReadPixel(0,0,TextureBuffer(b)))+" "+Hex(ReadPixel(1,2,TextureBuffer(b)))
            SetCubeFace b,0
            Print Hex(ReadPixel(0,0,tb))
            """).Output);

    // ----- errors and the debug log (Bolt only) -----

    /// <summary>Real Blitz3D 1.98 accepts SetCubeFace on a plain texture or with a face outside 0..5 and crashes at the
    /// next use of the buffer; Bolt stops at the call. A cube texture whose faces are not square has no frames there
    /// (TextureWidth crashes); Bolt stops at CreateTexture, as for any size it cannot make.</summary>
    [Theory]
    [InlineData("Graphics3D 160,120,0,2 : SetCubeFace CreateTexture(16,16),1", "Texture is not a cube map")]
    [InlineData("Graphics3D 160,120,0,2 : SetCubeFace GetBrushTexture(CreateBrush()),1", "Texture is not a cube map")]
    [InlineData("Graphics3D 160,120,0,2 : SetCubeFace CreateTexture(16,16,128),6", "Illegal cube face")]
    [InlineData("Graphics3D 160,120,0,2 : SetCubeFace CreateTexture(16,16,128),-1", "Illegal cube face")]
    [InlineData("Graphics3D 160,120,0,2 : SetCubeFace 999,1", "Texture does not exist")]
    [InlineData("Graphics3D 160,120,0,2 : SetCubeMode 999,1", "Texture does not exist")]
    [InlineData("Graphics3D 160,120,0,2 : t=CreateTexture(64,32,128)", "Illegal texture size")]
    [InlineData("Graphics3D 160,120,0,2 : t=CreateTexture(100000,100000,128)", "Illegal texture size")]
    public void Bad_cube_arguments_are_errors(string source, string message) =>
        Assert.Equal(message, GraphicsRun.Fails(source).BlitzMessage);

    static string DebugLogOf(string source)
    {
        var log = new StringWriter { NewLine = "\n" };
        var previous = Console.Error;
        GraphicsRun.OnGpu(() => Console.SetError(log));
        try
        {
            Assert.Equal("done\n", GraphicsRun.RunWithOptions(o => o.Debug = true, source).Output);
        }
        finally
        {
            GraphicsRun.OnGpu(() => Console.SetError(previous));
        }
        return log.ToString();
    }

    /// <summary>The cube commands are real: no "has no effect" warnings. SetCubeMode takes any mode on any texture, as
    /// Blitz3D does (the picture uses mode And 3; 0 draws as reflection).</summary>
    [Fact]
    public void Cube_map_commands_do_not_warn() =>
        Assert.Equal("", DebugLogOf($"""
            Graphics3D 320,240,0,2
            t=CreateTexture(64,64,1+128)
            l=LoadTexture("{Strip("strip96c.bmp", 96, 16)}",1+128)
            SetCubeFace t,2 : SetCubeFace l,5
            SetCubeMode t,1 : SetCubeMode t,2 : SetCubeMode t,3 : SetCubeMode t,0 : SetCubeMode t,99
            SetCubeMode CreateTexture(8,8),2
            b=LoadBrush("{Strip("strip96d.bmp", 96, 16)}",1+128)
            Print "done"
            """));

    // ----- the picture (Bolt only) -----

    /// <summary>The walls of the reflection scene, around the origin: on +X four 2x2 squares (y+ z- yellow, y- z- red, y+ z+
    /// magenta, y- z+ white), on -X (y+ z- green, y- z- cyan, y+ z+ orange, y- z+ grey), above (x- z- blue, x+ z- violet,
    /// x- z+ pink, x+ z+ olive) and below (x- z- dark red, x+ z- dark green, x- z+ dark blue, x+ z+ teal); behind the
    /// origin (z = -3) a brown square at x+ y+ (hidden for the camera's own picture, which it would cover). Each square's centre is seen from the origin along (±3, ±1, ±1) and
    /// so on.</summary>
    const string Walls = """
        Function Wall(x#,y#,z#,sx#,sy#,sz#,r,g,b)
            w=CreateCube()
            ScaleEntity w,sx,sy,sz
            PositionEntity w,x,y,z
            EntityColor w,r,g,b
            EntityFX w,1
            Return w
        End Function

        Wall  3, 1,-1, .1,1,1, 255,255,0
        Wall  3,-1,-1, .1,1,1, 255,0,0
        Wall  3, 1, 1, .1,1,1, 255,0,255
        Wall  3,-1, 1, .1,1,1, 255,255,255
        Wall -3, 1,-1, .1,1,1, 0,255,0
        Wall -3,-1,-1, .1,1,1, 0,255,255
        Wall -3, 1, 1, .1,1,1, 255,128,0
        Wall -3,-1, 1, .1,1,1, 128,128,128
        Wall -1, 3,-1, 1,.1,1, 0,0,255
        Wall  1, 3,-1, 1,.1,1, 128,0,255
        Wall -1, 3, 1, 1,.1,1, 255,128,192
        Wall  1, 3, 1, 1,.1,1, 128,128,0
        Wall -1,-3,-1, 1,.1,1, 128,0,0
        Wall  1,-3,-1, 1,.1,1, 0,128,0
        Wall -1,-3, 1, 1,.1,1, 0,0,128
        Wall  1,-3, 1, 1,.1,1, 0,128,128
        behind=Wall(1,1,-3, 1,1,.1, 128,64,0)

        """;

    /// <summary>The reflection scene: the walls, a full-bright sphere at the origin seen from far along +Z (nearly
    /// orthographic), and a cube texture built by the manual's six-render loop, a Blitz program: a camera at the sphere
    /// along each of Blitz3D's six face directions (yaw 90 left, 0 forward, -90 right, 180 backward, pitch -90 up, 90
    /// down), RenderWorld, CopyRect of the top-left square into TextureBuffer after SetCubeFace. Look(rx,ry,rz) reads the
    /// display where the sphere's reflection (mode 1) or normal (mode 2) is that direction.</summary>
    static string ReflectionScene(int mode) => $$"""
        Graphics3D 320,240,0,2
        cam=CreateCamera()
        PositionEntity cam,0,0,-50
        CameraZoom cam,25
        CameraClsColor cam,0,0,0
        sphere=CreateSphere(48)
        EntityFX sphere,1
        {{Walls}}
        tex=CreateTexture(128,128,1+128+256)
        SetCubeMode tex,{{mode}}
        EntityTexture sphere,tex
        cube_cam=CreateCamera()
        CameraClsColor cube_cam,0,0,0
        HideEntity cam
        HideEntity sphere
        CameraViewport cube_cam,0,0,128,128
        Face tex,cube_cam,0,0,90,0
        Face tex,cube_cam,1,0,0,0
        Face tex,cube_cam,2,0,-90,0
        Face tex,cube_cam,3,0,180,0
        Face tex,cube_cam,4,-90,0,0
        Face tex,cube_cam,5,90,0,0
        HideEntity cube_cam
        ShowEntity cam
        ShowEntity sphere
        HideEntity behind
        RenderWorld
        For k=0 To 5
            Read rx#,ry#,rz#
            Print Look(cam,rx,ry,rz,{{mode}})
        Next

        Function Face(tex,camera,face,pitch#,yaw#,roll#)
            SetCubeFace tex,face
            RotateEntity camera,pitch,yaw,roll
            RenderWorld
            CopyRect 0,0,128,128,0,0,BackBuffer(),TextureBuffer(tex)
        End Function

        Function Look$(cam,rx#,ry#,rz#,mode)
            l#=Sqr(rx*rx+ry*ry+rz*rz)
            rx=rx/l : ry=ry/l : rz=rz/l
            If mode=1 Then rz=rz-1
            l=Sqr(rx*rx+ry*ry+rz*rz)
            CameraProject cam,rx/l,ry/l,rz/l
            p=ReadPixel(ProjectedX(),ProjectedY(),BackBuffer())
            Return ((p Shr 16) And 255)+","+((p Shr 8) And 255)+","+(p And 255)
        End Function

        """;

    static void AssertColors(string[] expected, string output)
    {
        var lines = Lines(output);
        Assert.Equal(expected.Length, lines.Length);
        for (var k = 0; k < expected.Length; k++)
        {
            var want = expected[k].Split(',').Select(int.Parse).ToArray();
            var got = lines[k].Split(',').Select(int.Parse).ToArray();
            Assert.True(want.Zip(got).All(p => Math.Abs(p.First - p.Second) <= 12),
                $"direction {k}: expected {expected[k]}, got {lines[k]}\n{output}");
        }
    }

    /// <summary>The six-render loop makes a correct reflection: the sphere's right reflects the +X wall, its left the -X
    /// wall, its top the ceiling and its bottom the floor, each the right quadrant (so no face is mirrored or turned),
    /// and its middle the square behind the camera, mirrored as a reflection is.</summary>
    [Fact]
    public void The_six_render_loop_makes_a_correct_reflection() =>
        AssertColors(
            ["255,255,0", "255,255,255", "0,255,255", "255,128,192", "0,128,0", "128,64,0"],
            GraphicsRun.Run(ReflectionScene(1) + """
                Data 3,1,-1, 3,-1,1, -3,-1,-1, -1,3,1, 1,-3,-1, 1,1,-3
                """).Output);

    /// <summary>The same cube in normal mode (SetCubeMode 2): the sphere shows the direction of its normal, so each
    /// side shows the wall it faces, the quadrant nearer the camera.</summary>
    [Fact]
    public void The_six_render_loop_makes_a_correct_normal_map() =>
        AssertColors(
            ["255,255,0", "255,0,0", "0,255,0", "0,255,255", "128,0,255", "0,128,0"],
            GraphicsRun.Run(ReflectionScene(2) + """
                Data 3,1,-1, 3,-1,-1, -3,1,-1, -3,-1,-1, 1,3,-1, 1,-3,-1
                """).Output);

    /// <summary>Drawing into a face's buffer (Rect, Text) after SetCubeFace reaches the cube at the next RenderWorld:
    /// a sphere in normal mode shows the rectangle drawn into the +X face.</summary>
    [Fact]
    public void Drawing_into_a_face_shows_at_the_next_RenderWorld() =>
        AssertColors(["255,0,0", "0,0,255"], GraphicsRun.Run("""
            Graphics3D 320,240,0,2
            cam=CreateCamera()
            PositionEntity cam,0,0,-50
            CameraZoom cam,25
            sphere=CreateSphere(48)
            EntityFX sphere,1
            tex=CreateTexture(64,64,1+128)
            SetCubeMode tex,2
            EntityTexture sphere,tex
            SetBuffer TextureBuffer(tex)
            SetCubeFace tex,2
            Color 255,0,0 : Rect 0,0,64,64
            SetCubeFace tex,0
            Color 0,0,255 : Rect 0,0,64,64
            Color 255,255,255 : Text 0,0,"Hi"
            SetBuffer BackBuffer()
            RenderWorld
            CameraProject cam,0.9,0,-0.43
            p=ReadPixel(ProjectedX(),ProjectedY())
            Print ((p Shr 16) And 255)+","+((p Shr 8) And 255)+","+(p And 255)
            CameraProject cam,-0.9,0,-0.43
            p=ReadPixel(ProjectedX(),ProjectedY())
            Print ((p Shr 16) And 255)+","+((p Shr 8) And 255)+","+(p And 255)
            """).Output);

    /// <summary>The manual's SetCubeFace example, its UpdateCubemap function word for word, with primitives in place of
    /// the media files and a fixed number of frames: the picture matches our recorded baseline
    /// (<c>World3DCubeMap/Baselines/setcubeface-example.png</c>; <c>BOLT_RECORD_BASELINES=1</c> records it again).</summary>
    [Fact]
    public void The_manuals_SetCubeFace_example_looks_as_recorded()
    {
        var source = File.ReadAllText(Path.Combine(Folder(), "setcubeface_example.bb"));
        var (host, output) = GraphicsRun.RunWith(source, null, h => h.CaptureDisplayAtEnd = true);
        Assert.Equal("", output);
        Assert.True(host.EndedByEnd, "the example did not end by End");
        var (width, height, pixels) = host.DisplayAtEnd!.Value;
        PictureBaseline.Check("setcubeface-example", pixels, width, height,
            Path.Combine(Folder(), "Baselines"), Path.Combine(AppContext.BaseDirectory, "BaselineFailures"),
            Environment.GetEnvironmentVariable(PictureBaseline.RecordVariable) == "1", sourceBaselines: null, PictureBaseline.PlatformVariant);
    }
}

/// <summary>Engine views of cube textures for the tests (no Blitz command reaches them).</summary>
public static class CubeProbe
{
    /// <summary>Fills face <paramref name="face"/> of frame <paramref name="frame"/> with the colour $AARRGGBB.</summary>
    [BlitzCommand] public static void ProbeFillCubeFace(BlitzRuntime runtime, int texture, int frame, int face, int argb)
    {
        var t = Blitz3DState.Of(runtime).Texture(texture);
        var c = new Color((byte)(argb >> 16), (byte)(argb >> 8), (byte)argb, (byte)(argb >>> 24));
        t.SetFacePixels(frame, (CubeFace)face, Enumerable.Repeat(c, t.Width * t.Width).ToArray());
    }

    /// <summary>The pixel (x, y) of a face, as $AARRGGBB.</summary>
    [BlitzCommand] public static int ProbeCubeFacePixel(BlitzRuntime runtime, int texture, int frame, int face, int x, int y)
    {
        var t = Blitz3DState.Of(runtime).Texture(texture);
        var c = t.GetFacePixels(frame, (CubeFace)face)[y * t.Width + x];
        return c.A << 24 | c.R << 16 | c.G << 8 | c.B;
    }

    /// <summary>The lock count of a buffer.</summary>
    [BlitzCommand] public static int ProbeBufferLocks(BlitzRuntime runtime, int buffer) => runtime.Graphics.Canvas(buffer).LockCount;
}

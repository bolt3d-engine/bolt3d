using System.Runtime.CompilerServices;

namespace Bolt.Blitz.SmokeTests;

/// <summary>Texture and brush commands and texture buffers (Task B4). Outputs compared with the oracle
/// (<see cref="GraphicsRun.Output"/>) are numbers a program reads back (sizes, names, handles, the pixels of texture
/// buffers after 2D drawing) and were confirmed on Blitz3D 1.98 (BOLT_ORACLE=1). Tests that read the 3D picture, error
/// texts or the debug log are Bolt-only (pictures are not compared with real Blitz3D; the oracle runs the release
/// build). Programs find asset files through Asset$, an absolute path both Blitz3D and Bolt accept; paths are never
/// printed, only compared.</summary>
[Collection(WindowCollection.Name)]
[Trait("Category", "Gpu")]
public sealed class World3DTextureTests
{
    static string AssetDir([CallerFilePath] string thisFile = "") =>
        Path.Combine(Path.GetDirectoryName(thisFile)!, "assets") + Path.DirectorySeparatorChar;

    static string Header => $"""
        Graphics3D 320,240,0,2
        Global Asset$ = "{AssetDir()}"
        Global Big$ = "{BigBmp()}"

        """;

    /// <summary>A 329x183 24-bit BMP (grey), written once to a temporary folder.</summary>
    static string BigBmp()
    {
        var path = Path.Combine(Path.GetTempPath(), "bolt-b4-textures", "big329x183.bmp");
        if (File.Exists(path))
            return path;
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        const int width = 329, height = 183;
        var stride = (width * 3 + 3) & ~3;
        var data = new byte[54 + stride * height];
        void U32(int at, int v) => BitConverter.TryWriteBytes(data.AsSpan(at, 4), v);
        data[0] = (byte)'B'; data[1] = (byte)'M';
        U32(2, data.Length); U32(10, 54); U32(14, 40); U32(18, width); U32(22, height);
        data[26] = 1; data[28] = 24; U32(34, stride * height);
        Array.Fill(data, (byte)0x80, 54, stride * height);
        File.WriteAllBytes(path, data);
        return path;
    }

    static string[] Lines(string output) => output.TrimEnd('\n').Split('\n');

    // ----- sizes, names, the cache (numbers, compared with real Blitz3D) -----

    const string Sizes = """
        t=CreateTexture(100,60)
        Print TextureWidth(t)+" "+TextureHeight(t)+" ["+TextureName(t)+"]"
        t3=CreateTexture(5,600,0,3)
        Print TextureWidth(t3)+" "+TextureHeight(t3)
        Print (TextureBuffer(t3,2)<>0)+" "+(TextureBuffer(t3,0)=TextureBuffer(t3,0))+" "+(TextureBuffer(t3,0)<>TextureBuffer(t3,1))
        b=LoadTexture(Big$)
        Print TextureWidth(b)+" "+TextureHeight(b)
        a=LoadAnimTexture(Asset$+"strip.bmp",1,6,5,1,3)
        Print TextureWidth(a)+" "+TextureHeight(a)
        WritePixel TextureWidth(t)-1,TextureHeight(t)-1,$123456,TextureBuffer(t)
        Print Hex(ReadPixel(TextureWidth(t)-1,TextureHeight(t)-1,TextureBuffer(t)))
        """;

    /// <summary>Compatibility on (the default): sides rounded up to powers of two, the texture buffer as big.</summary>
    [Fact]
    public void Sizes_are_powers_of_two_in_compatibility_mode() =>
        Assert.Equal("128 64 []\n8 1024\n1 1 1\n512 256\n8 8\nFF123456\n", GraphicsRun.Output(Header + Sizes));

    /// <summary>Compatibility off (Bolt only): the sizes asked for.</summary>
    [Fact]
    public void Sizes_are_as_asked_without_compatibility_mode() =>
        Assert.Equal("100 60 []\n5 600\n1 1 1\n329 183\n6 5\nFF123456\n",
            GraphicsRun.RunWithOptions(o => o.Compatibility3D = false, Header + Sizes).Output);

    /// <summary>Two loads of one file are two textures (two handles) over the same pixels: the texture buffer is the same
    /// buffer, drawing shows in both, freeing one keeps the other; the name is the full path in lower case (".." folded,
    /// any case written); other flags make other pixels; once every load is freed the file is read again.
    /// GetBrushTexture makes a new handle (also for an empty layer: named ""), which lives on after FreeTexture of the
    /// original. Files that cannot be loaded give 0.</summary>
    [Fact]
    public void Textures_of_one_file_share_pixels_and_names() =>
        Assert.Equal("""
            1 1
            1
            1
            1
            FF010203 FF010203 FF0000FF
            55FF0000
            FF010203
            FFFF0000
            1 []
            1 1
            8 FFFF0000
            0 0 0 0 0

            """.Replace("\r", ""), GraphicsRun.Output(Header + """
            p1=LoadTexture(Asset$+"pattern.bmp")
            p2=LoadTexture(Asset$+"pattern.bmp")
            Print (p1<>p2)+" "+(TextureName(p1)=Lower(Asset$+"pattern.bmp"))
            p3=LoadTexture(Upper(Asset$+"pattern.bmp"))
            Print TextureName(p3)=Lower(Asset$+"pattern.bmp")
            p6=LoadTexture(Asset$+"..\assets\pattern.bmp")
            Print TextureName(p6)=Lower(Asset$+"pattern.bmp")
            SetBuffer TextureBuffer(p1)
            Color 1,2,3 : Rect 0,0,2,2
            SetBuffer BackBuffer()
            Print TextureBuffer(p1)=TextureBuffer(p2)
            Print Hex(ReadPixel(0,0,TextureBuffer(p2)))+" "+Hex(ReadPixel(0,0,TextureBuffer(p3)))+" "+Hex(ReadPixel(5,0,TextureBuffer(p2)))
            p4=LoadTexture(Asset$+"pattern.bmp",2)
            Print Hex(ReadPixel(0,0,TextureBuffer(p4)))
            FreeTexture p1
            Print Hex(ReadPixel(0,0,TextureBuffer(p2)))
            FreeTexture p2 : FreeTexture p3 : FreeTexture p6
            p5=LoadTexture(Asset$+"pattern.bmp")
            Print Hex(ReadPixel(0,0,TextureBuffer(p5)))
            br=CreateBrush()
            e=GetBrushTexture(br)
            Print (e<>0)+" ["+TextureName(e)+"]"
            BrushTexture br,p5,0,1
            g=GetBrushTexture(br,1)
            Print (g<>p5)+" "+(TextureName(g)=TextureName(p5))
            FreeTexture p5
            Print TextureWidth(g)+" "+Hex(ReadPixel(0,0,TextureBuffer(g)))
            Print LoadTexture(Asset$+"nothere.bmp")+" "+LoadTexture(Asset$+"corrupt.bmp")+" "+LoadBrush(Asset$+"nothere.bmp")+" "+LoadAnimTexture(Asset$+"nothere.bmp",1,4,4,0,2)+" "+LoadAnimTexture(Asset$+"strip.bmp",1,6,5,0,5)
            """));

    /// <summary>ActiveTextures counts the textures' pixels alive (cachedtexture.cpp active_texs): one per CreateTexture,
    /// one per file and flags and frame layout loaded (two loads of one file are one), none for a failed load or the empty
    /// texture of GetBrushTexture; FreeTexture lowers it only when nothing else (another load, a brush, an entity, a
    /// GetBrushTexture handle) holds the pixels. EndGraphics frees every texture.</summary>
    [Fact]
    public void ActiveTextures_counts_the_textures_alive() =>
        Assert.Equal("0 1 2 3 3 4 5 6 6\n6 5 5 4 4 3\n3 3 2 0\n", GraphicsRun.Output(Header + """
            n$=ActiveTextures()
            t1=CreateTexture(16,16) : n$=n$+" "+ActiveTextures()
            t2=CreateTexture(16,16,0,3) : n$=n$+" "+ActiveTextures()
            a=LoadTexture(Asset$+"pattern.bmp") : n$=n$+" "+ActiveTextures()
            b=LoadTexture(Asset$+"pattern.bmp") : n$=n$+" "+ActiveTextures()
            c=LoadTexture(Asset$+"pattern.bmp",2) : n$=n$+" "+ActiveTextures()
            d=LoadAnimTexture(Asset$+"strip.bmp",1,6,5,0,2) : n$=n$+" "+ActiveTextures()
            e=LoadAnimTexture(Asset$+"strip.bmp",1,0,0,0,0) : n$=n$+" "+ActiveTextures()
            x=LoadTexture(Asset$+"nothere.bmp") : n$=n$+" "+ActiveTextures()
            Print n$
            FreeTexture a : n$=ActiveTextures()
            FreeTexture b : n$=n$+" "+ActiveTextures()
            br=CreateBrush() : BrushTexture br,t1 : FreeTexture t1 : n$=n$+" "+ActiveTextures()
            FreeBrush br : n$=n$+" "+ActiveTextures()
            cube=CreateCube() : EntityTexture cube,t2 : FreeTexture t2 : n$=n$+" "+ActiveTextures()
            FreeEntity cube : n$=n$+" "+ActiveTextures()
            Print n$
            g=GetBrushTexture(CreateBrush()) : n$=ActiveTextures()
            br3=CreateBrush() : BrushTexture br3,c : g2=GetBrushTexture(br3) : FreeTexture c : FreeBrush br3 : n$=n$+" "+ActiveTextures()
            FreeTexture g2 : n$=n$+" "+ActiveTextures()
            EndGraphics : n$=n$+" "+ActiveTextures()
            Print n$
            """));

    /// <summary>TextureFilter: the flags of every filter whose text the file name, as written, contains (ignoring case)
    /// are added to LoadTexture, LoadAnimTexture and LoadBrush, not CreateTexture; the default filter adds colour (and
    /// mipmap); ClearTextureFilters removes it too; a new Graphics3D brings the default back. A texture with alpha but no
    /// colour has no buffer (TextureBuffer gives 0).</summary>
    [Fact]
    public void TextureFilter_adds_flags_to_loads_by_name() =>
        Assert.Equal("""
            FF000000 FFFF0000
            00000000 FFFF0000
            55FF0000
            FFFF0000
            FF00FF00
            00000000
            FF102030
            FF000000 FFFF0000
            00000000 55FF0000
            00000000 FFFF0000
            0 1
            FF000000

            """.Replace("\r", ""), GraphicsRun.Output(Header + """
            t=LoadTexture(Asset$+"pattern.bmp",0)
            Print Hex(ReadPixel(2,2,TextureBuffer(t)))+" "+Hex(ReadPixel(0,0,TextureBuffer(t)))
            TextureFilter "PATTERN",4
            t=LoadTexture(Asset$+"pattern.bmp")
            Print Hex(ReadPixel(2,2,TextureBuffer(t)))+" "+Hex(ReadPixel(0,0,TextureBuffer(t)))
            TextureFilter "..\assets",2
            t=LoadTexture(Asset$+"..\assets\strip.bmp")
            Print Hex(ReadPixel(2,0,TextureBuffer(t)))
            t=LoadTexture(Asset$+"strip.bmp")
            Print Hex(ReadPixel(2,0,TextureBuffer(t)))
            a=LoadAnimTexture(Asset$+"pattern.bmp",1,2,2,0,2)
            Print Hex(ReadPixel(1,1,TextureBuffer(a,1)))
            b=LoadBrush(Asset$+"pattern.bmp",1,2,3)
            Print Hex(ReadPixel(2,2,TextureBuffer(GetBrushTexture(b))))
            c=CreateTexture(4,4)
            WritePixel 0,0,$00102030,TextureBuffer(c)
            Print Hex(ReadPixel(0,0,TextureBuffer(c)))
            ClearTextureFilters
            t=LoadTexture(Asset$+"pattern.bmp",0)
            Print Hex(ReadPixel(2,2,TextureBuffer(t)))+" "+Hex(ReadPixel(0,0,TextureBuffer(t)))
            t=LoadTexture(Asset$+"pattern.bmp",3)
            Print Hex(ReadPixel(2,2,TextureBuffer(t)))+" "+Hex(ReadPixel(0,0,TextureBuffer(t)))
            TextureFilter "",6
            TextureFilter "pat",1
            t=LoadTexture(Asset$+"pattern.bmp",0)
            Print Hex(ReadPixel(2,2,TextureBuffer(t)))+" "+Hex(ReadPixel(0,0,TextureBuffer(t)))
            Print TextureBuffer(CreateTexture(4,4,2))+" "+(TextureBuffer(CreateTexture(4,4,6))<>0)
            Graphics3D 320,240,0,2
            t=LoadTexture(Asset$+"pattern.bmp",0)
            Print Hex(ReadPixel(2,2,TextureBuffer(t)))
            """));

    /// <summary>A texture buffer's pixels by flags: without alpha every pixel reads alpha $FF; with alpha (2, or masked
    /// 4, which adds it) WritePixel and WritePixelFast keep the alpha written and reads return it; 2D drawing (Rect, Cls,
    /// Plot) writes opaque pixels, also black ones into a masked texture (no colour key). The same with every draw on the
    /// GPU (Bolt only): WritePixel then replaces the pixel, alpha included, instead of blending.</summary>
    [Fact]
    public void Texture_buffers_keep_alpha_only_with_an_alpha_channel()
    {
        Assert.Equal(AlphaByFlags, GraphicsRun.Output(Header + AlphaProgram));
        Assert.Equal(AlphaByFlags, GraphicsRun.Run(Header + AlphaProgram, host => host.GpuDrawingOnly = true).Output);
    }

    const string AlphaByFlags = """
            1: FF000000 FF000000 FFC86432 FF102030 FF000000 FF0A141E FFFFFFFF FFC86432
            3: FF000000 FF000000 FFC86432 40102030 00000000 FF0A141E 80FFFFFF FFC86432
            4: FF000000 FF000000 FFC86432 40102030 00000000 FF0A141E 80FFFFFF FFC86432
            6: FF000000 FF000000 FFC86432 40102030 00000000 FF0A141E 80FFFFFF FFC86432
            8: FF000000 FF000000 FFC86432 FF102030 FF000000 FF0A141E FFFFFFFF FFC86432
            16: FF000000 FF000000 FFC86432 FF102030 FF000000 FF0A141E FFFFFFFF FFC86432
            64: FF000000 FF000000 FFC86432 FF102030 FF000000 FF0A141E FFFFFFFF FFC86432
            512: FF000000 FF000000 FFC86432 FF102030 FF000000 FF0A141E FFFFFFFF FFC86432

            """;

    const string AlphaProgram = """
            For f=1 To 8
            Read fl
            t=CreateTexture(16,16,fl)
            tb=TextureBuffer(t)
            s$=fl+": "+Hex(ReadPixel(0,0,tb))
            SetBuffer tb
            Color 0,0,0 : Rect 0,0,4,4
            s$=s$+" "+Hex(ReadPixel(1,1,tb))
            Color 200,100,50 : Rect 4,0,4,4
            s$=s$+" "+Hex(ReadPixel(5,1,tb))
            WritePixel 8,0,$40102030,tb
            s$=s$+" "+Hex(ReadPixel(8,0,tb))
            WritePixel 9,0,$00000000,tb
            s$=s$+" "+Hex(ReadPixel(9,0,tb))
            ClsColor 10,20,30 : Cls
            s$=s$+" "+Hex(ReadPixel(0,0,tb))
            LockBuffer tb
            WritePixelFast 1,0,$80FFFFFF,tb
            s$=s$+" "+Hex(ReadPixelFast(1,0,tb))
            UnlockBuffer tb
            Plot 2,0
            s$=s$+" "+Hex(ReadPixel(2,0,tb))
            SetBuffer BackBuffer()
            Print s$
            Next
            Data 1,3,4,6,8,16,64,512
            """;

    /// <summary>LoadAnimTexture frames each have a buffer; CopyRect from the back buffer copies opaque pixels into a
    /// texture; SetBuffer on a texture buffer makes it GraphicsBuffer(); Text draws into a texture buffer.</summary>
    [Fact]
    public void Animation_frames_CopyRect_and_Text_reach_texture_buffers() =>
        Assert.Equal("""
            8x8 FF00FF00/FFFFFFFF/FFFF00FF FF000000/FFFFFFFF/FFFF00FF FFFFFF00/FFFFFFFF/FFFF00FF
            1
            FF0000FF FFFFFF00
            1
             1,2=FFFFFFFF 2,2=FFFFFFFF 3,2=FFFFFFFF 5,2=FFFFFFFF 6,2=FFFFFFFF 7,2=FFFFFFFF 12,2=FFFFFFFF 2,3=FFFFFFFF 6,3=FFFFFFFF 2,4=FFFFFFFF 6,4=FFFFFFFF 2,5=FFFFFFFF 6,5=FFFFFFFF 10,5=FFFFFFFF 11,5=FFFFFFFF 12,5=FFFFFFFF 2,6=FFFFFFFF 3,6=FFFFFFFF 4,6=FFFFFFFF 5,6=FFFFFFFF 6,6=FFFFFFFF 12,6=FFFFFFFF 2,7=FFFFFFFF 6,7=FFFFFFFF 12,7=FFFFFFFF 2,8=FFFFFFFF 6,8=FFFFFFFF 12,8=FFFFFFFF 2,9=FFFFFFFF 6,9=FFFFFFFF 12,9=FFFFFFFF 1,10=FFFFFFFF 2,10=FFFFFFFF 3,10=FFFFFFFF 5,10=FFFFFFFF 6,10=FFFFFFFF 7,10=FFFFFFFF 10,10=FFFFFFFF 11,10=FFFFFFFF 12,10=FFFFFFFF

            """.Replace("\r", ""), GraphicsRun.Output(Header + """
            a=LoadAnimTexture(Asset$+"strip.bmp",1,6,5,1,3)
            s$=TextureWidth(a)+"x"+TextureHeight(a)
            For k=0 To 2
            s$=s$+" "+Hex(ReadPixel(4,4,TextureBuffer(a,k)))+"/"+Hex(ReadPixel(0,0,TextureBuffer(a,k)))+"/"+Hex(ReadPixel(0,7,TextureBuffer(a,k)))
            Next
            Print s$
            Print (TextureBuffer(a,0)<>TextureBuffer(a,1))
            ClsColor 0,0,255 : Cls
            Color 255,255,0 : Rect 10,10,5,5
            t=CreateTexture(32,32,3)
            CopyRect 8,8,16,16,0,0,BackBuffer(),TextureBuffer(t)
            Print Hex(ReadPixel(0,0,TextureBuffer(t)))+" "+Hex(ReadPixel(3,3,TextureBuffer(t)))
            t=CreateTexture(32,32,1)
            SetBuffer TextureBuffer(t)
            Print GraphicsBuffer()=TextureBuffer(t)
            Color 255,255,255
            Text 0,0,"Hi"
            s$=""
            For y=0 To 12 : For x=0 To 12
            v=ReadPixel(x,y)
            If v<>$FF000000 Then s$=s$+" "+x+","+y+"="+Hex(v)
            Next : Next
            Print s$
            """));

    // ----- brushes (numbers) -----

    /// <summary>Brush handles, GetEntityBrush copies, GetBrushTexture of an entity brush.</summary>
    [Fact]
    public void Brushes_and_entity_brushes_hold_textures() =>
        Assert.Equal("1 1\n1\n4 4\n[]\n", GraphicsRun.Output(Header + """
            b=CreateBrush(10,20,30)
            BrushColor b,1,2,3 : BrushAlpha b,0.5 : BrushShininess b,0.25 : BrushBlend b,3 : BrushFX b,1
            t=CreateTexture(4,4)
            BrushTexture b,t,0,2
            Print (b<>0)+" "+(GetBrushTexture(b,2)<>t)
            c=CreateCube()
            EntityTexture c,t,0,1
            eb=GetEntityBrush(c)
            Print eb<>0
            FreeBrush eb : FreeBrush b : FreeBrush 0 : FreeTexture 0
            eb=GetEntityBrush(c)
            g=GetBrushTexture(eb,1)
            Print TextureWidth(g)+" "+TextureHeight(g)
            Print "["+TextureName(GetBrushTexture(eb,0))+"]"
            """));

    // ----- errors (Bolt's always-on checks) -----

    [Theory]
    [InlineData("Graphics 160,120,0,2 : t=CreateTexture(4,4)", "3D Graphics mode not set")]
    [InlineData("Graphics 160,120,0,2 : b=CreateBrush()", "3D Graphics mode not set")]
    [InlineData("Graphics 160,120,0,2 : TextureFilter \"a\",4", "3D Graphics mode not set")]
    [InlineData("Graphics 160,120,0,2 : t=LoadTexture(\"a.bmp\")", "3D Graphics mode not set")]
    [InlineData("Graphics3D 160,120,0,2 : t=CreateTexture(4,4,0,0)", "Illegal number of texture frames")]
    [InlineData("Graphics3D 160,120,0,2 : t=CreateTexture(0,4)", "Illegal texture size")]
    [InlineData("Graphics3D 160,120,0,2 : t=CreateTexture(4,-1)", "Illegal texture size")]
    [InlineData("Graphics3D 160,120,0,2 : t=CreateTexture(100000,100000)", "Illegal texture size")]
    [InlineData("Graphics3D 160,120,0,2 : t=CreateTexture(4,4) : FreeTexture t : Print TextureWidth(t)", "Texture does not exist")]
    [InlineData("Graphics3D 160,120,0,2 : FreeTexture 12345", "Texture does not exist")]
    [InlineData("Graphics3D 160,120,0,2 : c=CreateCube() : EntityTexture c,c", "Texture does not exist")]
    [InlineData("Graphics3D 160,120,0,2 : t=CreateTexture(4,4) : ClearWorld : TextureBlend t,1", "Texture does not exist")]
    [InlineData("Graphics3D 160,120,0,2 : b=CreateBrush() : FreeBrush b : BrushAlpha b,1", "Brush does not exist")]
    [InlineData("Graphics3D 160,120,0,2 : t=CreateTexture(4,4) : BrushTexture t,t", "Brush does not exist")]
    [InlineData("Graphics3D 160,120,0,2 : EntityTexture CreateCamera(),CreateTexture(4,4)", "Entity is not a model")]
    [InlineData("Graphics3D 160,120,0,2 : b=GetEntityBrush(CreateLight())", "Entity is not a model")]
    [InlineData("Graphics3D 160,120,0,2 : EntityTexture 999,CreateTexture(4,4)", "Entity does not exist")]
    [InlineData("Graphics3D 160,120,0,2 : EntityTexture CreateCube(),CreateTexture(4,4),0,8", "Texture index out of range")]
    [InlineData("Graphics3D 160,120,0,2 : BrushTexture CreateBrush(),CreateTexture(4,4),0,-1", "Texture index out of range")]
    [InlineData("Graphics3D 160,120,0,2 : t=GetBrushTexture(CreateBrush(),8)", "Texture index out of range")]
    [InlineData("Graphics3D 160,120,0,2 : b=TextureBuffer(CreateTexture(4,4),1)", "Texture frame out of range")]
    [InlineData("Graphics3D 160,120,0,2 : b=TextureBuffer(CreateTexture(4,4),-1)", "Texture frame out of range")]
    [InlineData("Graphics3D 160,120,0,2 : b=TextureBuffer(GetBrushTexture(CreateBrush()))", "Texture frame out of range")]
    [InlineData("Graphics3D 160,120,0,2 : Print TextureWidth(GetBrushTexture(CreateBrush()))", "Texture has no frames")]
    [InlineData("Graphics3D 160,120,0,2 : Print TextureHeight(GetBrushTexture(CreateBrush()))", "Texture has no frames")]
    [InlineData("Graphics3D 160,120,0,2 : b=TextureBuffer(CreateTexture(4,4)) : Graphics3D 160,120,0,2 : SetBuffer b", "Buffer does not exist")]
    [InlineData("Graphics3D 160,120,0,2 : t=CreateTexture(4,4) : b=TextureBuffer(t) : FreeTexture t : SetBuffer b", "Buffer does not exist")]
    [InlineData("Graphics3D 160,120,0,2 : t=CreateTexture(4,4) : b=TextureBuffer(t) : ClearWorld : WritePixel 0,0,0,b", "Buffer does not exist")]
    public void Bad_texture_and_brush_arguments_are_errors(string source, string message) =>
        Assert.Equal(message, GraphicsRun.Fails(source).BlitzMessage);

    // ----- no effect -----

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

    /// <summary>Cube maps: SetCubeFace, SetCubeMode and the cube-map flag (128) warn once each until the commands are
    /// made real (Milestone 3 task B5). The world layer already makes a real cube map: square faces, and a file that is
    /// not six square faces in a row does not load (0), as real Blitz3D 1.98.</summary>
    [Fact]
    public void Cube_map_commands_warn_until_they_are_real() =>
        Assert.Equal("Texture flag 128 has no effect in Bolt\nSetCubeFace has no effect in Bolt\nSetCubeMode has no effect in Bolt\n",
            DebugLogOf(Header + """
                t=CreateTexture(64,64,128)
                l=LoadTexture(Asset$+"pattern.bmp",1+128)
                If TextureWidth(t)<>64 Or TextureHeight(t)<>64 Or l<>0 Then RuntimeError "not as Blitz3D"
                SetCubeFace t,2
                SetCubeMode t,1 : SetCubeMode t,2
                c=CreateTexture(8,8,128)
                Print "done"
                """));

    // ----- the 3D picture (Bolt only) -----

    /// <summary>The scene of the picture tests: a camera at the origin clearing to red, and a full-bright cube at
    /// (0,0,3) whose front face covers (80,40)-(240,200) of the 320x240 display, its texture's (0,0) at the top left.
    /// Tx(u)/Ty(v) give the screen pixel at texture coordinates u,v (0..1).</summary>
    const string Scene = """
        cam=CreateCamera()
        CameraClsColor cam,255,0,0
        c=CreateCube()
        EntityFX c,1
        PositionEntity c,0,0,3

        Function Tx(u#)
            Return Int(80+u*160)
        End Function

        Function Ty(v#)
            Return Int(40+v*160)
        End Function

        Function Px$(u#,v#)
            Return Hex(ReadPixel(Tx(u),Ty(v),BackBuffer()))
        End Function

        """;

    /// <summary>Drawing into a texture buffer reaches the 3D picture at the next RenderWorld: four filled quadrants, then
    /// a CopyRect from the back buffer, then text whose pixel is found in the picture.</summary>
    [Fact]
    public void Drawing_into_a_texture_buffer_shows_at_the_next_RenderWorld()
    {
        var lines = Lines(GraphicsRun.Run(Header + Scene + """
            t=CreateTexture(64,64)
            SetBuffer TextureBuffer(t)
            Color 255,0,0 : Rect 0,0,32,32
            Color 0,255,0 : Rect 32,0,32,32
            Color 0,0,255 : Rect 0,32,32,32
            Color 255,255,255 : Rect 32,32,32,32
            SetBuffer BackBuffer()
            EntityTexture c,t
            CameraClsColor cam,0,0,0
            RenderWorld
            Print Px(0.25,0.25)+" "+Px(0.75,0.25)+" "+Px(0.25,0.75)+" "+Px(0.75,0.75)
            ClsColor 0,255,255 : Cls
            CopyRect 0,0,32,32,0,0,BackBuffer(),TextureBuffer(t)
            RenderWorld
            Print Px(0.25,0.25)+" "+Px(0.75,0.25)
            SetBuffer TextureBuffer(t)
            ClsColor 0,0,0 : Cls
            Color 255,255,255
            Text 0,0,"Hi"
            Print Hex(ReadPixel(2,8))+" "+Hex(ReadPixel(20,20))
            SetBuffer BackBuffer()
            RenderWorld
            Print ColorAt(Tx(2.5/64),Ty(8.5/64))+" "+ColorAt(Tx(20.5/64),Ty(20.5/64))

            Function ColorAt$(x,y)
                p=ReadPixel(x,y,BackBuffer())
                Return ((p Shr 16) And 255)+","+((p Shr 8) And 255)+","+(p And 255)
            End Function
            """).Output);
        Assert.Equal("FFFF0000 FF00FF00 FF0000FF FFFFFFFF", lines[0]);
        Assert.Equal("FF00FFFF FF00FF00", lines[1]);
        Assert.Equal("FFFFFFFF FF000000", lines[2]);
        var text = lines[3].Split(' ')[0].Split(',').Select(int.Parse).ToArray();
        Assert.True(text.All(c => c > 150), $"text pixel in the picture: {lines[3]}");
        Assert.Equal("0,0,0", lines[3].Split(' ')[1]);
    }

    /// <summary>Each flag changes what the picture shows: without alpha, alpha written is ignored (black shows); alpha
    /// blends (half alpha is half the red behind); masked cuts holes where alpha is 0 but a black Rect stays black (real
    /// Blitz3D 1.98 shows FF000000 and FFFF0000 there); clamp stops the scaled texture repeating; a sphere map shows the
    /// texture's middle over the whole face.</summary>
    [Fact]
    public void Texture_flags_change_the_picture()
    {
        var lines = Lines(GraphicsRun.Run(Header + Scene + """
            For fl=1 To 4 Step 3
                t=CreateTexture(64,64,fl)
                SetBuffer TextureBuffer(t)
                Color 255,255,255 : Rect 0,0,64,64
                Color 0,0,0 : Rect 32,0,32,32
                LockBuffer
                For y=32 To 63 : For x=0 To 63
                    WritePixelFast x,y,0
                Next : Next
                UnlockBuffer
                SetBuffer BackBuffer()
                EntityTexture c,t
                RenderWorld
                Print fl+": "+Px(0.25,0.25)+" "+Px(0.75,0.25)+" "+Px(0.5,0.75)
            Next
            t=CreateTexture(64,64,3)
            SetBuffer TextureBuffer(t)
            LockBuffer
            For y=0 To 63 : For x=0 To 63
                If x<32 Then WritePixelFast x,y,$80FFFFFF Else WritePixelFast x,y,$00FFFFFF
            Next : Next
            UnlockBuffer
            SetBuffer BackBuffer()
            EntityTexture c,t
            RenderWorld
            Print "2: "+ColorAt(Tx(0.25),Ty(0.5))+" "+Px(0.75,0.5)
            For fl=1 To 49 Step 48
                t=CreateTexture(64,64,fl)
                SetBuffer TextureBuffer(t)
                Color 255,0,0 : Rect 0,0,32,64
                Color 0,255,0 : Rect 32,0,32,64
                SetBuffer BackBuffer()
                ScaleTexture t,0.5,0.5
                EntityTexture c,t
                CameraClsColor cam,0,0,0
                RenderWorld
                Print fl+": "+Px(0.125,0.5)+" "+Px(0.375,0.5)+" "+Px(0.625,0.5)+" "+Px(0.875,0.5)
            Next
            For fl=1 To 65 Step 64
                t=CreateTexture(64,64,fl)
                SetBuffer TextureBuffer(t)
                Color 255,0,0 : Rect 0,0,64,64
                Color 0,255,0 : Rect 16,16,32,32
                SetBuffer BackBuffer()
                EntityTexture c,t
                RenderWorld
                Print fl+": "+Px(0.1,0.1)+" "+Px(0.5,0.5)
            Next

            Function ColorAt$(x,y)
                p=ReadPixel(x,y,BackBuffer())
                Return ((p Shr 16) And 255)+","+((p Shr 8) And 255)+","+(p And 255)
            End Function
            """).Output);
        Assert.Equal("1: FFFFFFFF FF000000 FF000000", lines[0]);
        Assert.Equal("4: FFFFFFFF FF000000 FFFF0000", lines[1]);
        var half = lines[2].Split(' ')[1].Split(',').Select(int.Parse).ToArray();
        Assert.Equal(255, half[0]);
        Assert.InRange(half[1], 120, 135);
        Assert.InRange(half[2], 120, 135);
        Assert.Equal("FFFF0000", lines[2].Split(' ')[2]);
        Assert.Equal("1: FFFF0000 FF00FF00 FFFF0000 FF00FF00", lines[3]);
        Assert.Equal("49: FFFF0000 FF00FF00 FF00FF00 FF00FF00", lines[4]);
        Assert.Equal("1: FFFF0000 FF00FF00", lines[5]);
        Assert.Equal("65: FF00FF00 FF00FF00", lines[6]);
    }

    /// <summary>LoadAnimTexture frames in the picture: EntityTexture with a frame shows that frame (strip.bmp frames are
    /// filled red, green, blue, yellow).</summary>
    [Fact]
    public void An_animation_frame_shows_in_the_picture() =>
        Assert.Equal("FFFF0000 FF00FF00 FF0000FF FFFFFF00\n", GraphicsRun.Run(Header + Scene + """
            a=LoadAnimTexture(Asset$+"strip.bmp",1,6,5,0,4)
            s$=""
            For k=0 To 3
                EntityTexture c,a,k
                RenderWorld
                s$=s$+Px(5.5/8,1.5/8)+" "
            Next
            Print Trim(s$)
            """).Output);

    /// <summary>Review Focus 2: FreeTexture while the texture is applied leaves it drawn, and its buffer (taken before)
    /// still draws into it; when the entity goes too, the buffer is gone: being the current buffer, the front buffer
    /// becomes current at the next RenderWorld (as FreeImage does), never a GPU object used after disposal.</summary>
    [Fact]
    public void FreeTexture_while_applied_keeps_it_drawn_until_the_last_holder_goes() =>
        Assert.Equal("FF00FF00\nFF0000FF\n1\nFFFF0000\n1\n", GraphicsRun.Run(Header + Scene + """
            t=CreateTexture(16,16)
            tb=TextureBuffer(t)
            SetBuffer tb : ClsColor 0,255,0 : Cls : SetBuffer BackBuffer()
            EntityTexture c,t
            FreeTexture t
            RenderWorld
            Print Px(0.5,0.5)
            SetBuffer tb : ClsColor 0,0,255 : Cls : SetBuffer BackBuffer()
            RenderWorld
            Print Px(0.5,0.5)
            SetBuffer tb
            FreeEntity c
            Rect 0,0,4,4
            RenderWorld
            Print GraphicsBuffer()=FrontBuffer()
            Print Px(0.5,0.5)
            t=CreateTexture(16,16)
            SetBuffer TextureBuffer(t)
            ClearWorld
            Rect 0,0,4,4
            RenderWorld
            Print GraphicsBuffer()=FrontBuffer()
            """).Output);

    /// <summary>Alpha across the alpha-keeping boundary (confirmed on Blitz3D 1.98, oracle, 2026-11-26): the display keeps
    /// no alpha, so CopyRect from the back buffer after RenderWorld (where a multiply-blended, half-transparent cube left
    /// alpha below 1 in Bolt's target) into a texture with an alpha channel gives opaque pixels; CopyPixel and
    /// CopyPixelFast between two alpha textures keep the alpha, and into a texture without alpha make it opaque.</summary>
    [Fact]
    public void Copies_keep_alpha_only_between_canvases_that_keep_it() =>
        Assert.Equal("000000FF 000000FF\n80112233\n80112233\nFF112233\n", GraphicsRun.Output(Header + """
            SetBuffer BackBuffer()
            cam=CreateCamera()
            CameraClsColor cam,40,80,120
            c=CreateCube() : PositionEntity c,0,0,5 : EntityBlend c,2 : EntityAlpha c,.5 : EntityColor c,128,128,128 : EntityFX c,1
            RenderWorld
            t=CreateTexture(64,64,3)
            CopyRect 128,88,64,64,0,0,BackBuffer(),TextureBuffer(t)
            Print Hex((ReadPixel(32,32,TextureBuffer(t)) Shr 24) And 255)+" "+Hex((ReadPixel(0,0,TextureBuffer(t)) Shr 24) And 255)
            a=CreateTexture(4,4,3) : b=CreateTexture(4,4,3)
            WritePixel 1,1,$80112233,TextureBuffer(a)
            CopyPixel 1,1,TextureBuffer(a),2,2,TextureBuffer(b)
            Print Hex(ReadPixel(2,2,TextureBuffer(b)))
            LockBuffer TextureBuffer(a) : LockBuffer TextureBuffer(b)
            CopyPixelFast 1,1,TextureBuffer(a),3,3,TextureBuffer(b)
            UnlockBuffer TextureBuffer(b) : UnlockBuffer TextureBuffer(a)
            Print Hex(ReadPixel(3,3,TextureBuffer(b)))
            p=CreateTexture(4,4,1)
            CopyPixel 1,1,TextureBuffer(a),0,0,TextureBuffer(p)
            Print Hex(ReadPixel(0,0,TextureBuffer(p)))
            End
            """));
}

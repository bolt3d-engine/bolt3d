namespace Bolt.Blitz.SmokeTests;

/// <summary>The sprite and plane commands (Milestone 3 task B3) in the picture: Bolt-only checks of specific pixels
/// (pictures are never compared with real Blitz3D), and the wrong-kind messages (Bolt's always-on checks with Blitz3D's
/// debug-mode texts). Every scene is a camera at the origin looking along +z with zoom 1 on a 320x240 display, so the
/// world point (x,y,z) is drawn at pixel (160+160*x/z, 120-160*y/z). The numbers a program reads back (EntityClass,
/// LoadSprite's 0) are compared with real Blitz3D in <see cref="World3DTerrainTests"/>.</summary>
[Collection(WindowCollection.Name)]
[Trait("Category", "Gpu")]
public sealed class World3DSpritePlaneTests
{
    static string[] Lines(string output) => output.TrimEnd('\n').Split('\n');

    const string Header = """
        Graphics3D 320,240,0,2
        SetBuffer BackBuffer()
        cam=CreateCamera()

        Function ColorAt$(x,y)
            p=ReadPixel(x,y,BackBuffer())
            Return ((p Shr 16) And 255)+","+((p Shr 8) And 255)+","+(p And 255)
        End Function

        Function Halves(a,b)
            t=CreateTexture(64,64)
            SetBuffer TextureBuffer(t)
            Color (a Shr 16) And 255,(a Shr 8) And 255,a And 255 : Rect 0,0,32,64
            Color (b Shr 16) And 255,(b Shr 8) And 255,b And 255 : Rect 32,0,32,64
            SetBuffer BackBuffer()
            Return t
        End Function

        """;

    static int[] Rgb(string text) => text.Split(',').Select(int.Parse).ToArray();

    static void Near(string expected, string actual, int tolerance = 2)
    {
        var e = Rgb(expected);
        var a = Rgb(actual);
        Assert.True(e.Zip(a).All(p => Math.Abs(p.First - p.Second) <= tolerance), $"expected about {expected}, got {actual}");
    }

    /// <summary>One scene with all three kinds: a full-bright terrain with a texture of blue and yellow halves (one
    /// texture repeat per grid square: u is the terrain-space x), a full-bright plane below it with a texture of red and
    /// green halves scaled 8 (one repeat per 8 units: red for x in 0..4, green for -4..0; unscaled it would be the other
    /// way round at the two points read), and four full-bright sprites, one per view mode, each turned 60 degrees about
    /// y: free and upright face the camera whatever the entity's turn (full width), fixed and upright 2 keep the turn
    /// (half width).</summary>
    [Fact]
    public void Terrain_plane_and_sprites_in_one_picture()
    {
        var lines = Lines(GraphicsRun.Run(Header + """
            CameraClsColor cam,0,0,0
            t=CreateTerrain(8) : PositionEntity t,1,-1.5,4 : EntityFX t,1
            EntityTexture t,Halves($0000FF,$FFFF00)
            pl=CreatePlane() : PositionEntity pl,0,-2,0 : EntityFX pl,1
            pt=Halves($FF0000,$00FF00) : ScaleTexture pt,8,8 : EntityTexture pl,pt
            Dim s(4)
            For m=1 To 4
                s(m)=CreateSprite() : SpriteViewMode s(m),m
                PositionEntity s(m),-6+m*3-1.5,1.5,10 : TurnEntity s(m),0,60,0
            Next
            EntityColor s(1),255,0,0 : EntityColor s(2),0,255,0 : EntityColor s(3),0,0,255 : EntityColor s(4),255,255,0
            RenderWorld
            Print ColorAt(225,150)+" "+ColorAt(235,150)
            Print ColorAt(125,160)+" "+ColorAt(175,160)
            o$="" : For m=1 To 4 : o$=o$+ColorAt(40+m*48,96)+" " : Next : Print Trim(o$)
            o$="" : For m=1 To 4 : o$=o$+ColorAt(52+m*48,96)+" " : Next : Print Trim(o$)
            ScaleTexture pt,1,1
            RenderWorld
            Print ColorAt(125,160)+" "+ColorAt(175,160)
            End
            """).Output);
        Assert.Equal("0,0,255 255,255,0", lines[0]);   // terrain: blue then yellow half of one grid square
        Assert.Equal("0,255,0 255,0,0", lines[1]);     // plane, texture scaled 8
        Assert.Equal("255,0,0 0,255,0 0,0,255 255,255,0", lines[2]);   // each sprite's centre
        Assert.Equal("255,0,0 0,0,0 0,0,255 0,0,0", lines[3]);         // 12 pixels right: free and upright only
        Assert.Equal("255,0,0 0,255,0", lines[4]);     // the same plane points with the texture unscaled
    }

    /// <summary>LoadSprite's blend from the flags asked for, over a known background (40,80,120): a plain texture is
    /// added, an alpha texture (flag 2) blended by its alpha, a masked one (flag 4) drawn opaque with holes where the
    /// image is black; the image's left is the sprite's left. The sprites are full bright.</summary>
    [Fact]
    public void LoadSprite_chooses_the_blend_from_the_flags()
    {
        var plain = TestImageFiles.Bmp("plain-643219.bmp", 8, 8, (x, y) => 0x643219);
        var alpha = TestImageFiles.Png("alpha-c86400-80.png", 8, 8, (x, y) => 0x80C86400);
        var masked = TestImageFiles.Bmp("masked-left-black.bmp", 8, 8, (x, y) => x < 4 ? 0x000000 : 0xDC1E1E);
        var lines = Lines(GraphicsRun.Run(Header + $"""
            CameraClsColor cam,40,80,120
            a=LoadSprite("{plain}") : PositionEntity a,-3,0,5
            b=LoadSprite("{alpha}",2) : PositionEntity b,0,0,5
            c=LoadSprite("{masked}",4) : PositionEntity c,3,0,5
            RenderWorld
            Print ColorAt(64,120)+" "+ColorAt(160,120)
            Print ColorAt(240,120)+" "+ColorAt(272,120)
            End
            """).Output);
        Near("140,130,145", lines[0].Split(' ')[0]);
        Near("120,90,60", lines[0].Split(' ')[1]);
        Assert.Equal("40,80,120 220,30,30", lines[1]);
    }

    /// <summary>Sprites take EntityColor, EntityAlpha, EntityBlend, EntityFX and EntityTexture as models do, over the
    /// background (40,80,120): a white sprite at alpha 0.5 is half way; a coloured one with blend 3 is added; one
    /// textured with red and green halves shows them left and right; with EntityFX 0 and no light it is darker than
    /// full bright (lit by the ambient light only).</summary>
    [Fact]
    public void Sprites_respond_to_the_entity_brush_commands()
    {
        var lines = Lines(GraphicsRun.Run(Header + """
            CameraClsColor cam,40,80,120
            a=CreateSprite() : PositionEntity a,-3,1.5,5 : EntityAlpha a,0.5
            b=CreateSprite() : PositionEntity b,0,1.5,5 : EntityColor b,100,50,25 : EntityBlend b,3
            c=CreateSprite() : PositionEntity c,3,1.5,5 : EntityTexture c,Halves($FF0000,$00FF00)
            d=CreateSprite() : PositionEntity d,0,-1.5,5 : EntityFX d,0
            RenderWorld
            Print ColorAt(64,72)+" "+ColorAt(160,72)
            Print ColorAt(240,72)+" "+ColorAt(272,72)
            Print ColorAt(160,168)
            End
            """).Output);
        Near("147,167,187", lines[0].Split(' ')[0]);
        Near("140,130,145", lines[0].Split(' ')[1]);
        Assert.Equal("255,0,0 0,255,0", lines[1]);
        var lit = Rgb(lines[2]);
        Assert.True(lit.All(c => c is > 20 and < 200) && lit[0] == lit[1] && lit[1] == lit[2], $"ambient-lit white: {lines[2]}");
    }

    /// <summary>RotateSprite, ScaleSprite and HandleSprite change what a sprite covers: scaled 2 by 1 it reaches twice
    /// as far sideways; rotated 90 that becomes up and down; with the handle at (1,1) its corner sits at its position.</summary>
    [Fact]
    public void RotateSprite_ScaleSprite_and_HandleSprite_move_the_quad()
    {
        var lines = Lines(GraphicsRun.Run(Header + """
            CameraClsColor cam,0,0,0
            s=CreateSprite() : PositionEntity s,0,0,10
            ScaleSprite s,2,1
            RenderWorld
            Print ColorAt(184,120)+" "+ColorAt(160,140)
            RotateSprite s,90
            RenderWorld
            Print ColorAt(184,120)+" "+ColorAt(160,140)
            RotateSprite s,0 : ScaleSprite s,1,1 : HandleSprite s,1,1
            RenderWorld
            Print ColorAt(150,130)+" "+ColorAt(170,110)
            End
            """).Output);
        Assert.Equal("255,255,255 0,0,0", lines[0]);
        Assert.Equal("0,0,0 255,255,255", lines[1]);
        Assert.Equal("255,255,255 0,0,0", lines[2]);
    }

    /// <summary>Planes take EntityColor, EntityAlpha and EntityTexture as models do: a full-bright blue plane, then at
    /// alpha 0.5 over the background, then textured (seen at the point (0,-2,4), u = 0, the left of the texture).</summary>
    [Fact]
    public void Planes_respond_to_the_entity_brush_commands()
    {
        var lines = Lines(GraphicsRun.Run(Header + """
            CameraClsColor cam,40,80,120
            p=CreatePlane() : PositionEntity p,0,-2,0 : EntityFX p,1 : EntityColor p,0,0,255
            RenderWorld
            Print ColorAt(160,200)+" "+ColorAt(160,60)
            EntityAlpha p,0.5
            RenderWorld
            Print ColorAt(160,200)
            EntityAlpha p,1 : EntityColor p,255,255,255 : EntityTexture p,Halves($00FF00,$FF0000)
            RenderWorld
            Print ColorAt(166,200)
            End
            """).Output);
        Assert.Equal("0,0,255 40,80,120", lines[0]);
        Near("20,40,187", lines[1]);
        Assert.Equal("0,255,0", lines[2]);
    }

    /// <summary>Bolt's always-on checks with Blitz3D's debug-mode texts: debugSprite checks a model first, then the
    /// kind; debugMesh rejects sprites and planes (models that are not meshes); a sprite handle is no surface.</summary>
    [Theory]
    [InlineData("Graphics 160,120,0,2 : s=CreateSprite()", "3D Graphics mode not set")]
    [InlineData("Graphics 160,120,0,2 : s=LoadSprite(\"a.bmp\")", "3D Graphics mode not set")]
    [InlineData("Graphics 160,120,0,2 : p=CreatePlane()", "3D Graphics mode not set")]
    [InlineData("Graphics3D 160,120,0,2 : s=CreateSprite(999)", "Parent entity does not exist")]
    [InlineData("Graphics3D 160,120,0,2 : s=LoadSprite(\"nothere.bmp\",1,999)", "Parent entity does not exist")]
    [InlineData("Graphics3D 160,120,0,2 : p=CreatePlane(1,999)", "Parent entity does not exist")]
    [InlineData("Graphics3D 160,120,0,2 : p=CreatePlane(0)", "Illegal number of segments")]
    [InlineData("Graphics3D 160,120,0,2 : p=CreatePlane(21)", "Illegal number of segments")]
    [InlineData("Graphics3D 160,120,0,2 : RotateSprite 999,10", "Entity does not exist")]
    [InlineData("Graphics3D 160,120,0,2 : s=CreateSprite() : FreeEntity s : ScaleSprite s,1,1", "Entity does not exist")]
    [InlineData("Graphics3D 160,120,0,2 : RotateSprite CreateTerrain(4),10", "Entity is not a sprite")]
    [InlineData("Graphics3D 160,120,0,2 : ScaleSprite CreatePlane(),1,1", "Entity is not a sprite")]
    [InlineData("Graphics3D 160,120,0,2 : HandleSprite CreateCube(),1,1", "Entity is not a sprite")]
    [InlineData("Graphics3D 160,120,0,2 : SpriteViewMode CreatePivot(),1", "Entity is not a model")]
    [InlineData("Graphics3D 160,120,0,2 : RotateSprite CreateCamera(),1", "Entity is not a model")]
    [InlineData("Graphics3D 160,120,0,2 : Print CountSurfaces(CreateSprite())", "Entity is not a mesh")]
    [InlineData("Graphics3D 160,120,0,2 : Print CountSurfaces(CreatePlane())", "Entity is not a mesh")]
    [InlineData("Graphics3D 160,120,0,2 : Print CountSurfaces(CopyEntity(CreateSprite()))", "Entity is not a mesh")]
    [InlineData("Graphics3D 160,120,0,2 : s=GetSurface(CreatePlane(),1)", "Entity is not a mesh")]
    [InlineData("Graphics3D 160,120,0,2 : s=CreateSurface(CreateSprite())", "Entity is not a mesh")]
    [InlineData("Graphics3D 160,120,0,2 : m=CopyMesh(CreateSprite())", "Entity is not a mesh")]
    [InlineData("Graphics3D 160,120,0,2 : AddMesh CreateCube(),CreatePlane()", "Entity is not a mesh")]
    [InlineData("Graphics3D 160,120,0,2 : Print MeshWidth(CreatePlane())", "Entity is not a mesh")]
    [InlineData("Graphics3D 160,120,0,2 : v=AddVertex(CreateSprite(),0,0,0)", "Surface does not exist")]
    public void Bad_sprite_and_plane_arguments_are_errors(string source, string message) =>
        Assert.Equal(message, GraphicsRun.Fails(source).BlitzMessage);
}

namespace Bolt.Blitz.SmokeTests;

/// <summary>SceneTexture() (Milestone 5, Bolt's own command): the one texture that shows the picture behind the surface
/// being drawn. A "glass" is a quad over the middle of the screen whose texture coordinates are its place on the screen,
/// showing the scene texture times its colour. Also the plan's Review Focus 2 for it: the scene texture "freed", drawn
/// into, rendered into, and what shows it freed between renders. There is no real Blitz3D to compare with: the numbers
/// are Bolt's own.</summary>
[Collection(WindowCollection.Name)]
[Trait("Category", "Gpu")]
public sealed class World3DSceneTextureTests
{
    /// <summary>A camera at the origin clearing to $285078 and a glass over the pixels (80,60)..(240,180), coloured red:
    /// through it only the red of what is behind shows.</summary>
    const string Setup = """
        Graphics3D 320,240,0,2
        cam=CreateCamera()
        CameraClsColor cam,40,80,120
        glass=CreateMesh()
        s=CreateSurface(glass)
        AddVertex s,-1,0.75,2,0.25,0.25
        AddVertex s,1,0.75,2,0.75,0.25
        AddVertex s,1,-0.75,2,0.75,0.75
        AddVertex s,-1,-0.75,2,0.25,0.75
        AddTriangle s,0,1,2
        AddTriangle s,0,2,3
        EntityFX glass,1+16
        EntityColor glass,255,0,0
        st=SceneTexture()
        EntityTexture glass,st

        """;

    /// <summary>Prints the display's colour inside the glass and beside it.</summary>
    const string PrintBoth = """
        Print Right(Hex(ReadPixel(160,120)),6)+" "+Right(Hex(ReadPixel(10,10)),6)

        """;

    static string Run(string program) => GraphicsRun.Run(Setup + program, null).Output;

    static string Text(BlitzRuntimeException e) => System.Text.RegularExpressions.Regex.Replace(e.Message, @"^m\.bb\(\d+\): ", "");

    /// <summary>The runtime error's text without its "m.bb(line): " prefix.</summary>
    static string Fails(string program) => Text(GraphicsRun.Fails(Setup + program));

    [Fact]
    public void A_glass_shows_what_is_behind_it_times_its_colour() =>
        Assert.Equal("280000 285078\n003C00 285078\n", Run("""
            RenderWorld
            """ + "\n" + PrintBoth + """
            ; something behind the glass, and the glass green
            wall=CreateCube()
            ScaleEntity wall,50,50,1
            PositionEntity wall,0,0,100
            EntityFX wall,1
            EntityColor wall,200,60,90
            EntityColor glass,0,255,0
            CameraViewport cam,40,30,240,180
            CameraClsMode cam,0,1
            RenderWorld
            """ + "\n" + PrintBoth));

    [Fact]
    public void SceneTexture_gives_the_same_handle_every_time_and_always_has_the_displays_size() =>
        Assert.Equal("1 1\n320 240\n320 240\n320 240\n", Run("""
            Print (st<>0)+" "+(SceneTexture()=st)
            Print TextureWidth(st)+" "+TextureHeight(st)
            RenderWorld
            Print TextureWidth(st)+" "+TextureHeight(st)
            ; rendered into a smaller texture with the glass in view: still the display's size
            small=CreateTexture(64,32)
            RenderCamera cam,small
            b=GetEntityBrush(glass)
            Print TextureWidth(GetBrushTexture(b))+" "+TextureHeight(st)
            """));

    [Fact]
    public void Texture_settings_work_on_it_as_on_any_texture() =>
        // moved right by a quarter of the screen, the glass's middle shows what is at (240,120): a white box there
        Assert.Equal("FF0000 280000\n", Run("""
            box=CreateCube()
            ScaleEntity box,0.2,0.2,0.2
            PositionEntity box,1,0,2
            EntityFX box,1
            PositionTexture st,-0.25,0
            RenderWorld
            Print Right(Hex(ReadPixel(160,120)),6)+" "+Right(Hex(ReadPixel(100,120)),6)
            """));

    // ----- Review Focus 2: the scene texture "freed", drawn into, rendered into -----

    [Fact]
    public void FreeTexture_on_it_does_nothing() =>
        Assert.Equal("1\n280000 285078\n", Run("""
            FreeTexture st
            FreeTexture st
            Print SceneTexture()=st
            RenderWorld
            """ + "\n" + PrintBoth));

    [Fact]
    public void ClearWorld_leaves_it_to_the_world() =>
        Assert.Equal("1\n320 240\nok\n", Run("""
            ClearWorld
            Print SceneTexture()=st
            Print TextureWidth(st)+" "+TextureHeight(st)
            cam=CreateCamera()
            c=CreateCube()
            PositionEntity c,0,0,5
            EntityTexture c,st
            RenderWorld
            Print "ok"
            """));

    [Fact]
    public void A_handle_from_GetBrushTexture_is_freed_as_any_other_and_the_scene_texture_lives_on() =>
        Assert.Equal("1\n280000 285078\n", Run("""
            b=GetEntityBrush(glass)
            t=GetBrushTexture(b)
            Print t<>st
            FreeTexture t
            FreeBrush b
            RenderWorld
            """ + "\n" + PrintBoth));

    [Theory]
    [InlineData("b=TextureBuffer(st)")]
    [InlineData("b=TextureBuffer(st,0)")]
    [InlineData("RenderCamera cam,st")]
    [InlineData("RenderCamera cam,st,0")]
    [InlineData("SetCubeFace st,1")]
    [InlineData("b=GetEntityBrush(glass) : b2=TextureBuffer(GetBrushTexture(b))")]
    [InlineData("b=GetEntityBrush(glass) : RenderCamera cam,GetBrushTexture(b)")]
    public void Drawing_into_it_is_a_runtime_error(string line) =>
        Assert.Equal("The scene texture cannot be drawn into", Fails(line + "\n"));

    [Fact]
    public void What_shows_it_freed_between_renders_and_a_new_world_leave_nothing_broken() =>
        Assert.Equal("280000 285078\n285078 285078\nok\n", Run("""
            RenderWorld
            """ + "\n" + PrintBoth + """
            FreeEntity glass
            RenderWorld
            """ + "\n" + PrintBoth + """
            Graphics3D 320,240,0,2
            cam=CreateCamera()
            c=CreateCube()
            PositionEntity c,0,0,5
            EntityTexture c,SceneTexture()
            RenderWorld
            AntiAlias True
            RenderWorld
            EndGraphics
            Print "ok"
            """));

    [Fact]
    public void SceneTexture_needs_the_3D_mode() =>
        Assert.Equal("3D Graphics mode not set", Text(GraphicsRun.Fails("""
            Graphics 320,240,0,2
            t=SceneTexture()
            """)));
}

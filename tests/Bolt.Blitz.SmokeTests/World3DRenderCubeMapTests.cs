namespace Bolt.Blitz.SmokeTests;

/// <summary>RenderCubeMap (Milestone 5, Bolt's own command): the six faces of a cube texture drawn from an entity's world
/// position, the entity (with its children) left out of its own map, a camera's settings used, the texture buffer reading
/// the result, drawing into a face after the render landing over it, the errors, and the plan's Review Focus (a cube
/// texture freed between calls, the entity showing the cube it draws into, 100 calls in a frame). There is no real
/// Blitz3D to compare with: the numbers are Bolt's own.</summary>
[Collection(WindowCollection.Name)]
[Trait("Category", "Gpu")]
public sealed class World3DRenderCubeMapTests
{
    /// <summary>Full-bright walls around the origin, 3 away: red on +X (face 2, right), blue on -X (face 0, left), nothing
    /// forward, backward, up or down; a 64x64 cube texture <c>tex</c>; a pivot <c>probe</c> at the origin.</summary>
    const string Setup = """
        Graphics3D 320,240,0,2
        Function Wall(x#,y#,z#,sx#,sy#,sz#,r,g,b)
            w=CreateCube()
            ScaleEntity w,sx,sy,sz
            PositionEntity w,x,y,z
            EntityColor w,r,g,b
            EntityFX w,1
            Return w
        End Function
        Function Px$(tex,face)
            SetCubeFace tex,face
            Return Hex(ReadPixel(32,32,TextureBuffer(tex)))
        End Function
        Wall 3,0,0, .1,3,3, 255,0,0
        Wall -3,0,0, .1,3,3, 0,0,255
        tex=CreateTexture(64,64,1+128)
        probe=CreatePivot()

        """;

    static string Run(string program) =>
        GraphicsRun.Run(Setup + program, null, typeof(CubeProbe), typeof(World3DRenderCameraTests.Probes)).Output;

    /// <summary>The runtime error's text without its "m.bb(line): " prefix.</summary>
    static string Fails(string program) => Text(GraphicsRun.Fails(Setup + program, typeof(CubeProbe)));

    static string Text(BlitzRuntimeException e) => System.Text.RegularExpressions.Regex.Replace(e.Message, @"^m\.bb\(\d+\): ", "");

    [Fact]
    public void The_faces_show_what_lies_in_each_direction_from_the_entity() =>
        Assert.Equal("FF0000FF FF000000 FFFF0000 FF000000 FF000000 FF000000\nFF0000FF FFFF0000\n", Run("""
            RenderCubeMap probe,tex
            s$=""
            For f=0 To 5 : s=s+Hex(ProbeCubeFacePixel(tex,0,f,32,32))+" " : Next
            Print Trim(s)
            ; from beside the blue wall, looking right across the origin, the red wall is still to the right
            PositionEntity probe,-1.5,0,0
            RenderCubeMap probe,tex
            Print Hex(ProbeCubeFacePixel(tex,0,0,32,32))+" "+Hex(ProbeCubeFacePixel(tex,0,2,32,32))
            """));

    /// <summary>The brief's scene: a full-bright sphere at the origin with the rendered map (reflection, the default
    /// mode), seen from far along +Z: its right side shows the red wall, its left the blue one.</summary>
    [Fact]
    public void A_sphere_with_its_rendered_cube_map_shows_the_red_wall_on_its_red_facing_side() =>
        Assert.Equal("FFFF0000\nFF0000FF\n", Run("""
            cam=CreateCamera()
            PositionEntity cam,0,0,-50
            CameraZoom cam,25
            sphere=CreateSphere(48)
            EntityFX sphere,1
            EntityTexture sphere,tex
            RenderCubeMap sphere,tex
            RenderWorld
            CameraProject cam,0.9,0,-0.43
            Print Hex(ReadPixel(ProjectedX(),ProjectedY()))
            CameraProject cam,-0.9,0,-0.43
            Print Hex(ReadPixel(ProjectedX(),ProjectedY()))
            """));

    [Fact]
    public void The_entity_and_its_children_are_not_in_their_own_map() =>
        Assert.Equal("FFFF0000 FF0000FF\nFF00FF00 FF00FF00\nFF00FF00 FF0000FF\n", Run("""
            ; a two-sided cube around its own position (seen from inside too) and a child between it and the red wall
            body=CreateCube()
            ScaleEntity body,2,2,2
            EntityColor body,0,255,0
            EntityFX body,1+16
            child=CreateCube(body)
            PositionEntity child,1.25,0,0
            ScaleEntity child,.1,.1,.1
            EntityColor child,0,255,0
            EntityFX child,1
            RenderCubeMap body,tex
            Print Px(tex,2)+" "+Px(tex,0)
            ; seen from the probe at the same place, both are in the map
            RenderCubeMap probe,tex
            Print Px(tex,2)+" "+Px(tex,0)
            EntityFX body,1
            RenderCubeMap probe,tex
            Print Px(tex,2)+" "+Px(tex,0)
            """));

    [Fact]
    public void A_camera_entity_s_range_and_clear_colour_are_used() =>
        Assert.Equal("FFFF0000 FF0000A0\nFF0000A0 FF0000A0\n", Run("""
            c=CreateCamera()
            HideEntity c
            CameraClsColor c,0,0,160
            RenderCubeMap c,tex
            Print Px(tex,2)+" "+Px(tex,1)
            CameraRange c,0.1,2
            RenderCubeMap c,tex
            Print Px(tex,2)+" "+Px(tex,1)
            """));

    [Fact]
    public void A_face_buffer_made_before_or_after_the_command_reads_the_rendered_pixels() =>
        Assert.Equal("FF000000\nFFFF0000\nFF0000FF\nFF000000\n", Run("""
            SetCubeFace tex,2
            b=TextureBuffer(tex)
            Print Hex(ReadPixel(32,32,b))
            RenderCubeMap probe,tex
            Print Hex(ReadPixel(32,32,b))
            SetCubeFace tex,0
            Print Hex(ReadPixel(32,32,b))
            SetCubeFace tex,4
            Print Hex(ReadPixel(32,32,b))
            """));

    [Fact]
    public void Drawing_into_a_face_after_the_render_lands_over_it_and_reaches_the_cube_at_RenderWorld() =>
        Assert.Equal("FF00FF00 FFFF0000\nFF00FF00 FFFF0000 FF0000FF\n", Run("""
            SetCubeFace tex,2
            b=TextureBuffer(tex)
            x=ReadPixel(0,0,b)
            RenderCubeMap probe,tex
            SetBuffer b
            Color 0,255,0
            Rect 0,0,8,8
            SetBuffer BackBuffer()
            Print Hex(ReadPixel(4,4,b))+" "+Hex(ReadPixel(32,32,b))
            RenderWorld
            Print Hex(ProbeCubeFacePixel(tex,0,2,4,4))+" "+Hex(ProbeCubeFacePixel(tex,0,2,32,32))+" "+Hex(ProbeCubeFacePixel(tex,0,0,32,32))
            """));

    // ----- errors -----

    [Fact]
    public void A_texture_that_is_not_a_cube_map_is_refused() =>
        Assert.Equal("Texture is not a cube map", Fails("""
            t2=CreateTexture(64,64)
            RenderCubeMap probe,t2
            """));

    [Fact]
    public void An_entity_that_does_not_exist_is_refused() =>
        Assert.Equal("Entity does not exist", Fails("""
            FreeEntity probe
            RenderCubeMap probe,tex
            """));

    [Fact]
    public void A_freed_texture_is_refused() =>
        Assert.Equal("Texture does not exist", Fails("""
            RenderCubeMap probe,tex
            FreeTexture tex
            RenderCubeMap probe,tex
            """));

    [Fact]
    public void RenderCubeMap_needs_the_3D_mode() =>
        Assert.Equal("3D Graphics mode not set", Text(GraphicsRun.Fails("""
            Graphics 320,240,0,2
            RenderCubeMap 1,1
            """)));

    // ----- Review Focus -----

    [Fact]
    public void A_cube_texture_freed_between_calls_while_a_surface_holds_it_leaves_nothing_broken() =>
        Assert.Equal("FFFF0000\nFFFF0000\nok\n", Run("""
            ball=CreateSphere()
            PositionEntity ball,0,10,0
            EntityTexture ball,tex
            SetCubeFace tex,2
            b=TextureBuffer(tex)
            RenderCubeMap probe,tex
            Print Hex(ReadPixel(32,32,b))
            FreeTexture tex
            RenderWorld
            FreeEntity ball
            RenderWorld
            t2=CreateTexture(64,64,1+128)
            RenderCubeMap probe,t2
            Print Px(t2,2)
            RenderWorld
            Print "ok"
            """));

    /// <summary>What shows the cube is left out of it (a draw cannot sample the cube it draws into): a green cube between
    /// the probe and the red wall that shows <c>tex</c> is not in the right face; the entity may show its own map.</summary>
    [Fact]
    public void What_shows_the_cube_is_left_out_of_it_and_the_entity_may_show_its_own_map() =>
        Assert.Equal("FFFF0000\nFFFF0000\nFF00FF00\n", Run("""
            screen=CreateCube()
            PositionEntity screen,1.5,0,0
            ScaleEntity screen,.2,.5,.5
            EntityColor screen,0,255,0
            EntityFX screen,1
            EntityTexture screen,tex
            RenderCubeMap probe,tex
            Print Px(tex,2)
            sphere=CreateSphere()
            EntityTexture sphere,tex
            RenderCubeMap sphere,tex
            RenderWorld
            Print Px(tex,2)
            ; showing another texture (white), the cube is in the map again
            white=CreateTexture(4,4)
            SetBuffer TextureBuffer(white)
            Color 255,255,255 : Rect 0,0,4,4
            SetBuffer BackBuffer()
            EntityTexture screen,white
            RenderCubeMap sphere,tex
            Print Px(tex,2)
            """));

    [Fact]
    public void A_hundred_calls_in_a_frame_reuse_the_face_targets() =>
        Assert.Equal("0\nFFFF0000\n", Run("""
            SetCubeFace tex,2
            b=TextureBuffer(tex)
            For i=1 To 3 : RenderCubeMap probe,tex : Next
            a=ProbeLiveResources()
            For i=1 To 100
                RenderCubeMap probe,tex
                If i Mod 10=0 Then x=ReadPixel(32,32,b)
            Next
            Print ProbeLiveResources()-a
            Print Hex(ReadPixel(32,32,b))
            """));
}

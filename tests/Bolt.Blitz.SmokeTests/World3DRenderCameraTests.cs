using Bolt.Scene;

namespace Bolt.Blitz.SmokeTests;

/// <summary>RenderCamera (Milestone 5, Bolt's own command): a camera drawn into a texture, the texture's buffer reading the
/// result, drawing into the buffer reaching the texture over it, the errors, and the plan's Review Focus 2 (a texture freed
/// between renders, a camera looking at a surface that shows its own target) and 3 (a 1x1 texture, a viewport larger than
/// the texture, 1000 renders in a frame). There is no real Blitz3D to compare with: the numbers are Bolt's own.</summary>
[Collection(WindowCollection.Name)]
[Trait("Category", "Gpu")]
public sealed class World3DRenderCameraTests
{
    /// <summary>A hidden helper camera at the origin (viewport 64x64, clearing to $0000A0) and a full-bright red cube
    /// straight ahead of it at z = 5; a 64x64 texture <c>tex</c>.</summary>
    const string Setup = """
        Graphics3D 320,240,0,2
        helper=CreateCamera()
        HideEntity helper
        CameraViewport helper,0,0,64,64
        CameraClsColor helper,0,0,160
        cube=CreateCube()
        PositionEntity cube,0,0,5
        EntityColor cube,255,0,0
        EntityFX cube,1
        tex=CreateTexture(64,64)

        """;

    public static class Probes
    {
        /// <summary>The texture's engine pixel at (x, y) as $AARRGGBB, read from the GPU.</summary>
        [BlitzCommand] public static int ProbeTexturePixel(BlitzRuntime runtime, int texture, int x, int y)
        {
            var t = Blitz3DState.Of(runtime).Texture(texture);
            var p = t.GetPixels()[y * t.Width + x];
            return (p.A << 24) | (p.R << 16) | (p.G << 8) | p.B;
        }

        /// <summary>How many GPU objects are alive.</summary>
        [BlitzCommand] public static int ProbeLiveResources(BlitzRuntime runtime) => Diagnostics.LiveGraphicsResources;
    }

    static string Run(string program) => GraphicsRun.Run(Setup + program, null, typeof(Probes)).Output;

    /// <summary>The runtime error's text without its "m.bb(line): " prefix.</summary>
    static string Fails(string program) => Text(GraphicsRun.Fails(Setup + program, typeof(Probes)));

    static string Text(BlitzRuntimeException e) => System.Text.RegularExpressions.Regex.Replace(e.Message, @"^m\.bb\(\d+\): ", "");

    [Fact]
    public void The_texture_buffer_reads_what_was_rendered_whether_made_before_or_after() =>
        Assert.Equal("FF000000\nFFFF0000 FF0000A0\nFFFF0000 FF0000A0\n", Run("""
            b=TextureBuffer(tex)
            Print Hex(ReadPixel(32,32,b))
            RenderCamera helper,tex
            Print Hex(ReadPixel(32,32,b))+" "+Hex(ReadPixel(2,2,b))
            t2=CreateTexture(64,64)
            RenderCamera helper,t2,0
            Print Hex(ReadPixel(32,32,TextureBuffer(t2)))+" "+Hex(ReadPixel(2,2,TextureBuffer(t2)))
            """));

    [Fact]
    public void Drawing_into_the_buffer_after_a_render_lands_over_it_and_reaches_the_texture_at_RenderWorld() =>
        Assert.Equal("FF00FF00 FFFF0000 FF0000A0\nFF00FF00 FFFF0000 FF0000A0\n", Run("""
            b=TextureBuffer(tex)
            RenderCamera helper,tex
            SetBuffer b
            Color 0,255,0
            Rect 0,0,8,8
            SetBuffer BackBuffer()
            Print Hex(ReadPixel(4,4,b))+" "+Hex(ReadPixel(32,32,b))+" "+Hex(ReadPixel(20,2,b))
            RenderWorld
            Print Hex(ProbeTexturePixel(tex,4,4))+" "+Hex(ProbeTexturePixel(tex,32,32))+" "+Hex(ProbeTexturePixel(tex,20,2))
            """));

    [Fact]
    public void Drawing_into_the_buffer_before_a_render_is_kept_by_a_camera_that_does_not_clear() =>
        Assert.Equal("FF00FF00 FFFF0000 FF000000\n", Run("""
            b=TextureBuffer(tex)
            SetBuffer b
            Color 0,255,0
            Rect 0,0,8,8
            SetBuffer BackBuffer()
            CameraClsMode helper,0,1
            RenderCamera helper,tex
            Print Hex(ReadPixel(4,4,b))+" "+Hex(ReadPixel(32,32,b))+" "+Hex(ReadPixel(20,2,b))
            """));

    [Fact]
    public void A_second_frame_is_drawn_into_and_the_other_frame_is_left_alone() =>
        Assert.Equal("FF000000 FFFF0000\n", Run("""
            t2=CreateTexture(64,64,1,2)
            b0=TextureBuffer(t2,0)
            b1=TextureBuffer(t2,1)
            RenderCamera helper,t2,1
            Print Hex(ReadPixel(32,32,b0))+" "+Hex(ReadPixel(32,32,b1))
            """));

    [Fact]
    public void A_surface_that_shows_the_target_is_left_out_of_it() =>
        Assert.Equal("FF0000A0\n", Run("""
            EntityTexture cube,tex
            RenderCamera helper,tex
            Print Hex(ReadPixel(32,32,TextureBuffer(tex)))
            """));

    [Fact]
    public void A_texture_with_an_alpha_channel_keeps_alpha_and_one_without_reads_opaque() =>
        Assert.Equal("FFFF0000 FFFF0000\n", Run("""
            ta=CreateTexture(64,64,1+2)
            RenderCamera helper,ta
            RenderCamera helper,tex
            Print Hex(ReadPixel(32,32,TextureBuffer(ta)))+" "+Hex(ReadPixel(32,32,TextureBuffer(tex)))
            """));

    // ----- errors -----

    [Fact]
    public void A_cube_map_is_refused() =>
        Assert.Equal("Texture is a cube map", Fails("""
            c=CreateTexture(32,32,1+128)
            RenderCamera helper,c
            """));

    [Theory]
    [InlineData(1)]
    [InlineData(-1)]
    public void A_frame_out_of_range_is_refused(int frame) =>
        Assert.Equal("Texture frame out of range", Fails($"RenderCamera helper,tex,{frame}\n"));

    [Fact]
    public void Something_other_than_a_camera_is_refused() =>
        Assert.Equal("Entity is not a camera", Fails("RenderCamera cube,tex\n"));

    [Fact]
    public void A_freed_texture_is_refused() =>
        Assert.Equal("Texture does not exist", Fails("""
            RenderCamera helper,tex
            FreeTexture tex
            RenderCamera helper,tex
            """));

    [Fact]
    public void RenderCamera_needs_the_3D_mode() =>
        Assert.Equal("3D Graphics mode not set", Text(GraphicsRun.Fails("""
            Graphics 320,240,0,2
            RenderCamera 1,1
            """)));

    // ----- Review Focus 2: things freed or changed while in use -----

    [Fact]
    public void A_texture_freed_between_renders_while_a_surface_holds_it_and_then_released_leaves_nothing_broken() =>
        Assert.Equal("FFFF0000\nok\n", Run("""
            wall=CreateCube()
            PositionEntity wall,100,0,0
            EntityTexture wall,tex
            b=TextureBuffer(tex)
            RenderCamera helper,tex
            Print Hex(ReadPixel(32,32,b))
            FreeTexture tex
            RenderWorld
            FreeEntity wall
            RenderWorld
            t2=CreateTexture(64,64)
            RenderCamera helper,t2
            RenderWorld
            Print "ok"
            """));

    [Fact]
    public void A_freed_buffer_handle_after_the_texture_is_gone_is_an_error_not_a_crash() =>
        Assert.Equal("Buffer does not exist", Fails("""
            b=TextureBuffer(tex)
            RenderCamera helper,tex
            FreeTexture tex
            RenderWorld
            Print ReadPixel(0,0,b)
            """));

    // ----- Review Focus 3: absurd numbers -----

    [Fact]
    public void A_1x1_texture_and_a_viewport_larger_than_the_texture_work() =>
        Assert.Equal("FFFF0000\nFF0000A0 FFFF0000\n", Run("""
            t1=CreateTexture(1,1)
            CameraViewport helper,0,0,1,1
            RenderCamera helper,t1
            Print Hex(ReadPixel(0,0,TextureBuffer(t1)))
            CameraZoom helper,0.1
            ; the picture's middle (where the cube is, about 25 pixels across) lands at (32,32) of the texture
            CameraViewport helper,-468,-468,1000,1000
            RenderCamera helper,tex
            Print Hex(ReadPixel(1,1,TextureBuffer(tex)))+" "+Hex(ReadPixel(32,32,TextureBuffer(tex)))
            """));

    [Fact]
    public void A_thousand_renders_in_a_frame_reuse_their_targets() =>
        Assert.Equal("0\nFFFF0000\n", Run("""
            b=TextureBuffer(tex)
            For i=1 To 3 : RenderCamera helper,tex : Next
            a=ProbeLiveResources()
            For i=1 To 1000
                RenderCamera helper,tex
                If i Mod 100=0 Then x=ReadPixel(32,32,b)
            Next
            Print ProbeLiveResources()-a
            Print Hex(ReadPixel(32,32,b))
            """));
}

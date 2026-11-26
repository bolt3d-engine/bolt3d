using Bolt.Blitz.Oracle;
using Bolt.SideBySide;

namespace Bolt.Blitz.Tests.SideBySide;

/// <summary>The copies of the seven samples/mak programs sent to both sides of the page: the launcher replaced by a literal
/// windowed Graphics3D, the main loop ended before its 60th Flip, MilliSecs() replaced by a fixed step.</summary>
public class MakPatchTests
{
    [Fact]
    public void The_launcher_goes_the_loop_stops_at_frame_60_and_the_clock_is_fixed()
    {
        var (source, note) = MakPatch.Patch("""
            Global info1$="Flag demo"

            Include "../start.bb"

            While Not KeyHit(1)
            	ph#=MilliSecs()/4 : t=millisecs()
            	RenderWorld
            	Flip
            Wend
            End
            """.Replace("\r\n", "\n"));
        Assert.Equal("""
            Global info1$="Flag demo"

            Graphics3D 640,480,0,2 : SetBuffer BackBuffer()

            While Not KeyHit(1)
            	ph#=(b7_frame*17)/4 : t=(b7_frame*17)
            	RenderWorld
            	b7_frame=b7_frame+1 : If b7_frame=60 Then End
            	Flip
            Wend
            End
            """.Replace("\r\n", "\n"), source);
        Assert.Equal("""
            Include "../start.bb" (the launcher) replaced by Graphics3D 640,480,0,2 : SetBuffer BackBuffer(), what it opens when Return is pressed in windowed mode.
            The main loop ends the program (b7_frame=b7_frame+1 : If b7_frame=60 Then End) just before its 60th Flip: the picture is frame 60.
            MilliSecs() replaced by (b7_frame*17): a fixed 17 ms a frame.
            """.Replace("\r\n", "\n").TrimEnd(), note);
    }

    [Fact]
    public void A_windowless_Graphics3D_gets_the_windowed_mode()
    {
        var (source, note) = MakPatch.Patch("Graphics3D 640,480\nWhile Not KeyHit(1)\nFlip\nWend\n");
        Assert.Equal("Graphics3D 640,480,0,2\nWhile Not KeyHit(1)\nb7_frame=b7_frame+1 : If b7_frame=60 Then End\nFlip\nWend\n", source);
        Assert.StartsWith("Graphics3D 640,480 written as Graphics3D 640,480,0,2 (windowed).\n", note);
    }

    [Theory]
    [InlineData("Graphics3D 640,480,0,2\nRenderWorld\n")]
    [InlineData("Graphics3D 640,480,0,2\nFlip\nFlip\n")]
    public void A_program_without_exactly_one_Flip_is_refused(string source) =>
        Assert.Throws<ArgumentException>(() => MakPatch.Patch(source));

    /// <summary>Each of the seven corpus programs, patched, is accepted by the oracle's picture mode check with its own
    /// folder as the files (no Include left, a literal windowed Graphics3D).</summary>
    [Fact]
    public void The_seven_patched_programs_pass_the_oracles_check()
    {
        var mak = Path.Combine(Corpus.Root, "_release", "samples", "mak");
        foreach (var name in MakPatch.Programs)
        {
            var folder = Path.Combine(mak, name);
            var (source, _) = MakPatch.Patch(File.ReadAllText(Path.Combine(folder, name + ".bb"), System.Text.Encoding.Latin1));
            Assert.Null(GraphicsCheck.Refusal(source, folder, ""));
            Assert.DoesNotContain("Include", source, StringComparison.OrdinalIgnoreCase);
        }
    }
}

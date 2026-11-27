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

    /// <summary>Milestone 3's copy: a global frame count and a stated seed first; every sound command replaced by a
    /// function that plays nothing; keyboard, mouse and Input replaced by functions with fixed answers, appended at the
    /// end; the frame of the program's own choosing.</summary>
    [Fact]
    public void A_Milestone_3_copy_is_silent_and_has_fixed_input()
    {
        var (source, note) = MakPatch.Patch("""
            n=Input$( "How many? " )
            Include "../start.bb"
            snd=LoadSound("a.wav")
            While Not KeyHit(1)
            	If KeyDown(57) Then PlaySound snd
            	chn=playsound(snd) : EmitSound snd,cam
            	x=MouseX()+MouseXSpeed() : MoveMouse 320,240
            	RenderWorld
            	Flip
            Wend
            End
            """.Replace("\r\n", "\n"), new MakProgram("t", Frames: 5, Answer: "7"));
        Assert.Equal("""
            Global b7_frame : SeedRnd 1
            n=b7_Input$( "How many? " )
            Graphics3D 640,480,0,2 : SetBuffer BackBuffer()
            snd=LoadSound("a.wav")
            While Not b7_KeyHit(1)
            	If b7_KeyDown(57) Then b7_PlaySound snd
            	chn=b7_playsound(snd) : b7_EmitSound snd,cam
            	x=b7_MouseX()+b7_MouseXSpeed() : b7_MoveMouse 320,240
            	RenderWorld
            	b7_frame=b7_frame+1 : If b7_frame=5 Then End
            	Flip
            Wend
            End

            ; Added for the side-by-side page: silence and fixed input, the same on both sides.
            Function b7_EmitSound(sound,entity)
            	Return 0
            End Function
            Function b7_Input$(prompt$="")
            	Return "7"
            End Function
            Function b7_KeyDown(key)
            	Return 0
            End Function
            Function b7_KeyHit(key)
            	Return 0
            End Function
            Function b7_MouseX()
            	Return 320
            End Function
            Function b7_MouseXSpeed()
            	Return 0
            End Function
            Function b7_MoveMouse(x,y)
            End Function
            Function b7_PlaySound(sound)
            	Return 0
            End Function

            """.Replace("\r\n", "\n"), source);
        Assert.Contains("Silent: EmitSound, PlaySound replaced by functions that play nothing and return 0.", note);
        Assert.Contains("Input answers \"7\"", note);
        Assert.Contains("the mouse rests at (320,240)", note);
        Assert.Contains("the picture is frame 5", note);
    }

    [Fact]
    public void Space_is_hit_once_after_the_first_frame_and_the_mouse_button_held_when_asked()
    {
        var (source, _) = MakPatch.Patch("While Not KeyHit(1)\nIf MouseDown(1) Then x=1\nFlip\nWend\n",
            new MakProgram("t", PressSpace: true, MouseDown: true));
        Assert.StartsWith("Global b7_frame : SeedRnd 1 : Global b7_pressed\n", source);
        Assert.Contains("Function b7_KeyHit(key)\n\tIf key=57 And b7_frame>=1 And b7_pressed=0\n\t\tb7_pressed=1\n\t\tReturn 1\n\tEndIf\n\tReturn 0\nEnd Function", source);
        Assert.Contains("Function b7_MouseDown(button)\n\tReturn button=1\nEnd Function", source);
    }

    /// <summary>A Milestone 3 copy's clock also moves 1 ms each time it is read, so a loop waiting for it to change
    /// (firepaint3d's first frame) ends.</summary>
    [Fact]
    public void A_Milestone_3_clock_moves_when_read()
    {
        var (source, note) = MakPatch.Patch("t=MilliSecs()\nWhile 1\nRepeat : e=millisecs()-t : Until e>0\nFlip\nWend\n", new MakProgram("t"));
        Assert.StartsWith("Global b7_frame : SeedRnd 1 : Global b7_reads\nt=b7_MilliSecs()\nWhile 1\nRepeat : e=b7_MilliSecs()-t : Until e>0\n", source);
        Assert.Contains("Function b7_MilliSecs()\n\tb7_reads=b7_reads+1\n\tReturn b7_frame*17+b7_reads\nEnd Function", source);
        Assert.DoesNotContain("(b7_frame*17)", source);
        Assert.Contains("plus 1 ms each time it is read", note);
    }

    [Fact]
    public void A_program_that_asks_with_Input_needs_an_answer() =>
        Assert.Throws<ArgumentException>(() => MakPatch.Patch("a$=Input(\"?\")\nFlip\n", new MakProgram("t")));

    /// <summary>Each of the fourteen Milestone 3 programs, patched, passes the oracle's picture mode check with its own
    /// folder as the files, and no command that plays a sound or reads the keyboard or mouse is left unreplaced.</summary>
    [Fact]
    public void The_fourteen_patched_programs_pass_the_oracles_check_and_are_silent()
    {
        var mak = Path.Combine(Corpus.Root, "_release", "samples", "mak");
        Assert.Equal(14, MakPatch.Milestone3.Length);
        foreach (var program in MakPatch.Milestone3)
        {
            var folder = Path.Combine(mak, program.Name);
            var (source, _) = MakPatch.Patch(File.ReadAllText(Path.Combine(folder, program.Name + ".bb"), System.Text.Encoding.Latin1), program);
            Assert.Null(GraphicsCheck.Refusal(source, folder, ""));
            Assert.DoesNotContain("Include", source, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotMatch(@"(?i)(?<!b7_)\b(PlaySound|PlayMusic|PlayCDTrack|EmitSound|KeyHit|KeyDown|MouseX|MouseY|MouseDown|MoveMouse|Input\$?\s*\()", source);
        }
    }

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

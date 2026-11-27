using System.Text.RegularExpressions;
using Bolt.SideBySide;

namespace Bolt.Blitz.Tests.SideBySide;

/// <summary>Every function a Milestone 3 copy can get in place of a command (sound, keyboard, mouse, joystick, Input, the
/// clock): a program that uses the command as a statement and in an expression, in mixed case, is patched, leaves no call
/// of the command itself, passes the guard before the oracle (<see cref="MakPatch.Refusal"/>) and compiles.</summary>
public class MakPatchStubTests
{
    /// <summary>The command, a statement that calls it and an expression statement that calls it (written in mixed
    /// case); "" where Blitz has no such form.</summary>
    public static readonly TheoryData<string, string, string> Commands = new()
    {
        { "PlaySound", "pLaYsOuNd snd", "chn=PLAYSOUND(snd)" },
        { "PlayMusic", "playMUSIC \"a.mid\"", "chn=PlayMusic(\"a.mid\",1)" },
        { "PlayCDTrack", "PLAYcdTRACK 1", "chn=playcdtrack(1,2)" },
        { "EmitSound", "emitSOUND snd,cam", "chn=EMITsound(snd,cam)" },
        { "KeyHit", "KEYHIT 1", "k=keyHit(1)" },
        { "KeyDown", "keydown 57", "k=KEYDOWN(57)" },
        { "GetKey", "GETKEY", "k=getkey()" },
        { "WaitKey", "waitKEY", "k=WAITKEY()" },
        { "MouseX", "MOUSEX", "x=mousex()" },
        { "MouseY", "mouseY", "y=MOUSEY()" },
        { "MouseZ", "MOUSEz", "z=mouseZ()" },
        { "MouseXSpeed", "mouseXSPEED", "x=MOUSEXSPEED()" },
        { "MouseYSpeed", "MOUSEYspeed", "y=mouseyspeed()" },
        { "MouseZSpeed", "mousezSPEED", "z=MouseZSpeed()" },
        { "MouseHit", "MOUSEHIT 1", "b=mousehit(2)" },
        { "MouseDown", "mouseDOWN 1", "b=MOUSEDOWN(2)" },
        { "GetMouse", "GETmouse", "b=getMOUSE()" },
        { "WaitMouse", "waitMOUSE", "b=WAITMOUSE()" },
        { "MoveMouse", "MOVEmouse 320,240", "" },
        { "JoyType", "JOYTYPE", "j=joytype(1)" },
        { "JoyDown", "joyDOWN 1", "j=JOYDOWN(1,0)" },
        { "JoyHit", "JOYhit 1", "j=joyhit(2)" },
        { "GetJoy", "getJOY", "j=GETJOY(1)" },
        { "WaitJoy", "WAITjoy", "j=waitjoy()" },
        { "JoyWait", "joyWAIT", "j=JOYWAIT(1)" },
        { "JoyX", "JOYX", "f#=joyx()" },
        { "JoyY", "joyY", "f#=JOYY(1)" },
        { "JoyZ", "JOYz", "f#=joyz()" },
        { "JoyU", "joyU", "f#=JOYU()" },
        { "JoyV", "JOYv", "f#=joyv(0)" },
        { "JoyPitch", "joyPITCH", "f#=JOYPITCH()" },
        { "JoyYaw", "JOYyaw", "f#=joyyaw()" },
        { "JoyRoll", "joyROLL", "f#=JOYROLL(1)" },
        { "JoyHat", "JOYhat", "j=joyhat()" },
        { "JoyXDir", "joyxDIR", "j=JOYXDIR()" },
        { "JoyYDir", "JOYYdir", "j=joyydir(1)" },
        { "JoyZDir", "joyZDIR", "j=JOYZDIR()" },
        { "JoyUDir", "JOYUdir", "j=joyudir()" },
        { "JoyVDir", "joyvDIR", "j=JOYVDIR(0)" },
        { "FlushJoy", "FLUSHjoy", "" },
        { "Input", "", "q$=INPUT$(\"? \") : r$=input(\"? \")" },
        { "MilliSecs", "", "t=MILLISECS() : u=millisecs()" },
    };

    /// <summary>The rows above are written by hand; a stub added to the tool without a row would never be compiled.
    /// (Input and MilliSecs are replaced without an entry in the table.)</summary>
    [Fact]
    public void Every_stub_of_the_tool_has_a_row() =>
        Assert.Equal(MakPatch.Stubs.Keys.Append("Input").Append("MilliSecs").Order(StringComparer.Ordinal),
            Commands.Select(row => (string)row[0]).Order(StringComparer.Ordinal));

    static string Program(params string[] lines) =>
        "Graphics3D 640,480,0,2\ncam=CreateCamera() : snd=LoadSound(\"a.wav\")\nWhile 1\n"
        + string.Concat(lines.Where(l => l.Length > 0).Select(l => "\t" + l + "\n")) + "\tFlip\nWend\nEnd\n";

    static void IsReplacedAndCompiles(string source, MakProgram program, IEnumerable<string> commands)
    {
        var (patched, _) = MakPatch.Patch(source, program);
        var code = Regex.Replace(patched, "(?m)^;.*$", "");   // the patch's own comment line says "fixed input"
        foreach (var command in commands)
        {
            Assert.DoesNotMatch($@"(?i)(?<![A-Za-z0-9_]){command}(?![A-Za-z0-9_])", code);
            Assert.Matches($@"(?im)^Function b7_{command}[#$]?\(", patched);
        }
        Assert.Null(MakPatch.Refusal(patched));
        BlitzProgram.LoadFromText("patched.bb", patched, new BlitzRunOptions { Debug = false });   // compiles; never run
    }

    [Theory]
    [MemberData(nameof(Commands))]
    public void A_replaced_command_leaves_no_call_and_the_copy_compiles(string command, string statement, string expression) =>
        IsReplacedAndCompiles(Program(statement, expression), new MakProgram("t", Frames: 2, Answer: "7"), [command]);

    /// <summary>All of them in one program, with the configurable forms too (space hit once, the mouse button held).</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_copy_with_every_replaced_command_compiles(bool configured)
    {
        var lines = Commands.SelectMany(row => new[] { (string)row[1], (string)row[2] }).ToArray();
        IsReplacedAndCompiles(Program(lines), new MakProgram("t", Frames: 2, Answer: "y", PressSpace: configured, MouseDown: configured),
            Commands.Select(row => (string)row[0]));
    }

    /// <summary>The joystick commands are fixed input like the keyboard and mouse: nothing pressed, the stick at rest.</summary>
    [Fact]
    public void Joystick_commands_read_a_stick_at_rest()
    {
        var (source, note) = MakPatch.Patch("While 1\nx_dir=JoyXDir() : If JoyDown(1) z_dir=1\nFlip\nWend\n", new MakProgram("t"));
        Assert.Contains("x_dir=b7_JoyXDir() : If b7_JoyDown(1) z_dir=1", source);
        Assert.Contains("Function b7_JoyXDir(port=0)\n\tReturn 0\nEnd Function", source);
        Assert.Contains("Function b7_JoyDown(button,port=0)\n\tReturn 0\nEnd Function", source);
        Assert.Contains("Fixed input: JoyDown, JoyXDir replaced by functions of the program", note);
    }

    /// <summary>The guard before the oracle: a copy that still starts a sound, or still includes a file, is refused.</summary>
    [Theory]
    [InlineData("PlaySound snd")]
    [InlineData("chn=playsound(snd)")]
    [InlineData("PLAYMUSIC \"a.mid\"")]
    [InlineData("PlayCDTrack 1")]
    [InlineData("x=1 : EmitSound snd,cam")]
    [InlineData("Include \"../start.bb\"")]
    [InlineData("include \"other.bb\"")]
    public void A_copy_that_still_starts_a_sound_or_includes_a_file_is_refused(string line)
    {
        var reason = MakPatch.Refusal("Graphics3D 640,480,0,2\n" + line + "\nFlip\n");
        Assert.NotNull(reason);
        Assert.Contains(Regex.Match(line, "(?i)PlaySound|PlayMusic|PlayCDTrack|EmitSound|Include").Value, reason);
    }

    [Theory]
    [InlineData("b7_PlaySound snd : chn=b7_playsound(snd) : b7_EmitSound snd,cam")]
    [InlineData("snd=LoadSound(\"a.wav\") : LoopSound snd : SoundVolume snd,.5 : StopChannel chn")]
    [InlineData("Function b7_PlayMusic(file$,mode=0)\n\tReturn 0\nEnd Function")]
    public void A_silent_copy_passes_the_guard(string line) =>
        Assert.Null(MakPatch.Refusal("Graphics3D 640,480,0,2\n" + line + "\nFlip\n"));

    /// <summary>The guard holds for every program of both milestones as the capture patches it.</summary>
    [Fact]
    public void Every_patched_corpus_program_passes_the_guard()
    {
        var mak = Path.Combine(Corpus.Root, "_release", "samples", "mak");
        string Read(string name) => File.ReadAllText(Path.Combine(mak, name, name + ".bb"), System.Text.Encoding.Latin1);
        foreach (var name in MakPatch.Programs)
            Assert.Null(MakPatch.Refusal(MakPatch.Patch(Read(name)).Source));
        foreach (var program in MakPatch.Milestone3)
        {
            var patched = MakPatch.Patch(Read(program.Name), program).Source;
            Assert.Null(MakPatch.Refusal(patched));
            Assert.DoesNotMatch(@"(?i)(?<![A-Za-z0-9_])(Joy[A-Za-z]+|GetJoy|WaitJoy|FlushJoy)\b", patched);
        }
    }
}

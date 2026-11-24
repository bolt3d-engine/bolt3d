using System.Diagnostics;
using System.Text.RegularExpressions;
using Bolt.Blitz.Tests;
using Bolt.Blitz.Tests.Conformance;
using Xunit.Abstractions;

namespace Bolt.Blitz.SmokeTests;

/// <summary>The 25 basic tutorials bundled with Blitz3D (<c>_release/tutorials/basic_tuts</c>), each run unchanged from
/// the corpus in a real window, with the keys, mouse clicks and typed lines it waits for injected by a
/// <see cref="HostScript"/> as the program starts each wait (never by wall-clock sleeps). The 16 that only print must
/// print what real Blitz3D 1.98 prints (the transcripts in <see cref="BasicTutorials.TextOnly"/>, recorded from the
/// oracle and checked again by the test host's CorpusProgramTests) and show text on the display; the others are
/// checked as their comments in <see cref="Tutorial_runs_unchanged_in_a_window"/> say. The programs that call
/// Graphics without a mode are never sent to the oracle: on real Blitz3D they go fullscreen.</summary>
[Collection(WindowCollection.Name)]
public sealed class TutorialTests(ITestOutputHelper log)
{
    const int Esc = 1, Enter = 28, Space = 57;

    public static TheoryData<string> Files => new(BasicTutorials.Files);

    [CorpusTheory]
    [MemberData(nameof(Files))]
    public void Tutorial_runs_unchanged_in_a_window(string file)
    {
        var source = BasicTutorials.Source(file);
        var watch = Stopwatch.StartNew();
        switch (file)
        {
            case "counter.bb": Counter(source); break;
            case "doublebuffering.bb": DoubleBuffering(source); break;
            case "goto1.bb": Goto1(source); break;
            case "hello.bb": Hello(source); break;
            case "if then.bb": IfThen(source); break;
            case "if then1.bb": IfThen1(source); break;
            case "random numbers.bb": RandomNumbers(source); break;
            case "types1.bb": Types1(source); break;
            case "types2.bb": Types2(source); break;
            default: TextOnly(file, source); break;
        }
        log.WriteLine($"{file}: {watch.ElapsedMilliseconds} ms");
        Assert.True(watch.ElapsedMilliseconds < 15_000, $"{file} took {watch.ElapsedMilliseconds} ms");
    }

    /// <summary>The 16 that print (and read typed lines): the transcript Blitz3D prints, and the text is on the display
    /// (array2.bb prints nothing and leaves the display black).</summary>
    void TextOnly(string file, string source)
    {
        var (_, typed, expected) = BasicTutorials.TextOnly.Single(t => t.File == file);
        var (host, output) = Run(source, h =>
        {
            h.CaptureDisplayAtEnd = true;
            foreach (var line in typed)
                h.Script.When(HostActivity.Input, x => Type(x, line));
        });
        Assert.Equal(expected, output);
        var shot = host.DisplayAtEnd!.Value;
        Assert.Equal((400, 300), (shot.Width, shot.Height));   // never called Graphics: the default display
        if (expected.Length == 0)
            Assert.Equal(0, Ink(shot, 0, 0, shot.Width, shot.Height));
        else
            Assert.True(Ink(shot, 0, 0, shot.Width, 12) > 5, $"{file}: no text on the first line of the display");
        Ended(host, byEnd: false);
    }

    /// <summary>Endless until Esc: a 128-pixel Verdana counter in random colours at (195,160), redrawn and flipped every
    /// frame. After five presents the counter's area holds text, then Esc (held) ends the loop.</summary>
    void Counter(string source)
    {
        (int Width, int Height, Color[] Pixels)? shot = null;
        var (host, output) = Run(source, h => h.Script.When(() => h.Presents >= 5, x =>
        {
            shot = x.ReadDisplayForTests();
            x.InjectKey(Esc, true);
        }));
        Assert.Equal("", output);
        Assert.Equal((640, 480), (shot!.Value.Width, shot.Value.Height));
        var ink = Ink(shot.Value, 195, 160, 640 - 195, 150);
        Assert.True(ink > 500, $"{ink} pixels of the counter drawn");
        Assert.Equal(0, Ink(shot.Value, 0, 0, 190, 150));   // Cls each frame: nothing else is on the display
        Ended(host, byEnd: false);
    }

    /// <summary>Texts drawn on the front and on the back buffer land on one surface (Blitz3D's windowed mode): the display
    /// at the first WaitKey and again after the Flip equals a program drawing all six texts on one buffer. Space, then
    /// Esc (held, so KeyDown(1) ends the loop after WaitKey returns 27).</summary>
    void DoubleBuffering(string source)
    {
        (int Width, int Height, Color[] Pixels)? before = null, after = null;
        var (host, output) = Run(source, h => h.Script
            .When(HostActivity.WaitKey, x => { before = x.ReadDisplayForTests(); Press(x, Space); })
            .When(HostActivity.WaitKey, x => { after = x.ReadDisplayForTests(); x.InjectKey(Esc, true); }));
        Assert.Equal("", output);
        var (reference, _) = Run("""
            Graphics 640,480
            Text 50,50,"Press spacebar..."
            Text 0,0,"This drawn to the front buffer"
            Text 50,100,"Press ecape to exit."
            Text 50,50,"Press spacebar again..."
            Text 0,0,"This drawn to the back buffer"
            Text 50,100,"Press ecape to exit."
            """, h => h.CaptureDisplayAtEnd = true);
        var all = reference.DisplayAtEnd!.Value;
        Assert.True(Ink(all, 0, 0, 640, 120) > 500);
        Assert.Equal(all.Pixels, before!.Value.Pixels);
        Assert.Equal(all.Pixels, after!.Value.Pixels);
        Ended(host, byEnd: false);
    }

    /// <summary>Prints "George" forever: after 60 lines the display has scrolled (text from the top line to the last
    /// printed one, nothing right of the name), then a close ends it cleanly.</summary>
    void Goto1(string source)
    {
        (int Width, int Height, Color[] Pixels)? shot = null;
        var (host, output) = Run(source, h => h.Script.When(() => Lines(h) >= 60, x =>
        {
            shot = x.ReadDisplayForTests();
            x.InjectClose();
        }));
        var lines = output.Split('\n')[..^1];
        Assert.True(lines.Length >= 60, $"{lines.Length} lines printed");
        Assert.All(lines, line => Assert.Equal("George", line));
        var s = shot!.Value;
        Assert.True(Ink(s, 0, 0, s.Width, 12) > 20, "the top line is blank: the display did not scroll");
        Assert.True(Ink(s, 0, s.Height - 40, s.Width, 40) > 20, "no text near the bottom: the display did not scroll");
        Assert.Equal(0, Ink(s, 100, 0, s.Width - 100, s.Height));
        Ended(host, byEnd: false);
    }

    /// <summary>The empty program, with WaitAtEnd on (as `bolt run` in debug mode): "Program has ended" is shown and a key
    /// ends the wait.</summary>
    void Hello(string source)
    {
        Assert.Equal("", source);
        (int Width, int Height, Color[] Pixels)? shot = null;
        var (host, output) = Run(source, h =>
        {
            h.WaitAtEnd = true;
            h.Script.When(HostActivity.Ended, x => { shot = x.ReadDisplayForTests(); Press(x, Space); });
        });
        Assert.Equal("", output);
        var ink = Ink(shot!.Value, 0, 0, 400, 12);
        Assert.True(ink > 50, $"{ink} pixels of \"Program has ended\"");
        Assert.Equal(0, Ink(shot.Value, 0, 14, 400, 286));
        Ended(host, byEnd: false);
    }

    /// <summary>Input 20, then the VWait / KeyHit(1) loop waits for Esc, pressed once the program printed its prompt.</summary>
    void IfThen(string source)
    {
        var (host, output) = Run(source, h => h.Script
            .When(HostActivity.Input, x => Type(x, "20"))
            .When(() => Printed(h, "Press ESC to Exit\n"), x => Press(x, Esc)));
        Assert.Equal("How old are you 20\nYou are over 18\nPress ESC to Exit\n", output);
        Ended(host, byEnd: false);
    }

    /// <summary>"maybe" asks again (<c>question$ &lt;&gt; "yes" Or "no"</c>: the string "no" is 0 in Or), "yes" prints 42,
    /// then Esc.</summary>
    void IfThen1(string source)
    {
        const string Question = "Shall I tell you the meaning of life yes/no? ";
        var (host, output) = Run(source, h => h.Script
            .When(HostActivity.Input, x => Type(x, "maybe"))
            .When(HostActivity.Input, x => Type(x, "yes"))
            .When(() => Printed(h, "Press ESC to Exit\n"), x => Press(x, Esc)));
        Assert.Equal(Question + "maybe\n" + Question + "yes\n42\nPress ESC to Exit\n", output);
        Ended(host, byEnd: false);
    }

    /// <summary>Five guesses of 99 (always too high: the frequency is 0 to 20), the explosion with the frequency, then
    /// MouseWait takes a click and End ends it.</summary>
    void RandomNumbers(string source)
    {
        const string Prompt = "Guess the frequency of the menagerie? (0 - 20) ";
        var (host, output) = Run(source, h =>
        {
            for (var k = 0; k < 5; k++)
                h.Script.When(HostActivity.Input, x => Type(x, "99"));
            h.Script.When(HostActivity.WaitMouse, Click);
        });
        var expected = "Escape from the furry animals of Ancipital\n"
            + string.Concat(Enumerable.Repeat(Prompt + "99\nFrequency too high - try again\n", 5))
            + "*******BooooooooooooooM******* The menagerie exploded. The correct frequency was: \n";
        Assert.StartsWith(expected, output);
        Assert.Matches(new Regex(@"^([0-9]|1[0-9]|20)\n$"), output[expected.Length..]);
        Ended(host, byEnd: true);
    }

    /// <summary>Two 50x50 ovals (red, blue) labelled in white, drawn on the front buffer with no Flip, and "Click mouse
    /// to end" printed at the top left; all on the display when MouseWait starts; a click ends it.</summary>
    void Types1(string source)
    {
        (int Width, int Height, Color[] Pixels)? shot = null;
        var (host, output) = Run(source, h => h.Script.When(HostActivity.WaitMouse, x =>
        {
            shot = x.ReadDisplayForTests();
            Click(x);
        }));
        Assert.Equal("Click mouse to end\n", output);
        var s = shot!.Value;
        Assert.Equal((640, 480), (s.Width, s.Height));
        var red = s.Pixels.Count(p => p is { R: 255, G: 0, B: 0 });
        var blue = s.Pixels.Count(p => p is { R: 0, G: 0, B: 255 });
        Assert.True(red > 50 && blue > 1000, $"{red} red and {blue} blue pixels");
        Assert.True(Ink(s, 0, 0, 150, 12) > 20, "\"Click mouse to end\" is not at the top left");
        Ended(host, byEnd: true);
    }

    /// <summary>"Alien Racers Ready..." during the 2.5 s Delay; at the first Delay of the loop, "Go, Alien Racers!" and
    /// the four invaders falling at x = 6 to 24; a click (MouseDown(1)) ends the loop and End the program.</summary>
    void Types2(string source)
    {
        (int Width, int Height, Color[] Pixels)? ready = null, racing = null;
        var (host, output) = Run(source, h => h.Script
            .When(HostActivity.Delay, x => ready = x.ReadDisplayForTests())
            .When(HostActivity.Delay, x =>
            {
                racing = x.ReadDisplayForTests();
                x.InjectMouseButton(1, true);
            }));
        Assert.Equal("", output);
        Assert.True(Ink(ready!.Value, 20, 20, 200, 14) > 20, "no \"Alien Racers Ready...\"");
        Assert.True(Ink(racing!.Value, 20, 20, 200, 14) > 20, "no \"Go, Alien Racers!\"");
        Assert.True(Ink(racing.Value, 0, 0, 40, 19) > 4, "no invaders");
        Assert.Equal(0, Ink(racing.Value, 300, 0, 340, 480));
        Ended(host, byEnd: true);
    }

    // ----- helpers -----

    static (WindowHost Host, string Output) Run(string source, Action<WindowHost> setup) => GraphicsRun.Run(source, setup);

    /// <summary>The run ended without an error (Run would have thrown) as expected, and closed its window.</summary>
    static void Ended(WindowHost host, bool byEnd)
    {
        Assert.Equal(byEnd, host.EndedByEnd);
        Assert.Null(host.OpenWindowForTests);
    }

    static void Press(WindowHost host, int scancode, int ascii = 0)
    {
        host.InjectKey(scancode, true, ascii);
        host.InjectKey(scancode, false);
    }

    static void Click(WindowHost host)
    {
        host.InjectMouseButton(1, true);
        host.InjectMouseButton(1, false);
    }

    /// <summary>Types the line (digits and letters, Shift held for capitals) and Enter.</summary>
    static void Type(WindowHost host, string line)
    {
        const string Row1 = "1234567890", Row2 = "qwertyuiop", Row3 = "asdfghjkl", Row4 = "zxcvbnm";
        const int LShift = 42;
        foreach (var typed in line)
        {
            var c = char.ToLowerInvariant(typed);
            var scancode = Row1.IndexOf(c) is >= 0 and var i1 ? 2 + i1
                : Row2.IndexOf(c) is >= 0 and var i2 ? 16 + i2
                : Row3.IndexOf(c) is >= 0 and var i3 ? 30 + i3
                : Row4.IndexOf(c) is >= 0 and var i4 ? 44 + i4
                : throw new ArgumentException($"No key for '{c}'", nameof(line));
            if (typed != c)
                host.InjectKey(LShift, true);
            Press(host, scancode, typed);
            if (typed != c)
                host.InjectKey(LShift, false);
        }
        Press(host, Enter);
    }

    static bool Printed(WindowHost host, string text) => host.Transcript!.ToString()!.Contains(text, StringComparison.Ordinal);

    static int Lines(WindowHost host) => host.Transcript!.ToString()!.Count(c => c == '\n');

    /// <summary>Pixels that are not black inside the rectangle (clipped to the display).</summary>
    static int Ink((int Width, int Height, Color[] Pixels) shot, int x, int y, int width, int height)
    {
        var count = 0;
        for (var py = Math.Max(0, y); py < Math.Min(shot.Height, y + height); py++)
            for (var px = Math.Max(0, x); px < Math.Min(shot.Width, x + width); px++)
                if (shot.Pixels[py * shot.Width + px] is { R: > 0 } or { G: > 0 } or { B: > 0 })
                    count++;
        return count;
    }
}

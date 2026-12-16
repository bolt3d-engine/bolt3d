using System.Numerics;
using Bolt.Ui;

namespace Bolt.Blitz.SmokeTests;

/// <summary>The Gui controls in a window, with scripted GUI input (<see cref="WindowHost.GuiInputForTests"/>) or the
/// window's own keyboard: values in, new values out; the input answers; images; theme sounds. Ruling R3: a GUI takes
/// input edges only once it was shown the frame before, so every click here comes on a GUI's second frame or later.</summary>
[Collection(WindowCollection.Name)]
[Trait("Category", "Gpu")]
public sealed class GuiControlTests
{
    const string Header = "Graphics 640,360,0,2\n";

    /// <summary>Frames 1 to 3 of a panel holding <paramref name="control"/> (a line that prints its value), the control's
    /// rectangle remembered after it.</summary>
    static string Frames(string before, string control) => Header + before + $$"""

        For frame = 1 To 3
            Cls
            GuiBegin
            GuiPanel "p", 0, 0, 400, 300
            {{control}}
            ProbeGuiRemember
            GuiEndPanel
            GuiEnd
            Flip
        Next
        """;

    /// <summary>The GUI's input at each GuiBegin (from 1), the pointer at the remembered control's centre once known
    /// (else off the window).</summary>
    static Action<WindowHost> Script(Func<int, GuiInput, GuiInput> perFrame)
    {
        GuiControlProbe.Rect = null;
        int frame = 0;
        return host => host.GuiInputForTests = input =>
        {
            frame++;
            var at = GuiControlProbe.Rect is { } r ? new Vector2(r.X + r.Width / 2, r.Y + r.Height / 2) : new Vector2(-100, -100);
            return perFrame(frame, input with { Pointer = at });
        };
    }

    /// <summary>A click (press and release) on frame <paramref name="on"/>.</summary>
    static Action<WindowHost> ClickOn(int on) =>
        Script((frame, input) => frame == on ? input with { PointerPressed = true, PointerReleased = true } : input);

    static string Run(string source, Action<WindowHost>? setup) =>
        GraphicsRun.Run(source, setup, typeof(GuiControlProbe)).Output;

    [Fact] public void GuiButton_gives_1_on_the_frame_it_is_clicked() =>
        Assert.Equal("0\n1\n0\n", Run(Frames("", "Print GuiButton(\"Go\")"), ClickOn(2)));

    [Fact] public void GuiCheckBox_gives_the_new_value() =>
        Assert.Equal("0\n1\n1\n", Run(Frames("", "v = GuiCheckBox(\"Sound\", v) : Print v"), ClickOn(2)));

    [Fact] public void GuiSlider_gives_the_new_value()
    {
        var output = Run(Frames("", "v# = GuiSlider#(\"##volume\", v#, 0, 1) : Print v#"), Script((frame, input) => frame == 2
            ? input with { PointerPressed = true, PointerDown = true }
            : frame == 3 ? input with { PointerReleased = true, Pointer = new Vector2(-100, -100) } : input))
            .Split('\n');
        Assert.Equal("0.0", output[0]);
        Assert.InRange(float.Parse(output[1], System.Globalization.CultureInfo.InvariantCulture), 0.49f, 0.51f);
        Assert.Equal(output[1], output[2]);
    }

    [Fact] public void GuiTextField_gives_the_new_text() =>
        Assert.Equal("[]\n[]\n[ab]\n", Run(Frames("", "t$ = GuiTextField$(\"##name\", t$) : Print \"[\" + t$ + \"]\""),
            Script((frame, input) => frame switch
            {
                2 => input with { PointerPressed = true, PointerReleased = true },
                3 => input with { Typed = "ab", Pointer = new Vector2(-100, -100) },
                _ => input,
            })));

    /// <summary>Frame 1: the pointer off the GUI; 2: a click on the text field; 3: the pointer off, the field still
    /// has the keys.</summary>
    [Fact] public void GuiWantsMouse_and_GuiWantsKeys_describe_the_last_GuiEnd()
    {
        var source = Header + """
            For frame = 1 To 3
                Cls
                GuiBegin
                GuiPanel "p", 0, 0, 400, 300
                t$ = GuiTextField$("##name", t$)
                ProbeGuiRemember
                GuiEndPanel
                GuiEnd
                Print GuiWantsMouse() + " " + GuiWantsKeys()
                Flip
            Next
            """;
        Assert.Equal("0 0\n1 1\n0 1\n", Run(source, Script((frame, input) => frame switch
        {
            1 or 3 => input with { Pointer = new Vector2(-100, -100) },
            _ => input with { PointerPressed = true, PointerReleased = true },
        })));
    }

    /// <summary>Tab and Down pressed on the window's keyboard: with GuiKeys 0 they move no focus, so the GUI does not
    /// want the keys; KeyHit sees them either way.</summary>
    [Theory]
    [InlineData(0, "0 1 1\n")]
    [InlineData(1, "1 1 1\n")]
    public void GuiKeys_0_leaves_the_arrows_to_the_game(int keys, string expected)
    {
        var source = Header + $$"""
            GuiKeys {{keys}}
            For frame = 1 To 2
                Cls
                GuiBegin
                GuiPanel "p", 0, 0, 400, 300
                a = GuiButton("A")
                b = GuiButton("B")
                GuiEndPanel
                GuiEnd
                If frame = 1
                    Flip
                    ProbeWindowKey "Tab"
                    ProbeWindowKey "Down"
                    Delay 5
                EndIf
            Next
            Print GuiWantsKeys() + " " + KeyHit(15) + " " + KeyHit(208)
            """;
        Assert.Equal(expected, Run(source, null));
    }

    /// <summary>GuiFocused$() and GuiFocus: the panel opens on its first control (frame 1); Down moves to the second
    /// (2) and Enter presses it (3); GuiFocus before GuiBegin focuses "C" in that frame (4); a frame without the GUI
    /// keeps the last answer (5); the GUI shown again after it gives "" before its GuiBegin and opens on its first
    /// control again (6).</summary>
    [Fact] public void GuiFocused_follows_a_new_panel_the_keys_and_GuiFocus()
    {
        var source = Header + """
            Print "[" + GuiFocused$() + "]"
            For frame = 1 To 6
                Cls
                If frame = 4 Then GuiFocus "p/C"
                If frame = 6 Then Print "[" + GuiFocused$() + "]"
                If frame <> 5
                    GuiBegin
                    GuiPanel "p", 0, 0, 400, 300
                    a = GuiButton("A") : b = GuiButton("B") : c = GuiButton("C")
                    GuiEndPanel
                    GuiEnd
                EndIf
                Print "[" + GuiFocused$() + "] " + a + b + c
                Flip
            Next
            """;
        var output = Run(source, Script((frame, input) => frame switch
        {
            2 => input with { KeysPressed = new HashSet<Key> { Key.Down } },
            3 => input with { KeysPressed = new HashSet<Key> { Key.Enter } },
            _ => input,
        }));
        Assert.Equal("[]\n[p/A] 000\n[p/B] 000\n[p/B] 010\n[p/C] 000\n[p/C] 000\n[]\n[p/A] 000\n", output);
    }

    /// <summary>With GuiKeys 0 a new panel focuses nothing.</summary>
    [Fact] public void With_GuiKeys_0_a_new_panel_focuses_nothing()
    {
        var source = Header + """
            GuiKeys 0
            GuiBegin
            GuiPanel "p", 0, 0, 400, 300
            a = GuiButton("A")
            GuiEndPanel
            GuiEnd
            Print "[" + GuiFocused$() + "]"
            """;
        Assert.Equal("[]\n", Run(source, null));
    }

    /// <summary>Wheel notches injected while the real mouse is ignored (as <c>bolt run --input</c>'s <c>wheel</c> lines
    /// are) scroll a GuiScroll under the pointer: injected during frame 2's GuiBegin, they reach frame 3.</summary>
    [Fact] public void An_injected_wheel_scrolls_a_GuiScroll()
    {
        var source = Header + """
            For frame = 1 To 4
                Cls
                GuiBegin
                GuiPanel "p", 0, 0, 400, 300
                GuiScroll "s", 100
                    GuiLabel "line 1" : ProbeGuiRemember : y = ProbeGuiY()
                    For i = 2 To 20 : GuiLabel "line " + i : Next
                GuiEndScroll
                ProbeGuiRemember
                GuiEndPanel
                GuiEnd
                Print y
                Flip
            Next
            """;
        GuiControlProbe.Rect = null;
        int frame = 0;
        var output = Run(source, host => host.GuiInputForTests = input =>
        {
            if (++frame == 2)
                host.InjectWheel(-3);
            var at = GuiControlProbe.Rect is { } r ? new Vector2(r.X + r.Width / 2, r.Y + r.Height / 2) : new Vector2(-100, -100);
            return input with { Pointer = at };
        }).Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(int.Parse).ToArray();
        Assert.Equal(4, output.Length);
        Assert.Equal(output[0], output[1]);
        Assert.True(output[3] < output[0], $"the label did not move up: {string.Join(", ", output)}");
    }

    /// <summary>A pause menu that is the program's only GUI, with the game's Escape guarded by GuiWantsKeys(). The menu
    /// is drawn while paused; frame 1 is paused.</summary>
    const string PauseOverlay = Header + """
        paused = True
        For frame = 1 To 8
            esc = KeyHit(1)
            If esc And GuiWantsKeys() = 0 Then paused = True : Print "paused at " + frame
            Cls
            If paused
                GuiBegin
                GuiPanel "p", 0, 0, 300, 200
                If GuiButton("Resume") Then paused = False : Print "resumed at " + frame
                GuiEndPanel
                If GuiBack() Then paused = False : Print "resumed at " + frame
                GuiEnd
            EndIf
            Flip
        Next
        """;

    /// <summary>Escape on the program's keyboard once frame <paramref name="frame"/> has begun (after the previous
    /// Flip), for its KeyHit; and the GUI's input at each GuiBegin from <paramref name="gui"/>.</summary>
    static Action<WindowHost> ResumeThenEscape(Func<int, GuiInput, GuiInput> gui, int frame) => host =>
    {
        int begins = 0, first = -1;   // first: the presents before frame 1's Flip (Graphics presents too)
        host.GuiInputForTests = input =>
        {
            if (first < 0) first = host.Presents;
            return gui(++begins, input with { Pointer = new Vector2(-100, -100) });
        };
        host.Script.When(() => first >= 0 && host.Presents >= first + frame - 1, h =>
        {
            h.InjectKey(1, true);
            h.InjectKey(1, false);
        });
    };

    /// <summary>Final review, ruling R5: a GUI not drawn in the last frame wants no keys. Resumed with GuiBack() (Escape
    /// to the GUI only) in frame 2, the game draws no GUI from frame 3; the Escape of frame 5 pauses it again.</summary>
    [Fact] public void After_GuiBack_resumes_and_the_GUI_is_gone_Escape_pauses_again() =>
        Assert.Equal("resumed at 2\npaused at 5\n", Run(PauseOverlay, ResumeThenEscape((begin, input) =>
            begin == 2 ? input with { KeysPressed = new HashSet<Key> { Key.Escape } } : input, 5)));

    /// <summary>The same, resumed with Down and Enter on the Resume button (the GUI used keys: navigation).</summary>
    [Fact] public void After_Enter_resumes_and_the_GUI_is_gone_Escape_pauses_again() =>
        Assert.Equal("resumed at 3\npaused at 6\n", Run(PauseOverlay, ResumeThenEscape((begin, input) => begin switch
        {
            2 => input with { KeysPressed = new HashSet<Key> { Key.Down } },
            3 => input with { KeysPressed = new HashSet<Key> { Key.Enter } },
            _ => input,
        }, 6)));

    /// <summary>GuiWantsMouse likewise: 1 with the pointer over the panel, still 1 in the first frame without the GUI
    /// (it answers for the last frame's GuiEnd), 0 once a whole frame had no GUI.</summary>
    [Fact] public void A_GUI_not_drawn_in_the_last_frame_wants_no_mouse()
    {
        var source = Header + """
            For frame = 1 To 4
                Cls
                If frame <= 2
                    GuiBegin
                    GuiPanel "p", 0, 0, 300, 200
                    GuiEndPanel
                    GuiEnd
                EndIf
                Print GuiWantsMouse()
                Flip
            Next
            """;
        Assert.Equal("1\n1\n1\n0\n", Run(source, host => host.GuiInputForTests = input => input with { Pointer = new Vector2(50, 50) }));
    }

    [Fact] public void GuiBack_is_1_on_the_gamepad_back_button()
    {
        var source = Header + """
            For frame = 1 To 3
                Cls
                GuiBegin
                GuiEnd
                Print GuiBack()
                Flip
            Next
            """;
        Assert.Equal("0\n1\n0\n", Run(source, Script((frame, input) =>
            frame == 2 ? input with { PadPressed = new HashSet<GamepadButton> { GamepadButton.B } } : input)));
    }

    /// <summary>Space pressed and "a" typed on the window's keyboard with a GUI on screen (no text field focused) are
    /// the game's (KeyHit, GetKey), as without the GUI.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void The_game_still_sees_its_keys(bool gui)
    {
        var frame = gui ? "GuiBegin : GuiPanel \"p\", 0, 0, 400, 300 : a = GuiButton(\"A\") : GuiEndPanel : GuiEnd" : "";
        var source = Header + $"""
            Cls : {frame} : Flip
            ProbeWindowKey "Space"
            ProbeWindowChar "a"
            Delay 5
            Cls : {frame} : Flip
            Print KeyHit(57)
            Repeat
                k = GetKey()
                If k Then keys$ = keys$ + k + " "
            Until k = 0
            Print keys$
            """;
        Assert.Equal("1\n97 \n", Run(source, null));
    }

    [Fact] public void GuiImage_and_GuiAnimImage_draw_their_frames()
    {
        var source = Header + """
            img = CreateImage(16, 16, 2)
            SetBuffer ImageBuffer(img, 0) : ClsColor 255, 0, 0 : Cls
            SetBuffer ImageBuffer(img, 1) : ClsColor 0, 255, 0 : Cls
            SetBuffer BackBuffer() : ClsColor 0, 0, 255 : Cls
            GuiBegin
            GuiPanel "p", 0, 0, 400, 300
            GuiImage img : ProbeGuiRemember : x0 = ProbeGuiLeft() + 8 : y0 = ProbeGuiY()
            GuiImage img, 1 : ProbeGuiRemember : x1 = ProbeGuiLeft() + 8 : y1 = ProbeGuiY()
            GuiAnimImage img, 1 : ProbeGuiRemember : x2 = ProbeGuiLeft() + 8 : y2 = ProbeGuiY()
            GuiEndPanel
            GuiEnd
            Print Hex(ReadPixel(x0, y0) And $FFFFFF)
            Print Hex(ReadPixel(x1, y1) And $FFFFFF)
            Print Hex(ReadPixel(x2, y2) And $FFFFFF)
            """;
        Assert.Equal("00FF0000\n0000FF00\n0000FF00\n", Run(source, host => host.GuiInputForTests = input => input with { Time = 1.5 }));
    }

    /// <summary>Review Focus 5.</summary>
    [Fact] public void A_freed_image_stops_the_program()
    {
        Assert.Equal("Image does not exist",
            GraphicsRun.Fails(Header + "img = CreateImage(8, 8) : FreeImage img : GuiBegin : GuiImage img").BlitzMessage);
        Assert.Equal("Image does not exist",
            GraphicsRun.Fails(Header + "img = CreateImage(8, 8) : FreeImage img : GuiBegin : GuiAnimImage img, 4").BlitzMessage);
        Assert.Equal("Image frame out of range",
            GraphicsRun.Fails(Header + "img = CreateImage(8, 8, 2) : GuiBegin : GuiImage img, 2").BlitzMessage);
        Assert.Equal("Gui commands need GuiBegin first",
            GraphicsRun.Fails(Header + "GuiLabel \"a\"").BlitzMessage);
    }

    const string RedImage = """
        img = CreateImage(16, 16)
        SetBuffer ImageBuffer(img) : ClsColor 255, 0, 0 : Cls
        SetBuffer BackBuffer() : ClsColor 0, 0, 255 : Cls
        GuiBegin : GuiEnd : Flip : Cls
        GuiBegin
        GuiPanel "p", 0, 0, 400, 300
        GuiImage img : ProbeGuiRemember : x = ProbeGuiLeft() + 8 : y = ProbeGuiY()

        """;

    /// <summary>Drawing an image and then freeing it in the same frame is valid Blitz: the GUI's frame still draws it, and
    /// the handle is gone at once.</summary>
    [Fact] public void An_image_freed_after_GuiImage_is_still_drawn_by_that_frame()
    {
        var tail = """
            FreeImage img
            GuiEndPanel
            GuiEnd
            Print Hex(ReadPixel(x, y) And $FFFFFF)
            """;
        Assert.Equal("00FF0000\n", Run(Header + RedImage + tail, null));
        Assert.Equal("Image does not exist", GraphicsRun.Fails(Header + RedImage + tail + "\nFlip : GuiBegin : GuiImage img",
            typeof(GuiControlProbe)).BlitzMessage);
    }

    /// <summary>An image freed after GuiImage in a frame the program ends inside, before GuiEnd: the run ends without an
    /// error, and the texture the GUI held is disposed with the graphics, not leaked.</summary>
    [Fact] public void An_image_freed_in_a_GUI_frame_the_program_ends_inside_is_released()
    {
        GuiControlProbe.HeldTexture = null;
        var output = Run(Header + RedImage + """
            ProbeGuiHoldTexture img
            FreeImage img
            Print ProbeGuiTextureFreed()
            End
            """, null);
        Assert.Equal("0\n", output);
        Assert.True(GuiControlProbe.HeldTexture!.IsDisposed);
    }

    /// <summary>An image rebuilt (ScaleImage makes new frames and a new texture) after GuiImage: that frame draws it as it
    /// was, and the next frame draws the new one.</summary>
    [Fact] public void An_image_rebuilt_after_GuiImage_is_still_drawn_by_that_frame()
    {
        var tail = """
            ScaleImage img, 2, 2
            GuiEndPanel
            GuiEnd
            Print Hex(ReadPixel(x, y) And $FFFFFF)
            Flip : Cls
            GuiBegin
            GuiPanel "p", 0, 0, 400, 300
            GuiImage img : ProbeGuiRemember
            Print ImageWidth(img)
            x = ProbeGuiLeft() + 24 : y = ProbeGuiY()
            GuiEndPanel
            GuiEnd
            Print Hex(ReadPixel(x, y) And $FFFFFF)
            """;
        Assert.Equal("00FF0000\n32\n00FF0000\n", Run(Header + RedImage + tail, null));
    }

    [Fact] public void Labels_progress_bars_and_spinners_draw()
    {
        var output = Run(Frames("", "GuiLabel \"Hello\", \"title\" : GuiProgress 0.5 : GuiSpinner : Print \"ok\""), null);
        Assert.Equal("ok\nok\nok\n", output);
    }

    [Fact] public void A_theme_sound_plays_on_click()
    {
        var folder = Path.Combine(Path.GetTempPath(), "bolt-gui-sound-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            File.WriteAllText(Path.Combine(folder, "t.txt"), "button.sound = click.wav\n");
            File.WriteAllBytes(Path.Combine(folder, "click.wav"), SilentWav());
            // The sound and its channel take no handles: the program's handles are its own.
            var source = Frames("GuiTheme \"t.txt\"",
                "GuiTheme \"t.txt\" : Print GuiButton(\"Go\") + \" \" + ProbeGuiThemeSounds() + \" \" + ProbeAudioHandles()");
            var output = GraphicsRun.RunWith(source, o =>
            {
                o.WorkingDirectory = folder;
                o.Mute = true;
                o.Commands.Add(typeof(GuiControlProbe));
            }, ClickOn(2)).Output;
            Assert.Equal("0 0 0\n1 1 0\n0 1 0\n", output);
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }

    /// <summary>A sound set with GuiStyle on a built-in theme is found in the program's folder, not the process's.</summary>
    [Theory]
    [InlineData("")]
    [InlineData("GuiTheme \"dark\" : ")]
    public void A_sound_styled_on_a_built_in_theme_is_found_in_the_program_s_folder(string theme)
    {
        var folder = Path.Combine(Path.GetTempPath(), "bolt-gui-sound-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            Assert.NotEqual(Path.GetFullPath(folder), Path.GetFullPath(Directory.GetCurrentDirectory()));
            File.WriteAllBytes(Path.Combine(folder, "click.wav"), SilentWav());
            var source = Frames(theme + "GuiStyle \"button.sound\", \"click.wav\"",
                "Print GuiButton(\"Go\") + \" \" + ProbeGuiThemeSounds()");
            var output = GraphicsRun.RunWith(source, o =>
            {
                o.WorkingDirectory = folder;
                o.Mute = true;
                o.Commands.Add(typeof(GuiControlProbe));
            }, ClickOn(2)).Output;
            Assert.Equal("0 0\n1 1\n0 1\n", output);
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }

    [Fact] public void A_theme_sound_that_cannot_be_loaded_stops_the_program()
    {
        var folder = Path.Combine(Path.GetTempPath(), "bolt-gui-sound-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        try
        {
            File.WriteAllText(Path.Combine(folder, "t.txt"), "button.sound = missing.wav\n");
            var error = Assert.Throws<BlitzRuntimeException>(() => GraphicsRun.RunWith(
                Frames("GuiTheme \"t.txt\"", "x = GuiButton(\"Go\")"), o =>
                {
                    o.WorkingDirectory = folder;
                    o.Mute = true;
                    o.Commands.Add(typeof(GuiControlProbe));
                }, ClickOn(2)));
            Assert.Equal($"Theme sound \"{Path.Combine(folder, "missing.wav")}\" could not be loaded", error.BlitzMessage);
        }
        finally
        {
            Directory.Delete(folder, true);
        }
    }

    /// <summary>A tenth of a second of silence: 16-bit mono PCM at 8000 Hz.</summary>
    static byte[] SilentWav()
    {
        const int samples = 800, rate = 8000;
        using var stream = new MemoryStream();
        using var w = new BinaryWriter(stream);
        w.Write("RIFF"u8);
        w.Write(36 + samples * 2);
        w.Write("WAVEfmt "u8);
        w.Write(16);
        w.Write((short)1);
        w.Write((short)1);
        w.Write(rate);
        w.Write(rate * 2);
        w.Write((short)2);
        w.Write((short)16);
        w.Write("data"u8);
        w.Write(samples * 2);
        w.Write(new byte[samples * 2]);
        w.Flush();
        return stream.ToArray();
    }
}

/// <summary>Looks at the run's GUI for <see cref="GuiControlTests"/>.</summary>
public static class GuiControlProbe
{
    /// <summary>The rectangle of the control <see cref="ProbeGuiRemember"/> last remembered (GUI units, one per pixel at
    /// 640x360).</summary>
    internal static Rect? Rect;

    /// <summary>Remembers the run's GUI's last control rectangle.</summary>
    [BlitzCommand] public static void ProbeGuiRemember(BlitzRuntime runtime) =>
        Rect = runtime.State<GuiState>().InFrameOf(runtime).LastRect;

    /// <summary>The remembered rectangle's left (an image is drawn from the left of its place).</summary>
    [BlitzCommand] public static int ProbeGuiLeft(BlitzRuntime runtime) => (int)Rect!.Value.X;

    /// <summary>The remembered rectangle's centre, y.</summary>
    [BlitzCommand] public static int ProbeGuiY(BlitzRuntime runtime) => (int)(Rect!.Value.Y + Rect.Value.Height / 2);

    /// <summary>The texture of an image's frame 0, the one GuiImage holds (<see cref="ProbeGuiHoldTexture"/>).</summary>
    internal static Texture? HeldTexture;

    /// <summary>Remembers the texture GuiImage drew an image with.</summary>
    [BlitzCommand] public static void ProbeGuiHoldTexture(BlitzRuntime runtime, int image) =>
        HeldTexture = ImageCommands.Image(runtime, image, 0).Prepare(0, out _, out _);

    /// <summary>1 when the remembered texture was disposed.</summary>
    [BlitzCommand] public static int ProbeGuiTextureFreed(BlitzRuntime runtime) => HeldTexture!.IsDisposed ? 1 : 0;

    /// <summary>A character typed on the window's own keyboard.</summary>
    [BlitzCommand] public static void ProbeWindowChar(BlitzRuntime runtime, string c) =>
        ((WindowHost)runtime.Host).OpenWindowForTests!.Keyboard.Type(c[0]);

    /// <summary>How many theme sounds the run's GUI played.</summary>
    [BlitzCommand] public static int ProbeGuiThemeSounds(BlitzRuntime runtime) => runtime.State<GuiState>().ThemeSoundsPlayed;

    /// <summary>How many sounds and channels the run's handle table holds.</summary>
    [BlitzCommand] public static int ProbeAudioHandles(BlitzRuntime runtime) =>
        runtime.Handles.All<BlitzSound>().Count() + runtime.Handles.All<BlitzChannel>().Count();

    /// <summary>A key goes down and up on the window's own keyboard (a <see cref="Key"/> name).</summary>
    [BlitzCommand] public static void ProbeWindowKey(BlitzRuntime runtime, string key)
    {
        var window = ((WindowHost)runtime.Host).OpenWindowForTests!;
        var k = Enum.Parse<Key>(key);
        window.Keyboard.Press(k);
        window.Keyboard.Release(k);
    }
}

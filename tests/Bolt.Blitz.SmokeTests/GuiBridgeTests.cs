using System.Numerics;
using Bolt.Ui;

namespace Bolt.Blitz.SmokeTests;

/// <summary>The Gui commands' bridge in a window: frames, the block stack and its errors, the GUI drawn into the back
/// buffer over the 3D picture, and the host's input in program pixels.</summary>
[Collection(WindowCollection.Name)]
[Trait("Category", "Gpu")]
public sealed class GuiBridgeTests
{
    const string Header = "Graphics 640,360,0,2\n";

    [Fact] public void GuiEnd_without_GuiBegin_stops_the_program() =>
        Assert.Equal("GuiEnd without GuiBegin", Fails("GuiEnd"));

    [Fact] public void GuiBegin_twice_stops_the_program() =>
        Assert.Equal("GuiBegin without GuiEnd", Fails("GuiBegin : GuiBegin"));

    [Fact] public void A_wrong_end_names_the_open_block() =>
        Assert.Equal("GuiEndRow, but GuiPanel \"options\" is open",
            Fails("GuiBegin : GuiPanel \"options\",0,0,100,100 : GuiEndRow"));

    [Fact] public void An_end_with_nothing_open_names_its_block()
    {
        Assert.Equal("GuiEndRow without GuiRow", Fails("GuiBegin : GuiEndRow"));
        Assert.Equal("GuiEndPanel without GuiPanel", Fails("GuiBegin : GuiEndPanel"));
        Assert.Equal("GuiEndScroll without GuiScroll", Fails("GuiBegin : GuiRow : GuiEndRow : GuiEndScroll"));
    }

    [Fact] public void An_unclosed_panel_is_named_at_GuiEnd() =>
        Assert.Equal("GuiPanel \"options\" is not closed", Fails("GuiBegin : GuiPanel \"options\",0,0,100,100 : GuiEnd"));

    [Fact] public void An_unclosed_row_is_named_at_GuiEnd() =>
        Assert.Equal("GuiRow is not closed",
            Fails("GuiBegin : GuiPanel \"options\",0,0,100,100 : GuiRow : GuiEnd"));

    /// <summary>Review Focus 2: a program that forgets GuiEnd before Flip.</summary>
    [Fact] public void Flip_inside_a_GUI_frame_stops_the_program() =>
        Assert.Equal("GuiBegin without GuiEnd", Fails("GuiBegin : Flip"));

    [Fact] public void A_control_outside_a_frame_stops_the_program()
    {
        Assert.Equal("Gui commands need GuiBegin first", Fails("GuiPanel \"p\",0,0,10,10"));
        Assert.Equal("Gui commands need GuiBegin first", Fails("GuiRow"));
        Assert.Equal("Gui commands need GuiBegin first", Fails("GuiBegin : GuiEnd : GuiColumn"));
    }

    [Fact] public void An_unknown_anchor_stops_the_program() =>
        Assert.Equal("Unknown anchor \"middle\": use top-left, top, top-right, left, center, right, bottom-left, bottom or bottom-right",
            Fails("GuiBegin : GuiPanel \"p\",0,0,10,10,\"middle\""));

    [Fact] public void Blocks_nest_and_frames_repeat()
    {
        var output = GraphicsRun.Run(Header + """
            For frame = 1 To 3
                Cls
                GuiBegin
                GuiPanel "options", 10, 10, 300, 300, "Center"
                    GuiRow : GuiEndRow
                    GuiColumn "muted" : GuiEndColumn
                    GuiGrid 2 : GuiEndGrid
                    GuiScroll "list", 100
                        GuiRow : GuiEndRow
                    GuiEndScroll
                GuiEndPanel
                GuiEnd
                Flip
            Next
            Print "ok"
            """).Output;
        Assert.Equal("ok\n", output);
    }

    [Fact] public void A_panel_is_drawn_over_the_3D_picture()
    {
        var output = GraphicsRun.Run("""
            Graphics3D 640,360,0,2
            cam = CreateCamera()
            CameraClsColor cam, 0, 0, 255
            RenderWorld
            GuiBegin
            GuiPanel "p", 0, 0, 200, 100
            GuiEndPanel
            GuiEnd
            Flip
            Print Hex(ReadPixel(100, 50) And $FFFFFF)
            Print Hex(ReadPixel(400, 200) And $FFFFFF)
            """).Output.Split('\n');
        AssertPanelOverBlue(output[0]);
        Assert.Equal("000000FF", output[1]);
    }

    /// <summary>Between GuiBegin and GuiEnd the program draws into an image and waits (a pump point, which presents the
    /// display drawn so far): GuiEnd still draws the GUI into the back buffer, and the image holds what was drawn into
    /// it.</summary>
    [Fact] public void Drawing_elsewhere_and_a_present_inside_a_frame_keep_the_GUI_on_the_back_buffer()
    {
        var output = GraphicsRun.Run(Header + """
            ClsColor 0, 0, 255
            Cls
            img = CreateImage(32, 32)
            GuiBegin
            GuiPanel "p", 0, 0, 200, 100
            SetBuffer ImageBuffer(img)
            ClsColor 255, 0, 0
            Cls
            SetBuffer BackBuffer()
            Delay 40
            x = MouseX()
            GuiEndPanel
            GuiEnd
            Flip
            Print Hex(ReadPixel(100, 50) And $FFFFFF)
            Print Hex(ReadPixel(400, 200) And $FFFFFF)
            Print Hex(ReadPixel(16, 16, ImageBuffer(img)) And $FFFFFF)
            """).Output.Split('\n');
        AssertPanelOverBlue(output[0]);
        Assert.Equal("000000FF", output[1]);
        Assert.Equal("00FF0000", output[2]);
    }

    /// <summary>The pointer the GUI sees is where MouseX and MouseY say it is (program pixels).</summary>
    [Fact] public void The_pointer_is_in_program_pixels()
    {
        var output = GraphicsRun.Run(Header + """
            MoveMouse 50, 50
            GuiBegin
            GuiPanel "p", 40, 40, 100, 100
            GuiEndPanel
            GuiEnd
            Print ProbeGuiWantsMouse()
            MoveMouse 300, 300
            GuiBegin
            GuiPanel "p", 40, 40, 100, 100
            GuiEndPanel
            GuiEnd
            Print ProbeGuiWantsMouse()
            """, null, typeof(GuiProbe)).Output;
        Assert.Equal("1\n0\n", output);
    }

    [Fact] public void A_scripted_input_reaches_the_GUI()
    {
        var output = GraphicsRun.Run(Header + """
            GuiBegin
            GuiPanel "p", 40, 40, 100, 100
            GuiEndPanel
            GuiEnd
            Print ProbeGuiWantsMouse()
            """, host => host.GuiInputForTests = input => input with { Pointer = new Vector2(50, 50) },
            typeof(GuiProbe)).Output;
        Assert.Equal("1\n", output);
    }

    /// <summary>GuiWantsMouse (and GuiWantsKeys) answer for the last GuiEnd only while it was in this frame or the last:
    /// a GUI that reappears answers 0 between its first GuiBegin and GuiEnd, not what it wanted frames ago.</summary>
    [Fact] public void A_GUI_that_reappears_wants_nothing_until_its_first_GuiEnd()
    {
        var output = GraphicsRun.Run(Header + """
            GuiBegin : GuiPanel "p", 40, 40, 100, 100 : GuiEndPanel : GuiEnd : Flip
            Print GuiWantsMouse()
            Flip : Flip
            Print GuiWantsMouse()
            GuiBegin
            Print GuiWantsMouse()
            GuiPanel "p", 40, 40, 100, 100 : GuiEndPanel
            GuiEnd
            Print GuiWantsMouse()
            """, host => host.GuiInputForTests = input => input with { Pointer = new Vector2(50, 50) }).Output;
        Assert.Equal("1\n0\n0\n1\n", output);
    }

    /// <summary>The window's input reaches the GUI through its events: a key press, typed characters and a click made
    /// while the program runs, then several pumps (each starts a new window input step, clearing the window's own
    /// edges) before GuiBegin. The GUI gets them at the next GuiBegin, once. The real mouse counts in this test (and the
    /// others here that turn IgnoreRealMouse off): the probes press the window's own mouse, which is what the host
    /// ignores while IgnoreRealMouse is set. A hand on the mouse during the run could change their results.</summary>
    [Fact] public void Presses_and_typing_survive_the_pumps_before_GuiBegin()
    {
        var output = GraphicsRun.Run(Header + """
            GuiBegin : GuiEnd
            ProbeWindowPress
            For i = 1 To 5
                Delay 5
                x = MouseX()
            Next
            Print ProbeWindowStillPressed()
            GuiBegin
            Print ProbeGuiStep()
            GuiEnd
            GuiBegin
            Print ProbeGuiStep()
            GuiEnd
            """, host => host.IgnoreRealMouse = false, typeof(GuiProbe)).Output;
        Assert.Equal("0\nA:1 typed:hi pressed:1 down:1\nA:0 typed: pressed:0 down:1\n", output);
    }

    /// <summary>A GUI shown again after frames without GuiBegin (a pause menu) gets no stale input: each Flip of a frame
    /// without GuiBegin drops what was gathered.</summary>
    [Fact] public void Input_of_frames_without_GuiBegin_is_dropped_at_Flip()
    {
        var output = GraphicsRun.Run(Header + """
            GuiBegin : GuiEnd : Flip
            ProbeWindowPress
            Flip
            Flip
            GuiBegin
            Print ProbeGuiStep()
            GuiEnd
            """, host => host.IgnoreRealMouse = false, typeof(GuiProbe)).Output;
        Assert.Equal("A:0 typed: pressed:0 down:1\n", output);
    }

    /// <summary>The host itself drops what it gathered for the GUI at a Flip when no GuiBegin took it since the Flip
    /// before. Read from the host directly: GuiBegin of a GUI that has just appeared would drop the edges anyway
    /// (ruling R3), which hides whether the host did.</summary>
    [Fact] public void The_host_drops_GUI_input_at_a_Flip_without_GuiBegin()
    {
        var output = GraphicsRun.Run(Header + """
            ProbeWindowPress
            Delay 5
            Flip
            Print ProbeHostStep()
            """, host => host.IgnoreRealMouse = false, typeof(GuiProbe)).Output;
        Assert.Equal("A:0 esc:0 typed: pressed:0\n", output);
    }

    /// <summary>An Escape that arrives after the GUI's last GuiEnd (the frame it stops being drawn): the program's KeyHit
    /// reads it, and GuiWantsKeys gives the GUI's last answer (0: it wanted no keys) in the next frame, so the game
    /// acts on it; then the GUI is gone and wants nothing. The host kept the Escape across the GUI's last Flip (a GUI
    /// frame took its step since the Flip before) and drops it at the next one, so a GUI shown again never gets it.</summary>
    [Fact] public void An_Escape_arriving_as_the_GUI_disappears_is_the_game_s()
    {
        var output = GraphicsRun.Run(Header + """
            GuiBegin : GuiEnd : Flip
            GuiBegin : GuiEnd
            ProbeWindowEscape
            Delay 5
            Flip
            Print KeyHit(1)
            Print GuiWantsKeys()
            Flip
            Print GuiWantsKeys()
            Print ProbeHostStep()
            """, null, typeof(GuiProbe)).Output;
        Assert.Equal("1\n0\n0\nA:0 esc:0 typed: pressed:0\n", output);
    }

    /// <summary>Input that arrives after a Flip reaches the next GuiBegin of a GUI shown every frame. (Ruling R3: a GUI
    /// that has just appeared takes no edges, so the frame before has a GuiBegin.)</summary>
    [Fact] public void Input_after_the_last_Flip_reaches_the_next_GuiBegin()
    {
        var output = GraphicsRun.Run(Header + """
            GuiBegin : GuiEnd : Flip
            ProbeWindowPress
            Delay 5
            x = MouseX()
            GuiBegin
            Print ProbeGuiStep()
            GuiEnd
            """, host => host.IgnoreRealMouse = false, typeof(GuiProbe)).Output;
        Assert.Equal("A:1 typed:hi pressed:1 down:1\n", output);
    }

    /// <summary>The typed text gathered for the GUI is capped at 256 characters.</summary>
    [Fact] public void Typed_text_for_the_GUI_is_capped()
    {
        var output = GraphicsRun.Run(Header + """
            GuiBegin : GuiEnd
            ProbeWindowType 300
            GuiBegin
            Print ProbeGuiTypedLength()
            GuiEnd
            """, null, typeof(GuiProbe)).Output;
        Assert.Equal("256\n", output);
    }

    /// <summary>Ruling R3: the Escape that pauses a game (KeyHit(1)) and opens its GUI menu in the same frame is not the
    /// menu's Back, nor on the next frame; a later Escape, with the GUI shown the frame before, is.</summary>
    [Fact] public void The_Escape_that_opens_a_GUI_is_not_its_Back()
    {
        var output = GraphicsRun.Run(Header + """
            ProbeWindowEscape
            Delay 5
            Print KeyHit(1)
            GuiBegin : Print ProbeGuiBack() : GuiEnd : Flip
            GuiBegin : Print ProbeGuiBack() : GuiEnd : Flip
            ProbeWindowEscape
            Delay 5
            GuiBegin : Print ProbeGuiBack() : GuiEnd
            """, null, typeof(GuiProbe)).Output;
        Assert.Equal("1\n0\n0\n1\n", output);
    }

    /// <summary>Ruling R3: a click whose press and release arrive in the frame a GUI first appears presses no button
    /// under the pointer; the same click on the next GUI frame does.</summary>
    [Fact] public void A_click_presses_a_button_only_once_the_GUI_was_shown_the_frame_before()
    {
        GuiProbe.ButtonCentre = null;
        var output = GraphicsRun.Run(Header + """
            ProbeGuiAtButton
            ProbeWindowClick
            Delay 5
            GuiBegin : Print ProbeGuiButton() : GuiEnd : Flip
            ProbeWindowClick
            Delay 5
            GuiBegin : Print ProbeGuiButton() : GuiEnd : Flip
            """, host =>
            {
                host.IgnoreRealMouse = false;
                host.GuiInputForTests = input => input with { Pointer = GuiProbe.ButtonCentre ?? new Vector2(-100, -100) };
            }, typeof(GuiProbe)).Output;
        Assert.Equal("0\n1\n", output);
    }

    static void AssertPanelOverBlue(string hex)
    {
        var panel = Theme.Dark.GetColor("panel", null, "color");
        float a = panel.A / 255f;
        var expected = (R: panel.R * a, G: panel.G * a, B: panel.B * a + 255 * (1 - a));
        int inside = Convert.ToInt32(hex, 16);
        Assert.InRange((inside >> 16) & 255, expected.R - 4, expected.R + 4);
        Assert.InRange((inside >> 8) & 255, expected.G - 4, expected.G + 4);
        Assert.InRange(inside & 255, expected.B - 4, expected.B + 4);
    }

    static string Fails(string program) => GraphicsRun.Fails(Header + program).BlitzMessage;
}

/// <summary>Looks at the run's GUI.</summary>
public static class GuiProbe
{
    /// <summary>1 when the GUI wanted the mouse at its last GuiEnd.</summary>
    [BlitzCommand] public static int ProbeGuiWantsMouse(BlitzRuntime runtime) =>
        runtime.State<GuiState>().Of(runtime).WantsMouse ? 1 : 0;

    /// <summary>Presses A, types "hi" and presses the left button through the window's own input, as its events
    /// would.</summary>
    [BlitzCommand] public static void ProbeWindowPress(BlitzRuntime runtime)
    {
        var window = Window(runtime);
        window.Keyboard.Press(Key.A);
        window.Keyboard.Type('h');
        window.Keyboard.Type('i');
        window.Mouse.Press(MouseButton.Left);
    }

    /// <summary>1 while the window itself still reports the presses of <see cref="ProbeWindowPress"/> as this step's.</summary>
    [BlitzCommand] public static int ProbeWindowStillPressed(BlitzRuntime runtime)
    {
        var window = Window(runtime);
        return window.Keyboard.WasPressed(Key.A) || window.Mouse.WasPressed(MouseButton.Left)
            || window.Keyboard.TypedThisStep.Length > 0 ? 1 : 0;
    }

    /// <summary>What the GUI's frame got: A pressed, the typed text, the left button pressed and held.</summary>
    [BlitzCommand] public static string ProbeGuiStep(BlitzRuntime runtime)
    {
        var input = runtime.State<GuiState>().Of(runtime).Input;
        return $"A:{(input.KeysPressed.Contains(Key.A) ? 1 : 0)} typed:{input.Typed} " +
               $"pressed:{(input.PointerPressed ? 1 : 0)} down:{(input.PointerDown ? 1 : 0)}";
    }

    /// <summary>What the host gathered for the GUI since it was last read (taken, as GuiBegin takes it): A and Escape
    /// pressed, the typed text, the left button pressed.</summary>
    [BlitzCommand] public static string ProbeHostStep(BlitzRuntime runtime)
    {
        var input = ((WindowHost)runtime.Host).ReadGuiInput();
        return $"A:{(input.KeysPressed.Contains(Key.A) ? 1 : 0)} esc:{(input.KeysPressed.Contains(Key.Escape) ? 1 : 0)} " +
               $"typed:{input.Typed} pressed:{(input.PointerPressed ? 1 : 0)}";
    }

    /// <summary>Types the character "x" this many times through the window's own keyboard.</summary>
    [BlitzCommand] public static void ProbeWindowType(BlitzRuntime runtime, int count)
    {
        var window = Window(runtime);
        for (int i = 0; i < count; i++)
            window.Keyboard.Type('x');
    }

    /// <summary>The length of the text the GUI's frame got as typed.</summary>
    [BlitzCommand] public static int ProbeGuiTypedLength(BlitzRuntime runtime) =>
        runtime.State<GuiState>().Of(runtime).Input.Typed.Length;

    /// <summary>Escape goes up and down through the window's own keyboard.</summary>
    [BlitzCommand] public static void ProbeWindowEscape(BlitzRuntime runtime)
    {
        var window = Window(runtime);
        // Released first: the window raises no press for a key it has down, and the probe leaves Escape down, so a
        // second call would press nothing.
        window.Keyboard.Release(Key.Escape);
        window.Keyboard.Press(Key.Escape);
    }

    /// <summary>The left button goes down and up through the window's own mouse.</summary>
    [BlitzCommand] public static void ProbeWindowClick(BlitzRuntime runtime)
    {
        var window = Window(runtime);
        window.Mouse.Press(MouseButton.Left);
        window.Mouse.Release(MouseButton.Left);
    }

    /// <summary>1 when the GUI's frame is a Back frame.</summary>
    [BlitzCommand] public static int ProbeGuiBack(BlitzRuntime runtime) => runtime.State<GuiState>().Of(runtime).Back ? 1 : 0;

    /// <summary>Where the button of <see cref="ProbeGuiButton"/> is, in GUI units (one per pixel at 640x360), once
    /// found.</summary>
    internal static Vector2? ButtonCentre;

    /// <summary>Finds where <see cref="ProbeGuiButton"/>'s button is: a GUI frame of its own, with no input.</summary>
    [BlitzCommand] public static void ProbeGuiAtButton(BlitzRuntime runtime)
    {
        var gui = new Gui();
        var graphics = runtime.Graphics;
        gui.Begin(graphics.DrawInto(graphics.Back), default(GuiInput));
        using (gui.Panel("p", 0, 0, 200, 100))
            gui.Button("Go");
        var rect = gui.LastRect;
        gui.End();
        ButtonCentre = new Vector2(rect.X + rect.Width / 2, rect.Y + rect.Height / 2);
    }

    /// <summary>A panel with the button "Go" in the run's GUI: 1 when it was clicked this frame.</summary>
    [BlitzCommand] public static int ProbeGuiButton(BlitzRuntime runtime)
    {
        var gui = runtime.State<GuiState>().InFrameOf(runtime);
        using (gui.Panel("p", 0, 0, 200, 100))
            return gui.Button("Go") ? 1 : 0;
    }

    static Window Window(BlitzRuntime runtime) => ((WindowHost)runtime.Host).OpenWindowForTests!;
}

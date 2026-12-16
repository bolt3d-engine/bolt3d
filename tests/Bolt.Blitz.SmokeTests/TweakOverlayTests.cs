namespace Bolt.Blitz.SmokeTests;

/// <summary>The tweaks overlay in a running program: F1 in debug runs that use tweaks, drawn over the window and not into
/// the program's picture, the program's input held back while it is open, the pointer, and closing at waits.</summary>
[Collection(WindowCollection.Name)]
[Trait("Category", "Gpu")]
public sealed class TweakOverlayTests
{
    const string Header = """
        Graphics 640,360,0,2
        SetBuffer BackBuffer()

        """;

    const string UsesTweak = "jump# = Tweak(\"player/jump\", 12, 4, 20)\n";

    /// <summary>Presses and lets go of a key.</summary>
    const string F1 = "ProbeKey 59, 1 : ProbeKey 59, 0\n";

    static string Run(string source, bool debug = true, Action<WindowHost>? setup = null,
        FullscreenChoice fullscreen = FullscreenChoice.Never) =>
        GraphicsRun.RunWith(source, o =>
        {
            o.Debug = debug;
            o.Fullscreen = fullscreen;
            o.Commands.Add(typeof(DisplayProbe));
            o.Commands.Add(typeof(OverlayProbe));
        }, host =>
        {
            host.CapturePresents = true;
            setup?.Invoke(host);
        }).Output;

    [Fact] public void F1_opens_the_overlay_over_the_window_not_the_display() =>
        Assert.Equal("0 0\n1 0\n", Run(Header + UsesTweak + """
            Cls : Flip
            Print ProbeOverlayOpen() + " " + ProbeWindowPixel(0.98, 0.3)
            """ + "\n" + F1 + """
            Cls : Flip
            Print ProbeOverlayOpen() + " " + ProbeDisplay(630, 100)
            If ProbeWindowPixel(0.98, 0.3) = 0 Then Print "overlay not drawn"
            """));

    [Fact] public void F1_reaches_a_program_without_tweaks() =>
        Assert.Equal("0 1\n", Run(Header + F1 + "Print ProbeOverlayOpen() + \" \" + KeyHit(59)"));

    [Fact] public void Watch_alone_gives_F1_to_the_overlay() =>
        Assert.Equal("1 0\n", Run(Header + "Watch \"x\", 1\n" + F1 + "Print ProbeOverlayOpen() + \" \" + KeyHit(59)"));

    [Fact] public void F1_does_not_reach_a_program_with_tweaks() =>
        Assert.Equal("1 0\n0 0\n", Run(Header + UsesTweak + F1 + "Print ProbeOverlayOpen() + \" \" + KeyHit(59)\n" + F1 +
            "Print ProbeOverlayOpen() + \" \" + KeyHit(59)"));

    [Fact] public void No_overlay_in_release() =>
        Assert.Equal("0 1\n", Run(Header + UsesTweak + F1 + "Print ProbeOverlayOpen() + \" \" + KeyHit(59)", debug: false));

    [Fact] public void Keys_and_clicks_go_to_the_overlay_while_open() =>
        Assert.Equal("0 0 0\n1 1\n", Run(Header + UsesTweak + F1 + """
            ProbeKey 57, 1 : ProbeKey 57, 0
            ProbeButton 1, 1 : ProbeButton 1, 0
            Print KeyHit(57) + " " + MouseHit(1) + " " + GetKey()
            """ + "\n" + F1 + """
            ProbeKey 57, 1 : ProbeKey 57, 0
            ProbeButton 1, 1 : ProbeButton 1, 0
            Print KeyHit(57) + " " + MouseHit(1)
            """));

    [Fact] public void A_key_released_while_open_reaches_the_game() =>
        Assert.Equal("1\n0\n", Run(Header + UsesTweak + "ProbeKey 205, 1\n" + F1 + """
            Print KeyDown(205)
            ProbeKey 205, 0
            Print KeyDown(205)
            """));

    [Fact] public void The_program_gui_sees_nothing_while_open() =>
        Assert.Equal("1\n0\n1\n", Run(Header + UsesTweak + """
            Function Frame()
                Cls
                GuiBegin
                GuiPanel "p", 0, 0, 300, 300
                GuiEndPanel
                GuiEnd
                Flip
            End Function
            ProbeMove 100, 100
            Frame() : Frame()
            Print GuiWantsMouse()
            """ + "\n" + F1 + """
            Frame() : Frame()
            Print GuiWantsMouse()
            """ + "\n" + F1 + """
            Frame() : Frame()
            Print GuiWantsMouse()
            """));

    [Fact] public void A_mouse_release_while_open_does_not_reach_the_program_gui() =>
        GraphicsRun.OnGpu(() =>
        {
            using var window = new Window(64, 64, "release", vsync: false);
            var feed = new HostInputFeed(_ => default);
            feed.Attach(window);
            feed.StartRun(new BlitzRuntime(new TestHost(), new BlitzRunOptions()));
            feed.OverlayOpen = true;
            window.Mouse.Release(MouseButton.Left);
            feed.OverlayOpen = false;
            Assert.False(feed.TakeGuiStep().PointerReleased);
            window.Mouse.Release(MouseButton.Left);
            Assert.True(feed.TakeGuiStep().PointerReleased);
        });

    [Fact] public void The_pointer_is_shown_while_open_and_comes_back_hidden() =>
        Assert.Equal("0\n1\n0\n", Run(Header + UsesTweak + """
            HidePointer
            Flip : k = KeyHit(1) : Print ProbeCursorShown()
            """ + "\n" + F1 + """
            Flip : k = KeyHit(1) : Print ProbeCursorShown()
            """ + "\n" + F1 + """
            Flip : k = KeyHit(1) : Print ProbeCursorShown()
            """));

    [Fact] public void WaitKey_closes_the_overlay() =>
        Assert.Equal("65 0\n", Run(Header + UsesTweak + F1 + "k = WaitKey()\nPrint k + \" \" + ProbeOverlayOpen()",
            setup: host => host.Script.When(HostActivity.WaitKey, h => { h.InjectKey(30, true, 65); h.InjectKey(30, false); })));

    [Fact] public void Delay_keeps_the_overlay_open() =>
        Assert.Equal("1\n", Run(Header + UsesTweak + F1 + "Delay 30\nPrint ProbeOverlayOpen()"));

    /// <summary>Review finding 1: a mouse-look game puts the mouse back in the middle every frame; while the panel is
    /// open the pointer must stay the overlay's, and the game must see no movement.</summary>
    [Fact] public void A_mouse_look_game_neither_moves_nor_sees_the_pointer_while_open() =>
        Assert.Equal("320 180 0 0\n600,100\n", Run(Header + UsesTweak + """
            HidePointer
            MoveMouse 320, 180 : s = MouseXSpeed() : s = MouseYSpeed()
            """ + "\n" + F1 + """
            ProbeMove 600, 100
            Cls : Flip
            Print MouseX() + " " + MouseY() + " " + MouseXSpeed() + " " + MouseYSpeed()
            MoveMouse 320, 180
            Print ProbeOverlayPointer()
            """));

    /// <summary>Review finding 2: Alt+Enter switches to the full screen and back at any time, also while the panel is
    /// open.</summary>
    [Fact] public void Alt_Enter_switches_while_open() =>
        Assert.Equal("0 1\n1 1\n", Run(Header + UsesTweak + F1 + """
            Print ProbeScreen() + " " + ProbeOverlayOpen()
            ProbeKey 56, 1 : ProbeKey 28, 1 : ProbeKey 28, 0 : ProbeKey 56, 0
            Delay 60
            Print ProbeScreen() + " " + ProbeOverlayOpen()
            """, setup: h => h.ScreenForTests = (900, 400), fullscreen: FullscreenChoice.Program));

    [Fact] public void Esc_closes_without_reaching_the_game() =>
        Assert.Equal("0 0\n", Run(Header + UsesTweak + F1 + "ProbeKey 1, 1 : ProbeKey 1, 0\nPrint ProbeOverlayOpen() + \" \" + KeyHit(1)"));

    [Fact] public void A_changed_value_reaches_the_next_Tweak_call() =>
        Assert.Equal("12.0\n12.8\n", Run(Header + UsesTweak + "Print jump#\n" + F1 + """
            Cls : Flip
            ProbeKey 208, 1 : ProbeKey 208, 0
            Cls : Flip
            ProbeKey 205, 1 : ProbeKey 205, 0
            Cls : Flip
            jump# = Tweak("player/jump", 12, 4, 20)
            Print jump#
            """));
}

/// <summary>Commands that let a test program drive the window host as a player would, and look at the window.</summary>
public static class OverlayProbe
{
    static WindowHost Host(BlitzRuntime runtime) => (WindowHost)runtime.Host;

    [BlitzCommand] public static void ProbeKey(BlitzRuntime runtime, int scancode, int down) => Host(runtime).InjectKey(scancode, down != 0);

    [BlitzCommand] public static void ProbeButton(BlitzRuntime runtime, int button, int down) =>
        Host(runtime).InjectMouseButton(button, down != 0);

    [BlitzCommand] public static void ProbeMove(BlitzRuntime runtime, int x, int y) => Host(runtime).InjectMouseMove(x, y);

    [BlitzCommand] public static int ProbeOverlayOpen(BlitzRuntime runtime) => Host(runtime).TweakOverlayOpen ? 1 : 0;

    [BlitzCommand] public static int ProbeScreen(BlitzRuntime runtime) => Host(runtime).InFullscreen ? 1 : 0;

    /// <summary>Where the overlay's pointer is, in the program's pixels.</summary>
    [BlitzCommand] public static string ProbeOverlayPointer(BlitzRuntime runtime)
    {
        var (x, y) = Host(runtime).OverlayPointerInDisplay;
        return x + "," + y;
    }

    [BlitzCommand] public static int ProbeCursorShown(BlitzRuntime runtime) => Host(runtime).CursorShownForTests ? 1 : 0;

    /// <summary>The window's pixel at the last present, as RGB, at a share of its width and height (the window may be
    /// larger than the program's picture on a scaled desktop).</summary>
    [BlitzCommand] public static int ProbeWindowPixel(BlitzRuntime runtime, float x, float y)
    {
        var (width, height, pixels) = Host(runtime).LastPresented!.Value;
        var p = pixels[(int)(y * height) * width + (int)(x * width)];
        return (p.R << 16) | (p.G << 8) | p.B;
    }
}

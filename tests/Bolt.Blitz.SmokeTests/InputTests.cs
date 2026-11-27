using System.Diagnostics;

namespace Bolt.Blitz.SmokeTests;

/// <summary>Keyboard, mouse and program lifetime in the window host, with events injected by a <see cref="HostScript"/>
/// (no real keys are pressed). Scancodes and ASCII codes are those of Blitz3D 1.98's manual (ScanCodes page) and
/// gxinput.cpp toAscii.</summary>
[Collection(WindowCollection.Name)]
public class InputTests
{
    const int Esc = 1, Y = 21, N = 49, A = 30, LShift = 42, Space = 57, Enter = 28;

    static (WindowHost Host, string Output) Run(string source, Action<HostScript> script, params Type[] commands) =>
        GraphicsRun.Run(source, host => script(host.Script), commands);

    static void Press(WindowHost host, int scancode, int ascii = 0)
    {
        host.InjectKey(scancode, true, ascii);
        host.InjectKey(scancode, false);
    }

    [Fact]
    public void KeyHit_counts_two_presses_then_reads_zero() =>
        Assert.Equal("2\n0\n", Run("Delay 30\nPrint KeyHit(57)\nPrint KeyHit(57)",
            s => s.When(HostActivity.Delay, h => { Press(h, Space); Press(h, Space); })).Output);

    [Fact]
    public void KeyDown_is_true_while_the_key_is_down() =>
        Assert.Equal("1\n0\n", Run("Delay 30\nPrint KeyDown(57)\nDelay 30\nPrint KeyDown(57)",
            s => s.When(HostActivity.Delay, h => h.InjectKey(Space, true))
                  .When(HostActivity.Delay, h => h.InjectKey(Space, false))).Output);

    [Fact]
    public void WaitKey_returns_27_for_Esc_and_28_to_31_for_the_arrows() =>
        Assert.Equal("27\n28\n29\n30\n31\n", Run("For i=1 To 5 : Print WaitKey() : Next",
            s => s.When(HostActivity.WaitKey, h => Press(h, Esc))
                  .When(HostActivity.WaitKey, h => Press(h, 200))
                  .When(HostActivity.WaitKey, h => Press(h, 208))
                  .When(HostActivity.WaitKey, h => Press(h, 205))
                  .When(HostActivity.WaitKey, h => Press(h, 203))).Output);

    [Fact]
    public void WaitKey_skips_keys_with_no_ascii() =>
        Assert.Equal("13\n", Run("Print WaitKey()",
            s => s.When(HostActivity.WaitKey, h => { Press(h, 59); Press(h, LShift); Press(h, Enter); })).Output);

    [Fact]
    public void GetKey_returns_65_for_Shift_A_and_97_for_A() =>
        Assert.Equal("0\n65\n97\n0\n", Run("Delay 30\nPrint GetKey()\nPrint GetKey()\nPrint GetKey()\nPrint GetKey()",
            s => s.When(HostActivity.Delay, h =>
            {
                h.InjectKey(LShift, true);
                Press(h, A);
                h.InjectKey(LShift, false);
                Press(h, A);
            })).Output);

    [Fact]
    public void A_typed_character_is_the_ascii_of_its_key() =>
        Assert.Equal("233\n", Run("Print WaitKey()", s => s.When(HostActivity.WaitKey, h => Press(h, 3, 0xE9))).Output);

    [Fact]
    public void FlushKeys_forgets_queued_presses() =>
        Assert.Equal("0\n0\n", Run("Delay 30\nFlushKeys\nPrint KeyHit(30)\nPrint GetKey()",
            s => s.When(HostActivity.Delay, h => Press(h, A))).Output);

    [Fact]
    public void A_present_between_two_reads_does_not_lose_a_hit() =>
        Assert.Equal("1\n", Run("Delay 30\nCls\nFlip\nCls\nFlip\nPrint KeyHit(57)",
            s => s.When(HostActivity.Delay, h => Press(h, Space))).Output);

    [Fact]
    public void Mouse_buttons_wait_hit_and_queue() =>
        Assert.Equal("2\n1\n1\n1\n3\n", Run(   // MouseHit(2) counts the press WaitMouse took
            "Print WaitMouse()\nDelay 30\nPrint MouseDown(1)\nPrint MouseHit(2)\nPrint GetMouse()\nPrint GetMouse()",
            s => s.When(HostActivity.WaitMouse, h => { h.InjectMouseButton(2, true); h.InjectMouseButton(2, false); })
                  .When(HostActivity.Delay, h => { h.InjectMouseButton(1, true); h.InjectMouseButton(3, true); })).Output);

    [Fact]
    public void MouseXSpeed_is_the_movement_since_it_was_last_called() =>
        Assert.Equal("10\n10\n15\n0\n25\n", Run("Delay 30\nPrint MouseXSpeed()\nPrint MouseX()\nDelay 30\nPrint MouseXSpeed()\nPrint MouseXSpeed()\nPrint MouseX()",
            s => s.When(HostActivity.Delay, h => h.InjectMouseMove(10, 20))
                  .When(HostActivity.Delay, h => h.InjectMouseMove(25, 20))).Output);

    /// <summary>A move of the real pointer over the test window (here a WM_MOUSEMOVE posted to the window, which leaves
    /// the real pointer where it is) must not reach a program whose input is scripted: before or after the injected
    /// move it changed MouseX and the speeds, which made these tests fail whenever a hand was on the mouse.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_real_pointer_move_does_not_disturb_injected_moves(bool realMoveFirst)
    {
        if (!OperatingSystem.IsWindows())
            return;
        Action<WindowHost> real = _ => RealPointer.PostMoveToOwnWindow(100, 100), injected = h => h.InjectMouseMove(10, 20);
        Assert.Equal("10\n10\n20\n", Run("Delay 60\nDelay 60\nPrint MouseXSpeed()\nPrint MouseX()\nPrint MouseY()",
            s => s.When(HostActivity.Delay, realMoveFirst ? real : injected)
                  .When(HostActivity.Delay, realMoveFirst ? injected : real)).Output);
    }

    /// <summary>The move is injected in a second Delay: when Graphics resizes the window under a resting real pointer,
    /// Windows reports a pointer move a little later, which could otherwise land after the injected one.</summary>
    [Fact]
    public void The_mouse_is_clamped_to_the_graphics_size() =>
        Assert.Equal("319\n0\n", Run("Graphics 320,200,0,2\nDelay 100\nDelay 30\nPrint MouseX()\nPrint MouseY()",
            s => s.When(HostActivity.Delay, _ => { }).When(HostActivity.Delay, h => h.InjectMouseMove(900, -40))).Output);

    [Fact]
    public void MouseZ_counts_wheel_notches() =>
        Assert.Equal("3\n3\n-1\n", Run("Delay 30\nPrint MouseZ()\nPrint MouseZSpeed()\nDelay 30\nPrint MouseZ()",
            s => s.When(HostActivity.Delay, h => { h.InjectWheel(2); h.InjectWheel(1); })
                  .When(HostActivity.Delay, h => h.InjectWheel(-4))).Output);

    [Fact]
    public void HidePointer_and_ShowPointer_reach_the_window() =>
        Assert.Equal("0\n1\n", Run("HidePointer\nDelay 1\nPrint ProbePointer()\nShowPointer\nDelay 1\nPrint ProbePointer()",
            _ => { }, typeof(InputProbe)).Output);

    [Fact]
    public void Bad_scancodes_and_buttons_read_as_zero() =>
        Assert.Equal("0\n0\n0\n0\n", Run("Print KeyDown(300)\nPrint KeyHit(-1)\nPrint MouseDown(4)\nPrint MouseHit(0)", _ => { }).Output);

    // ----- Review Focus 5: closing the window while the program waits or polls -----

    [Theory]
    [InlineData("Print \"a\"\nWaitKey()\nPrint \"b\"", "WaitKey")]
    [InlineData("Print \"a\"\nWaitMouse()\nPrint \"b\"", "WaitMouse")]
    [InlineData("Print \"a\"\nDelay 100000\nPrint \"b\"", "Delay")]
    [InlineData("Print \"a\"\nx$=Input(\"? \")\nPrint \"b\"", "Input")]
    public void A_close_while_waiting_ends_the_program_at_once(string source, string activity)
    {
        var watch = Stopwatch.StartNew();
        var (host, output) = Run(source, s => s.When(Enum.Parse<HostActivity>(activity), h => h.InjectClose()));
        Assert.True(watch.ElapsedMilliseconds < 1000, $"Took {watch.ElapsedMilliseconds} ms");
        Assert.StartsWith("a\n", output);
        Assert.DoesNotContain("b", output);
        Assert.False(host.EndedByEnd);
        Assert.Null(host.OpenWindowForTests);
    }

    [Fact]
    public void A_close_ends_a_loop_that_only_polls_KeyHit()
    {
        var watch = Stopwatch.StartNew();
        var (host, output) = Run("Print \"a\"\nWhile Not KeyHit(1) : Wend\nPrint \"b\"", s => s.AfterPumps(500, h => h.InjectClose()));
        Assert.True(watch.ElapsedMilliseconds < 1000, $"Took {watch.ElapsedMilliseconds} ms");
        Assert.Equal("a\n", output);
        Assert.False(host.EndedByEnd);
    }

    [Fact]
    public void Esc_ends_a_loop_that_waits_for_it() =>
        Assert.Equal("a\nb\n", Run("Print \"a\"\nWhile Not KeyHit(1) : Wend\nPrint \"b\"", s => s.AfterPumps(500, h => Press(h, Esc))).Output);

    [Fact]
    public void Input_reads_a_line_from_the_keyboard() =>
        Assert.Equal("? hi\n[hi]\n", Run("x$=Input(\"? \")\nPrint \"[\"+x$+\"]\"",
            s => s.When(HostActivity.Input, h => { Press(h, 35); Press(h, 23); Press(h, A); Press(h, 14); Press(h, Enter); })).Output);

    // ----- the AppTitle close prompt -----

    [Fact]
    public void The_title_is_shown_on_the_window_and_is_one_space_by_default() =>
        Assert.Equal("[ ]\n[Hello]\n", Run("Print \"[\"+ProbeTitle()+\"]\"\nAppTitle \"Hello\"\nDelay 1\nPrint \"[\"+ProbeTitle()+\"]\"",
            _ => { }, typeof(InputProbe)).Output);

    [Fact]
    public void Answering_no_to_the_close_prompt_keeps_the_program_running_and_the_answer_does_not_leak()
    {
        var (host, output) = GraphicsRun.Run(
            "AppTitle \"T\",\"Really quit?\"\nDelay 50\nPrint \"still here\"\nPrint GetKey()\nPrint KeyHit(49)\nPrint ProbeOpen()",
            h =>
            {
                h.Script.When(HostActivity.Delay, x => x.InjectClose())
                        .When(HostActivity.ClosePrompt, x => Press(x, N));
            }, typeof(InputProbe));
        Assert.Equal("still here\n0\n0\n1\n", output);
        Assert.True(host.PromptsShown > 0);
        Assert.False(host.EndedByEnd);
    }

    [Fact]
    public void Mouse_moves_during_the_close_prompt_reach_the_program() =>
        Assert.Equal("40\n40\n", Run("AppTitle \"T\",\"Really quit?\"\nDelay 50\nPrint MouseX()\nPrint MouseXSpeed()",
            s => s.When(HostActivity.Delay, h => h.InjectClose())
                  .When(HostActivity.ClosePrompt, h => { h.InjectMouseMove(40, 30); Press(h, N); })).Output);

    [Theory]
    [InlineData(true, "0\n1\n")]     // let go during the prompt: up, and only the hit from before
    [InlineData(false, "1\n1\n")]    // still held: down, no new hit
    public void A_key_held_when_the_prompt_opens(bool releasedDuringPrompt, string expected) =>
        Assert.Equal(expected, Run("AppTitle \"T\",\"Really quit?\"\nDelay 50\nPrint KeyDown(57)\nPrint KeyHit(57)",
            s => s.When(HostActivity.Delay, h => { h.InjectKey(Space, true); h.InjectClose(); })
                  .When(HostActivity.ClosePrompt, h =>
                  {
                      if (releasedDuringPrompt) h.InjectKey(Space, false);
                      Press(h, N);
                  })).Output);

    // Ctrl+C in the bolt tool: the forced close does not ask, even with a close prompt set.
    [Fact]
    public void A_forced_close_ends_the_program_without_the_close_prompt()
    {
        var (host, output) = Run("AppTitle \"T\",\"Really quit?\"\nDelay 50\nPrint \"still here\"",
            s => s.When(HostActivity.Delay, h => h.InjectForcedClose()));
        Assert.Equal("", output);
        Assert.Equal(0, host.PromptsShown);
        Assert.False(host.EndedByEnd);
    }

    [Fact]
    public void A_forced_close_while_the_prompt_is_up_ends_the_program()
    {
        var (host, output) = Run("AppTitle \"T\",\"Really quit?\"\nDelay 50\nPrint \"still here\"",
            s => s.When(HostActivity.Delay, h => h.InjectClose()).When(HostActivity.ClosePrompt, h => h.InjectForcedClose()));
        Assert.Equal("", output);
        Assert.Equal(1, host.PromptsShown);
        Assert.False(host.EndedByEnd);
    }

    [Fact]
    public void A_real_close_while_the_prompt_is_up_ends_the_program_and_presents_nothing_more()
    {
        var presentsAtClose = -1;
        var (host, output) = Run("AppTitle \"T\",\"Really quit?\"\nDelay 50\nPrint \"still here\"",
            s => s.When(HostActivity.Delay, h => h.InjectClose())
                  .When(HostActivity.ClosePrompt, h => { presentsAtClose = h.Presents; h.OpenWindowForTests!.Close(); }));
        Assert.Equal("", output);
        Assert.Equal(presentsAtClose, host.Presents);
        Assert.False(host.EndedByEnd);
    }

    /// <summary>Moves the real mouse pointer into the test window.</summary>
    [InputFact]
    public void MoveMouse_reads_back_what_was_set_at_the_desktop_scale() =>
        Assert.Equal("123\n77\n0\n", GraphicsRun.Run("MoveMouse 123,77\nDelay 50\nPrint MouseX()\nPrint MouseY()\nPrint MouseXSpeed()",
            h => h.IgnoreRealMouse = false).Output);

    [Theory]
    [InlineData(Y)]
    [InlineData(Enter)]
    public void Answering_yes_to_the_close_prompt_ends_the_program(int key)
    {
        var (host, output) = Run("AppTitle \"T\",\"Really quit?\"\nDelay 50\nPrint \"still here\"",
            s => s.When(HostActivity.Delay, h => h.InjectClose()).When(HostActivity.ClosePrompt, h => Press(h, key)));
        Assert.Equal("", output);
        Assert.True(host.PromptsShown > 0);
        Assert.False(host.EndedByEnd);
    }

    [Fact]
    public void The_close_prompt_is_drawn_in_the_window()
    {
        var (host, _) = GraphicsRun.Run("AppTitle \"T\",\"Really quit?\"\nDelay 50", h =>
        {
            h.CapturePresents = true;
            h.Script.When(HostActivity.Delay, x => x.InjectClose())
                    .When(HostActivity.ClosePrompt, x => { })
                    .AfterPumps(1, x => Press(x, Esc));
        });
        var (w, hgt, pixels) = host.PromptCapture!.Value;
        Assert.Contains(pixels, p => p.R > 128 && p.G > 128 && p.B > 128);   // white text on the black display
        Assert.True(w > 0 && hgt > 0);
    }

    /// <summary>The polling-loop rate (reported in the task report): KeyHit costs little and the window is asked for
    /// events at most about once a millisecond.</summary>
    [Fact]
    public void A_tight_KeyHit_loop_is_fast_and_pumps_the_window_at_most_once_a_millisecond()
    {
        var (host, output) = Run("t=MilliSecs()\nRepeat : n=n+1 : If KeyHit(1) Then Exit\nUntil MilliSecs()-t>=1000\nPrint n", _ => { });
        var n = int.Parse(output.Trim());
        Console.WriteLine($"KeyHit loop: {n} iterations in 1 s, {host.WindowPumps} window pumps");
        Assert.True(n > 100_000, $"{n} iterations a second");
        Assert.True(host.WindowPumps < 1300, $"{host.WindowPumps} window pumps");
    }
}

/// <summary>Stands in for the real pointer without moving it.</summary>
static class RealPointer
{
    delegate bool EnumProc(nint hwnd, nint lParam);

    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool EnumWindows(EnumProc callback, nint lParam);
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(nint hwnd, out uint processId);
    [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool IsWindowVisible(nint hwnd);
    [System.Runtime.InteropServices.DllImport("user32.dll", EntryPoint = "PostMessageW")] static extern bool PostMessage(nint hwnd, uint message, nint wParam, nint lParam);

    /// <summary>Posts "the mouse moved to (x, y) of the client area" (physical pixels) to this process's visible
    /// windows, as Windows does when the pointer moves over them. The pointer itself stays where it is.</summary>
    public static void PostMoveToOwnWindow(int x, int y)
    {
        const uint WmMouseMove = 0x0200;
        var posted = 0;
        EnumWindows((hwnd, _) =>
        {
            GetWindowThreadProcessId(hwnd, out var process);
            if (process == (uint)Environment.ProcessId && IsWindowVisible(hwnd) && PostMessage(hwnd, WmMouseMove, 0, (y << 16) | x))
                posted++;
            return true;
        }, 0);
        Assert.True(posted > 0, "No window of this process took the message.");
    }
}

/// <summary>Commands that let a test program look at the window.</summary>
public static class InputProbe
{
    static Window Window(BlitzRuntime runtime) => ((WindowHost)runtime.Host).OpenWindowForTests!;

    [BlitzCommand] public static int ProbePointer(BlitzRuntime runtime) => Window(runtime).CursorVisible ? 1 : 0;
    [BlitzCommand] public static string ProbeTitle(BlitzRuntime runtime) => Window(runtime).Title;
    [BlitzCommand] public static int ProbeOpen(BlitzRuntime runtime) => Window(runtime).IsOpen ? 1 : 0;
}

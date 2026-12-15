namespace Bolt.Blitz.Tests.Hosting;

/// <summary>The window host's keyboard and mouse rules, fed with event lists (no window). Sources: gxdevice.cpp (hit
/// counters, the 32-entry queue), gxinput.cpp toAscii, bbinput.cpp (mouse speeds, MoveMouse), gxruntime.cpp windowProc
/// (mouse clamping, wheel), the manual's ScanCodes page.</summary>
public class BlitzInputTests
{
    const int Esc = 1, A = 30, Space = 57, LShift = 42, RShift = 54, LCtrl = 29, Q = 16;

    [Theory]
    [InlineData(Key.Escape, 1)]
    [InlineData(Key.Number1, 2)]
    [InlineData(Key.Number9, 10)]
    [InlineData(Key.Number0, 11)]
    [InlineData(Key.Minus, 12)]
    [InlineData(Key.Equal, 13)]
    [InlineData(Key.Backspace, 14)]
    [InlineData(Key.Tab, 15)]
    [InlineData(Key.Q, 16)]
    [InlineData(Key.P, 25)]
    [InlineData(Key.LeftBracket, 26)]
    [InlineData(Key.RightBracket, 27)]
    [InlineData(Key.Enter, 28)]
    [InlineData(Key.ControlLeft, 29)]
    [InlineData(Key.A, 30)]
    [InlineData(Key.L, 38)]
    [InlineData(Key.Semicolon, 39)]
    [InlineData(Key.Apostrophe, 40)]
    [InlineData(Key.GraveAccent, 41)]
    [InlineData(Key.ShiftLeft, 42)]
    [InlineData(Key.BackSlash, 43)]
    [InlineData(Key.Z, 44)]
    [InlineData(Key.M, 50)]
    [InlineData(Key.Comma, 51)]
    [InlineData(Key.Period, 52)]
    [InlineData(Key.Slash, 53)]
    [InlineData(Key.ShiftRight, 54)]
    [InlineData(Key.KeypadMultiply, 55)]
    [InlineData(Key.AltLeft, 56)]
    [InlineData(Key.Space, 57)]
    [InlineData(Key.CapsLock, 58)]
    [InlineData(Key.F1, 59)]
    [InlineData(Key.F10, 68)]
    [InlineData(Key.NumLock, 69)]
    [InlineData(Key.ScrollLock, 70)]
    [InlineData(Key.Keypad7, 71)]
    [InlineData(Key.Keypad8, 72)]
    [InlineData(Key.Keypad9, 73)]
    [InlineData(Key.KeypadSubtract, 74)]
    [InlineData(Key.Keypad4, 75)]
    [InlineData(Key.Keypad5, 76)]
    [InlineData(Key.Keypad6, 77)]
    [InlineData(Key.KeypadAdd, 78)]
    [InlineData(Key.Keypad1, 79)]
    [InlineData(Key.Keypad2, 80)]
    [InlineData(Key.Keypad3, 81)]
    [InlineData(Key.Keypad0, 82)]
    [InlineData(Key.KeypadDecimal, 83)]
    [InlineData(Key.World2, 86)]
    [InlineData(Key.F11, 87)]
    [InlineData(Key.F12, 88)]
    [InlineData(Key.F13, 100)]
    [InlineData(Key.F15, 102)]
    [InlineData(Key.KeypadEqual, 141)]
    [InlineData(Key.KeypadEnter, 156)]
    [InlineData(Key.ControlRight, 157)]
    [InlineData(Key.KeypadDivide, 181)]
    [InlineData(Key.PrintScreen, 183)]
    [InlineData(Key.AltRight, 184)]
    [InlineData(Key.Pause, 197)]
    [InlineData(Key.Home, 199)]
    [InlineData(Key.Up, 200)]
    [InlineData(Key.PageUp, 201)]
    [InlineData(Key.Left, 203)]
    [InlineData(Key.Right, 205)]
    [InlineData(Key.End, 207)]
    [InlineData(Key.Down, 208)]
    [InlineData(Key.PageDown, 209)]
    [InlineData(Key.Insert, 210)]
    [InlineData(Key.Delete, 211)]
    [InlineData(Key.SuperLeft, 219)]
    [InlineData(Key.SuperRight, 220)]
    [InlineData(Key.Menu, 221)]
    [InlineData(Key.Unknown, 0)]
    [InlineData(Key.F20, 0)]
    public void Each_key_has_its_scancode(Key key, int scancode) => Assert.Equal(scancode, BlitzInput.ScancodeOf(key));

    [Theory]
    [InlineData(1, Key.Escape)]
    [InlineData(28, Key.Enter)]
    [InlineData(208, Key.Down)]
    [InlineData(0, Key.Unknown)]
    [InlineData(84, Key.Unknown)]    // a scancode no engine key has
    [InlineData(300, Key.Unknown)]
    [InlineData(-1, Key.Unknown)]
    public void KeyOf_is_the_reverse_of_ScancodeOf(int scancode, Key key) => Assert.Equal(key, BlitzInput.KeyOf(scancode));

    [Fact]
    public void Every_letter_and_digit_has_a_distinct_scancode()
    {
        var codes = Enumerable.Range('A', 26).Select(c => BlitzInput.ScancodeOf((Key)c))
            .Concat(Enumerable.Range('0', 10).Select(c => BlitzInput.ScancodeOf((Key)c))).ToList();
        Assert.DoesNotContain(0, codes);
        Assert.Equal(codes.Count, codes.Distinct().Count());
    }

    [Theory]
    [InlineData(210, false, false, 3)]    // Insert
    [InlineData(211, false, false, 4)]    // Delete
    [InlineData(199, false, false, 1)]    // Home
    [InlineData(207, false, false, 2)]    // End
    [InlineData(201, false, false, 5)]    // PageUp
    [InlineData(209, false, false, 6)]    // PageDown
    [InlineData(200, false, false, 28)]   // Up
    [InlineData(208, false, false, 29)]   // Down
    [InlineData(205, false, false, 30)]   // Right
    [InlineData(203, false, false, 31)]   // Left
    [InlineData(28, false, false, 13)]    // Enter
    [InlineData(156, false, false, 13)]   // keypad Enter (scan & 0x7F = Enter)
    [InlineData(14, false, false, 8)]     // Backspace
    [InlineData(15, false, false, 9)]     // Tab
    [InlineData(1, false, false, 27)]     // Esc
    [InlineData(57, false, false, 32)]    // Space
    [InlineData(30, false, false, 97)]    // a
    [InlineData(30, true, false, 65)]     // A
    [InlineData(2, false, false, 49)]     // 1
    [InlineData(2, true, false, 33)]      // !
    [InlineData(11, true, false, 41)]     // )
    [InlineData(12, true, false, 95)]     // _
    [InlineData(39, true, false, 58)]     // :
    [InlineData(40, true, false, 34)]     // "
    [InlineData(41, false, false, 96)]    // `
    [InlineData(43, true, false, 124)]    // |
    [InlineData(53, true, false, 63)]     // ?
    [InlineData(55, false, false, 42)]    // keypad *
    [InlineData(181, false, false, 47)]   // keypad /
    [InlineData(79, false, false, 49)]    // keypad 1
    [InlineData(83, false, false, 46)]    // keypad .
    [InlineData(30, false, true, 1)]      // Ctrl+A
    [InlineData(44, true, true, 26)]      // Ctrl+Shift+Z
    [InlineData(2, false, true, 0)]       // Ctrl+1
    [InlineData(59, false, false, 0)]     // F1
    [InlineData(42, false, false, 0)]     // LShift
    [InlineData(29, false, false, 0)]     // LCtrl
    [InlineData(0, false, false, 0)]
    public void Keys_without_a_typed_character_take_the_US_layout(int scancode, bool shift, bool ctrl, int ascii) =>
        Assert.Equal(ascii, BlitzInput.UsAscii(scancode, shift, ctrl));

    [Fact]
    public void KeyDown_follows_down_and_up_events()
    {
        var input = new BlitzInput();
        Assert.False(input.IsKeyDown(Space));
        input.KeyDown(Space);
        Assert.True(input.IsKeyDown(Space));
        input.KeyUp(Space);
        Assert.False(input.IsKeyDown(Space));
    }

    [Fact]
    public void KeyHit_counts_presses_since_it_was_last_asked()
    {
        var input = new BlitzInput();
        input.KeyDown(Space); input.KeyUp(Space);
        input.KeyDown(Space); input.KeyUp(Space);
        Assert.Equal(2, input.KeyHit(Space));
        Assert.Equal(0, input.KeyHit(Space));
        input.KeyDown(Space);
        Assert.Equal(1, input.KeyHit(Space));
    }

    [Fact]
    public void Scancodes_outside_0_to_255_read_as_nothing()
    {
        var input = new BlitzInput();
        input.KeyDown(300);
        Assert.False(input.IsKeyDown(300));
        Assert.False(input.IsKeyDown(-1));
        Assert.Equal(0, input.KeyHit(-5));
        Assert.Equal(0, input.KeyHit(256));
        Assert.Equal(0, input.GetKey());
    }

    [Fact]
    public void GetKey_returns_queued_presses_in_order_with_their_ascii()
    {
        var input = new BlitzInput();
        input.KeyDown(A); input.KeyUp(A);
        input.KeyDown(LShift); input.KeyDown(A); input.KeyUp(A); input.KeyUp(LShift);
        input.KeyDown(200);
        Assert.Equal(97, input.GetKey());
        Assert.Equal(0, input.GetKey());      // LShift: no ASCII, consumed anyway
        Assert.Equal(65, input.GetKey());     // Shift was down when A went down
        Assert.Equal(28, input.GetKey());     // Up
        Assert.Equal(0, input.GetKey());
        Assert.False(input.HasKey);
    }

    [Fact]
    public void Right_shift_and_right_control_count_too()
    {
        var input = new BlitzInput();
        input.KeyDown(RShift); input.KeyDown(A);
        input.KeyUp(RShift); input.KeyDown(157); input.KeyDown(Q);
        Assert.Equal(0, input.GetKey());      // RShift
        Assert.Equal(65, input.GetKey());
        Assert.Equal(0, input.GetKey());      // RCtrl
        Assert.Equal(17, input.GetKey());     // Ctrl+Q
    }

    // Typed characters are matched to the batch's waiting presses right-aligned at EndOfEvents (one batch = the events of
    // one window pump). The cases below are the orders Windows produces: each key's WM_CHAR is posted after its press is
    // handled, possibly after its release and later presses; dead keys and Alt+key type nothing; auto-repeat types
    // characters but raises no new press.

    const int E = 18, X = 45, B = 48, Apostrophe = 40, LAlt = 56, Up = 200, Down = 208;

    [Fact]
    public void A_typed_character_replaces_the_US_layout()
    {
        var input = new BlitzInput();
        input.KeyDown(Q); input.Typed('a'); input.EndOfEvents();         // AZERTY: the key at Q types "a"
        input.KeyDown(Q); input.Typed('\u0101'); input.EndOfEvents();    // above 255: ascii 0
        input.KeyDown(A); input.Typed('\u00e9'); input.EndOfEvents();    // é
        input.KeyDown(A); input.EndOfEvents();                           // no character at all in the batch: US layout
        Assert.Equal(97, input.GetKey());
        Assert.Equal(0, input.GetKey());
        Assert.Equal(0xE9, input.GetKey());
        Assert.Equal(97, input.GetKey());
    }

    [Fact]
    public void Three_quick_taps_queued_whole_get_their_own_characters()
    {
        var input = new BlitzInput();
        input.KeyDown(Q); input.KeyUp(Q); input.KeyDown(A); input.KeyUp(A); input.KeyDown(E); input.KeyUp(E);
        input.Typed('a'); input.Typed('q'); input.Typed('e');   // AZERTY a, q; then e
        input.EndOfEvents();
        Assert.Equal('a', input.GetKey());
        Assert.Equal('q', input.GetKey());
        Assert.Equal('e', input.GetKey());
    }

    [Theory]
    [InlineData(true)]    // the dead key released before the letter is pressed
    [InlineData(false)]   // the letter pressed while the dead key is still down
    public void A_dead_key_then_a_letter_gives_the_composed_character_to_the_letter(bool deadKeyUpFirst)
    {
        var input = new BlitzInput();
        input.KeyDown(Apostrophe);                       // Spanish layout: the dead acute accent
        if (deadKeyUpFirst) input.KeyUp(Apostrophe);
        input.KeyDown(E);
        if (!deadKeyUpFirst) input.KeyUp(Apostrophe);
        input.KeyUp(E);
        input.Typed('\u00e9');
        input.EndOfEvents();
        Assert.Equal(0, input.GetKey());                 // the dead key typed nothing
        Assert.Equal(0xE9, input.GetKey());
    }

    [Fact]
    public void A_dead_key_alone_in_its_batch_takes_the_US_layout_and_the_composed_character_goes_to_the_letter()
    {
        var input = new BlitzInput();
        input.KeyDown(Apostrophe); input.KeyUp(Apostrophe); input.EndOfEvents();   // no character came at all
        input.KeyDown(E); input.Typed('\u00e9'); input.EndOfEvents();
        Assert.Equal('\'', input.GetKey());
        Assert.Equal(0xE9, input.GetKey());
    }

    [Fact]
    public void A_held_key_repeating_while_another_is_pressed_gives_each_its_own_character()
    {
        var input = new BlitzInput();
        input.KeyDown(A); input.Typed('a'); input.EndOfEvents();
        input.Typed('a'); input.Typed('a'); input.EndOfEvents();          // auto-repeat: characters, no press
        input.Typed('a'); input.KeyDown(B); input.Typed('a'); input.Typed('b'); input.EndOfEvents();
        Assert.Equal('a', input.GetKey());
        Assert.Equal('b', input.GetKey());
        Assert.Equal(0, input.GetKey());
        Assert.Equal(1, input.KeyHit(A));                                  // repeats are not hits
    }

    [Fact]
    public void Alt_with_a_key_types_nothing_and_does_not_take_the_next_key_s_character()
    {
        var input = new BlitzInput();
        input.KeyDown(LAlt); input.KeyDown(X); input.KeyUp(X); input.KeyUp(LAlt);
        input.KeyDown(Q); input.Typed('q');
        input.EndOfEvents();
        Assert.Equal(0, input.GetKey());     // LAlt
        Assert.Equal(0, input.GetKey());     // Alt+X
        Assert.Equal('q', input.GetKey());
    }

    [Fact]
    public void A_printable_key_between_two_arrows_gets_its_character()
    {
        var input = new BlitzInput();
        input.KeyDown(Up); input.KeyDown(Q); input.KeyDown(Down); input.Typed('a');
        input.EndOfEvents();
        Assert.Equal(28, input.GetKey());
        Assert.Equal('a', input.GetKey());
        Assert.Equal(29, input.GetKey());
    }

    [Fact]
    public void A_character_arriving_a_batch_late_does_not_go_to_a_later_key()
    {
        var input = new BlitzInput();
        input.KeyDown(Q); input.EndOfEvents();                    // its character has not come yet: US layout
        input.Typed('a'); input.KeyDown(B); input.Typed('b'); input.EndOfEvents();
        Assert.Equal('q', input.GetKey());
        Assert.Equal('b', input.GetKey());
        Assert.False(input.HasKey);
    }

    [Theory]
    [InlineData(1, 27)]      // Esc
    [InlineData(28, 13)]     // Enter
    [InlineData(15, 9)]      // Tab
    [InlineData(14, 8)]      // Backspace
    public void The_fixed_codes_win_over_typed_characters(int scancode, int ascii)
    {
        var input = new BlitzInput();
        input.KeyDown(scancode); input.Typed('x');
        input.EndOfEvents();
        Assert.Equal(ascii, input.GetKey());
        Assert.False(input.HasKey);
    }

    [Fact]
    public void Ctrl_with_a_printable_key_does_not_wait_for_a_character_but_AltGr_does()
    {
        const int C = 46, RAlt = 184;
        var input = new BlitzInput();
        input.KeyDown(LCtrl); input.KeyDown(C); input.KeyUp(LCtrl);
        input.KeyDown(X); input.Typed('x');                       // the x is not Ctrl+C's
        input.KeyDown(LCtrl); input.KeyDown(RAlt); input.KeyDown(Q); input.Typed('@');
        input.EndOfEvents();
        Assert.Equal(0, input.GetKey());     // LCtrl
        Assert.Equal(3, input.GetKey());     // Ctrl+C
        Assert.Equal('x', input.GetKey());
        input.GetKey(); input.GetKey();      // LCtrl, RAlt
        Assert.Equal('@', input.GetKey());
    }

    [Fact]
    public void A_press_already_taken_by_GetKey_gets_no_character()
    {
        var input = new BlitzInput();
        input.KeyDown(A);
        Assert.Equal('a', input.GetKey());   // taken before the batch ended: US layout
        input.KeyDown(Q); input.Typed('z');
        input.EndOfEvents();
        Assert.Equal('z', input.GetKey());
    }
    [Fact]
    public void A_given_ascii_is_used_as_is()
    {
        var input = new BlitzInput();
        input.KeyDown(A, 66);
        Assert.Equal(66, input.GetKey());
    }

    [Fact]
    public void The_queue_holds_32_presses_and_drops_the_rest_but_still_counts_hits()
    {
        var input = new BlitzInput();
        for (var i = 0; i < 40; i++) { input.KeyDown(A); input.KeyUp(A); }
        Assert.Equal(40, input.KeyHit(A));
        var n = 0;
        while (input.HasKey) { input.GetKey(); n++; }
        Assert.Equal(32, n);
    }

    [Fact]
    public void A_character_for_a_dropped_press_is_ignored()
    {
        var input = new BlitzInput();
        for (var i = 0; i < 32; i++) input.KeyDown(Esc);
        input.KeyDown(A); input.Typed('q');
        for (var i = 0; i < 32; i++) Assert.Equal(27, input.GetKey());
        Assert.Equal(0, input.GetKey());
    }

    [Fact]
    public void FlushKeys_clears_hits_and_queue_but_not_the_down_state()
    {
        var input = new BlitzInput();
        input.KeyDown(Space);
        input.FlushKeys();
        Assert.True(input.IsKeyDown(Space));
        Assert.Equal(0, input.KeyHit(Space));
        Assert.Equal(0, input.GetKey());
    }

    [Fact]
    public void Mouse_buttons_have_down_state_hits_and_a_queue()
    {
        var input = new BlitzInput();
        input.ButtonDown(1); input.ButtonUp(1);
        input.ButtonDown(2);
        input.ButtonDown(3); input.ButtonUp(3);
        input.ButtonDown(1);
        Assert.True(input.IsButtonDown(2));
        Assert.True(input.IsButtonDown(1));
        Assert.False(input.IsButtonDown(3));
        Assert.Equal(2, input.MouseHit(1));
        Assert.Equal(0, input.MouseHit(1));
        Assert.Equal(1, input.GetMouse());
        Assert.Equal(2, input.GetMouse());
        Assert.Equal(3, input.GetMouse());
        Assert.Equal(1, input.GetMouse());
        Assert.Equal(0, input.GetMouse());
    }

    [Fact]
    public void Buttons_outside_1_to_3_read_as_nothing()
    {
        var input = new BlitzInput();
        input.ButtonDown(4); input.ButtonDown(0);
        Assert.False(input.IsButtonDown(4));
        Assert.False(input.IsButtonDown(0));
        Assert.Equal(0, input.MouseHit(4));
        Assert.Equal(0, input.GetMouse());
    }

    [Fact]
    public void FlushMouse_clears_hits_and_queue_but_not_the_down_state()
    {
        var input = new BlitzInput();
        input.ButtonDown(1);
        input.FlushMouse();
        Assert.True(input.IsButtonDown(1));
        Assert.Equal(0, input.MouseHit(1));
        Assert.Equal(0, input.GetMouse());
    }

    [Fact]
    public void Mouse_position_is_clamped_to_the_surface()
    {
        var input = new BlitzInput();
        Assert.Equal((0, 0), (input.MouseX, input.MouseY));
        input.MoveTo(50, 60, 400, 300);
        Assert.Equal((50, 60), (input.MouseX, input.MouseY));
        input.MoveTo(-5, 900, 400, 300);
        Assert.Equal((0, 299), (input.MouseX, input.MouseY));
        input.MoveTo(400, -1, 400, 300);
        Assert.Equal((399, 0), (input.MouseX, input.MouseY));
    }

    [Fact]
    public void MouseZ_counts_whole_wheel_notches()
    {
        var input = new BlitzInput();
        input.Wheel(120); input.Wheel(120); input.Wheel(60);
        Assert.Equal(2, input.MouseZ);
        input.Wheel(-480);
        Assert.Equal(-1, input.MouseZ);      // -180/120 truncates toward zero
    }

    [Fact]
    public void Mouse_speeds_are_the_position_minus_the_last_value_that_call_read()
    {
        var input = new BlitzInput();
        input.MoveTo(10, 20, 400, 300);
        Assert.Equal(10, input.MouseXSpeed());   // the first call: the absolute position
        Assert.Equal(20, input.MouseYSpeed());
        Assert.Equal(0, input.MouseXSpeed());
        input.MoveTo(15, 12, 400, 300);
        input.MoveTo(17, 12, 400, 300);
        Assert.Equal(7, input.MouseXSpeed());
        Assert.Equal(-8, input.MouseYSpeed());
        input.Wheel(240);
        Assert.Equal(2, input.MouseZSpeed());
        Assert.Equal(0, input.MouseZSpeed());
    }

    [Fact]
    public void MoveMouse_sets_the_position_and_the_speed_reference_without_clamping()
    {
        var input = new BlitzInput();
        input.MoveTo(100, 100, 400, 300);
        input.MoveMouse(200, 500);
        Assert.Equal((200, 500), (input.MouseX, input.MouseY));
        Assert.Equal(0, input.MouseXSpeed());
        Assert.Equal(0, input.MouseYSpeed());
        input.MoveTo(210, 290, 400, 300);
        Assert.Equal(10, input.MouseXSpeed());
        Assert.Equal(-210, input.MouseYSpeed());
    }
}

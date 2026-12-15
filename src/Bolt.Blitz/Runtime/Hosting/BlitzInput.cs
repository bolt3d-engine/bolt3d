namespace Bolt.Blitz;

/// <summary>Blitz3D's keyboard and mouse model, fed with events by a host (no window here). Keys are DirectInput
/// scancodes (the manual's ScanCodes page), mouse buttons are 1 left, 2 right, 3 middle.
///
/// Like gxDevice (gxdevice.cpp): a down state per key, a hit counter per key bumped by every press (KeyHit reads and
/// clears it), and a queue of the last 32 presses for GetKey (presses beyond 32 are dropped from the queue but still
/// counted). The same for the three mouse buttons. A queued key carries its ASCII code: the fixed codes of
/// gxinput.cpp toAscii for the editing and arrow keys, else the character the keyboard typed for it
/// (<see cref="Typed"/>), else the US layout with the Shift and Ctrl state at the press (<see cref="UsAscii"/>).
///
/// The mouse position is in surface pixels, clamped to the surface when it moves (gxruntime.cpp WM_MOUSEMOVE); the wheel
/// accumulates in Windows units of 120 a notch; the speeds follow bbinput.cpp (position minus the value the same speed
/// call last returned).</summary>
internal sealed class BlitzInput
{
    const int QueueSize = 32;     // gxinput.cpp QUE_SIZE
    const int Pending = -1;       // a printable key still waiting for its typed character
    const int WheelUnit = 120;    // WHEEL_DELTA

    static readonly int[] KeyScancodes = BuildScancodes();
    static readonly string Unshifted = BuildLayout(shifted: false), Shifted = BuildLayout(shifted: true);

    readonly Device keys = new(256), buttons = new(4);
    readonly List<int> waiting = new();    // this batch's queued presses of printable keys waiting for a character, in order
    readonly List<char> typed = new();     // this batch's typed characters, in order
    int mouseX, mouseY, wheel;    // axis states
    int speedX, speedY, speedZ;   // bbinput.cpp mouse_x, mouse_y, mouse_z

    // ----- keyboard events -----

    /// <summary>A key went down. <paramref name="ascii"/> is its ASCII code when the caller knows it, or -1 to work it out
    /// (from a <see cref="Typed"/> character that follows, else the US layout). A printable key pressed with Ctrl and
    /// without Alt types no character on Windows, so it takes the US layout (a control code) at once; with Ctrl and Alt
    /// (AltGr) it waits for its character.</summary>
    public void KeyDown(int scancode, int ascii = Pending)
    {
        if (!IsScancode(scancode))
            return;
        if (ascii < 0)
        {
            var waits = FixedAscii(scancode) is null && IsPrintable(scancode) && (!CtrlDown || AltDown);
            ascii = waits ? -1 - Modifiers() : UsAscii(scancode, ShiftDown, CtrlDown);   // -1..-4: the modifiers for the fallback
        }
        var index = keys.Down(scancode, ascii);
        if (index >= 0 && ascii < 0)
            waiting.Add(index);
    }

    public void KeyUp(int scancode)
    {
        if (IsScancode(scancode))
            keys.Up(scancode);
    }

    /// <summary>The keyboard typed a character. It is matched to a press at <see cref="EndOfEvents"/>.</summary>
    public void Typed(char c) => typed.Add(c);

    /// <summary>The end of a batch of events: the batch's characters go to its waiting presses right-aligned (the last
    /// character to the last press, the one before to the one before...). Windows posts each key's character after the
    /// key's press, possibly after its release and later presses, but in press order; extra characters at the front are
    /// auto-repeats of a key pressed earlier, and presses left without one typed none (a dead key, Alt+key), so they
    /// read 0. Only when no character at all came in the batch do the waiting presses take the US layout (keys injected
    /// without a character, or a platform that reports none). Characters above 255 give 0.</summary>
    public void EndOfEvents()
    {
        waiting.RemoveAll(index => index < keys.Taken);   // GetKey took them already (with the US layout)
        if (typed.Count > 0)
        {
            int p = waiting.Count - 1, c = typed.Count - 1;
            for (; p >= 0 && c >= 0; p--, c--)
                keys.SetQueued(waiting[p], typed[c] <= 255 ? typed[c] : 0);
            for (; p >= 0; p--)
                keys.SetQueued(waiting[p], 0);
        }
        waiting.Clear();
        typed.Clear();
        keys.ResolveQueued(Resolve);
    }

    // ----- keyboard queries -----

    public bool IsKeyDown(int scancode) => IsScancode(scancode) && keys.IsDown(scancode);
    public int KeyHit(int scancode) => IsScancode(scancode) ? keys.Hit(scancode) : 0;
    public bool HasKey => keys.HasQueued;

    /// <summary>The ASCII code of the next queued press, or 0 when none is queued or it has none (it is consumed).</summary>
    public int GetKey()
    {
        if (!keys.TryDequeue(out var scancode, out var ascii))
            return 0;
        return ascii < 0 ? Resolve(scancode, ascii) : ascii;
    }

    public void FlushKeys()
    {
        keys.Flush();
        waiting.Clear();
        typed.Clear();
    }

    // ----- mouse -----

    public void ButtonDown(int button)
    {
        if (IsButton(button))
            buttons.Down(button, button);
    }

    public void ButtonUp(int button)
    {
        if (IsButton(button))
            buttons.Up(button);
    }

    /// <summary>The mouse moved to (<paramref name="x"/>, <paramref name="y"/>) surface pixels, clamped to a
    /// <paramref name="width"/> x <paramref name="height"/> surface.</summary>
    public void MoveTo(int x, int y, int width, int height)
    {
        mouseX = Math.Clamp(x, 0, Math.Max(0, width - 1));
        mouseY = Math.Clamp(y, 0, Math.Max(0, height - 1));
    }

    /// <summary>The wheel turned by <paramref name="units"/> (120 a notch, positive away from the user).</summary>
    public void Wheel(int units) => wheel += units;

    public bool IsButtonDown(int button) => IsButton(button) && buttons.IsDown(button);
    public int MouseHit(int button) => IsButton(button) ? buttons.Hit(button) : 0;
    public int GetMouse() => buttons.TryDequeue(out var button, out _) ? button : 0;
    public void FlushMouse() => buttons.Flush();

    public int MouseX => mouseX;
    public int MouseY => mouseY;
    public int MouseZ => wheel / WheelUnit;

    public int MouseXSpeed() => Speed(MouseX, ref speedX);
    public int MouseYSpeed() => Speed(MouseY, ref speedY);
    public int MouseZSpeed() => Speed(MouseZ, ref speedZ);

    static int Speed(int now, ref int last)
    {
        var d = now - last;
        last += d;
        return d;
    }

    /// <summary>MoveMouse: the position and the speeds' reference, unclamped (bbMoveMouse, gxInput::moveMouse).</summary>
    public void MoveMouse(int x, int y)
    {
        mouseX = speedX = x;
        mouseY = speedY = y;
    }

    // ----- tables -----

    static bool IsScancode(int scancode) => scancode is >= 0 and <= 255;
    static bool IsButton(int button) => button is >= 1 and <= 3;

    bool ShiftDown => keys.IsDown(42) || keys.IsDown(54);
    bool CtrlDown => keys.IsDown(29) || keys.IsDown(157);
    bool AltDown => keys.IsDown(56) || keys.IsDown(184);
    int Modifiers() => (ShiftDown ? 1 : 0) | (CtrlDown ? 2 : 0);

    static int Resolve(int scancode, int pending)
    {
        var modifiers = -1 - pending;
        return UsAscii(scancode, (modifiers & 1) != 0, (modifiers & 2) != 0);
    }

    /// <summary>The DirectInput scancode of an engine key, or 0 for a key Blitz has none for.</summary>
    public static int ScancodeOf(Key key) => (uint)key < (uint)KeyScancodes.Length ? KeyScancodes[(int)key] : 0;

    /// <summary>The engine key of a DirectInput scancode (the reverse of <see cref="ScancodeOf"/>), or
    /// <see cref="Key.Unknown"/> for a scancode no engine key has.</summary>
    public static Key KeyOf(int scancode) =>
        (uint)scancode < (uint)ScancodeKeys.Length ? ScancodeKeys[scancode] : Key.Unknown;

    static readonly Key[] ScancodeKeys = BuildScancodeKeys();

    static Key[] BuildScancodeKeys()
    {
        var keys = new Key[256];
        Array.Fill(keys, Key.Unknown);
        for (var k = KeyScancodes.Length - 1; k >= 0; k--)   // backwards: the first key of a shared scancode wins
            if (KeyScancodes[k] is > 0 and < 256)
                keys[KeyScancodes[k]] = (Key)k;
        return keys;
    }

    /// <summary>The key that types <paramref name="c"/> on the US layout, and whether Shift is needed; 0 when none does.</summary>
    internal static (int Scancode, bool Shift) ScancodeTyping(char c)
    {
        for (var s = 1; s < 128; s++)
            if (FixedAscii(s) is null && Unshifted[s] == c) return (s, false);
        for (var s = 1; s < 128; s++)
            if (FixedAscii(s) is null && Shifted[s] == c) return (s, true);
        return (0, false);
    }

    /// <summary>gxinput.cpp toAscii's fixed codes: the editing and arrow keys, whatever the layout.</summary>
    static int? FixedAscii(int scancode) => scancode switch
    {
        210 => 3, 211 => 4, 199 => 1, 207 => 2, 201 => 5, 209 => 6,   // Insert Delete Home End PageUp PageDown
        200 => 28, 208 => 29, 205 => 30, 203 => 31,                    // Up Down Right Left
        _ => null,
    };

    /// <summary>Whether the key types a character on the US layout (its ASCII depends on the keyboard layout).</summary>
    internal static bool IsPrintable(int scancode) => FixedAscii(scancode) is null && Unshifted[scancode & 0x7F] >= ' ';

    /// <summary>toAscii with a US layout: the fixed codes, then the key's character with Shift, Ctrl+letter as 1..26,
    /// Enter 13, Backspace 8, Tab 9, Esc 27; 0 for keys with no character. Like toAscii it looks up scancode And $7F
    /// (keypad Enter types 13, keypad / types "/").</summary>
    public static int UsAscii(int scancode, bool shift, bool ctrl)
    {
        if (!IsScancode(scancode))
            return 0;
        if (FixedAscii(scancode) is { } fixedCode)
            return fixedCode;
        var c = (shift ? Shifted : Unshifted)[scancode & 0x7F];
        if (!ctrl || c < ' ')
            return c;
        var letter = char.ToUpperInvariant(c);
        return letter switch
        {
            >= 'A' and <= 'Z' => letter - 'A' + 1,
            '[' or '{' => 27,
            '\\' or '|' => 28,
            ']' or '}' => 29,
            ' ' => 32,
            _ => 0,
        };
    }

    static int[] BuildScancodes()
    {
        var map = new int[(int)Key.Menu + 1];
        void Set(Key key, int scancode) => map[(int)key] = scancode;
        Set(Key.Escape, 1);
        for (var d = 1; d <= 9; d++) Set(Key.Number0 + d, 1 + d);
        Set(Key.Number0, 11); Set(Key.Minus, 12); Set(Key.Equal, 13); Set(Key.Backspace, 14); Set(Key.Tab, 15);
        var rows = new[] { ("QWERTYUIOP", 16), ("ASDFGHJKL", 30), ("ZXCVBNM", 44) };
        foreach (var (letters, first) in rows)
            for (var i = 0; i < letters.Length; i++)
                Set((Key)letters[i], first + i);
        Set(Key.LeftBracket, 26); Set(Key.RightBracket, 27); Set(Key.Enter, 28); Set(Key.ControlLeft, 29);
        Set(Key.Semicolon, 39); Set(Key.Apostrophe, 40); Set(Key.GraveAccent, 41); Set(Key.ShiftLeft, 42);
        Set(Key.BackSlash, 43); Set(Key.Comma, 51); Set(Key.Period, 52); Set(Key.Slash, 53); Set(Key.ShiftRight, 54);
        Set(Key.KeypadMultiply, 55); Set(Key.AltLeft, 56); Set(Key.Space, 57); Set(Key.CapsLock, 58);
        for (var f = 0; f < 10; f++) Set(Key.F1 + f, 59 + f);
        Set(Key.NumLock, 69); Set(Key.ScrollLock, 70);
        Set(Key.Keypad7, 71); Set(Key.Keypad8, 72); Set(Key.Keypad9, 73); Set(Key.KeypadSubtract, 74);
        Set(Key.Keypad4, 75); Set(Key.Keypad5, 76); Set(Key.Keypad6, 77); Set(Key.KeypadAdd, 78);
        Set(Key.Keypad1, 79); Set(Key.Keypad2, 80); Set(Key.Keypad3, 81); Set(Key.Keypad0, 82); Set(Key.KeypadDecimal, 83);
        Set(Key.World2, 86); Set(Key.F11, 87); Set(Key.F12, 88); Set(Key.F13, 100); Set(Key.F14, 101); Set(Key.F15, 102);
        Set(Key.KeypadEqual, 141); Set(Key.KeypadEnter, 156); Set(Key.ControlRight, 157); Set(Key.KeypadDivide, 181);
        Set(Key.PrintScreen, 183); Set(Key.AltRight, 184); Set(Key.Pause, 197);
        Set(Key.Home, 199); Set(Key.Up, 200); Set(Key.PageUp, 201); Set(Key.Left, 203); Set(Key.Right, 205);
        Set(Key.End, 207); Set(Key.Down, 208); Set(Key.PageDown, 209); Set(Key.Insert, 210); Set(Key.Delete, 211);
        Set(Key.SuperLeft, 219); Set(Key.SuperRight, 220); Set(Key.Menu, 221);
        return map;
    }

    /// <summary>The US layout by scancode 0..127: the character each key types, "\0" for none.</summary>
    static string BuildLayout(bool shifted)
    {
        var map = new char[128];
        void Row(int first, string plain, string shift)
        {
            var s = shifted ? shift : plain;
            for (var i = 0; i < s.Length; i++)
                map[first + i] = s[i];
        }
        Row(1, "\x1b" + "1234567890-=\b\t", "\x1b" + "!@#$%^&*()_+\b\t");
        Row(16, "qwertyuiop[]\r", "QWERTYUIOP{}\r");
        Row(30, "asdfghjkl;'`", "ASDFGHJKL:\"~");
        Row(43, "\\zxcvbnm,./", "|ZXCVBNM<>?");
        Row(55, "*", "*");
        Row(57, " ", " ");
        Row(71, "789-456+1230.", "789-456+1230.");
        return new string(map);
    }

    /// <summary>gxDevice: down states, hit counters and a 32-entry queue of presses, each with a value.</summary>
    sealed class Device(int size)
    {
        readonly bool[] down = new bool[size];
        readonly int[] hits = new int[size];
        readonly (int Code, int Value)[] queue = new (int, int)[QueueSize];
        int put, get;   // running counts; slots are count % QueueSize

        public bool HasQueued => get < put;

        /// <summary>How many presses were ever taken from the queue: queue indexes below this are gone.</summary>
        public int Taken => get;

        /// <summary>A press: returns its queue index (for <see cref="SetQueued"/>), or -1 when the queue was full.</summary>
        public int Down(int code, int value)
        {
            down[code] = true;
            hits[code]++;
            if (put - get >= QueueSize)
                return -1;
            queue[put % QueueSize] = (code, value);
            return put++;
        }

        public void Up(int code) => down[code] = false;
        public bool IsDown(int code) => down[code];

        public int Hit(int code)
        {
            var n = hits[code];
            hits[code] = 0;
            return n;
        }

        public bool TryDequeue(out int code, out int value)
        {
            if (get >= put)
            {
                code = value = 0;
                return false;
            }
            (code, value) = queue[get++ % QueueSize];
            return true;
        }

        public void SetQueued(int index, int value) => queue[index % QueueSize].Value = value;

        public void ResolveQueued(Func<int, int, int> resolve)
        {
            for (var i = get; i < put; i++)
            {
                ref var entry = ref queue[i % QueueSize];
                if (entry.Value < 0)
                    entry.Value = resolve(entry.Code, entry.Value);
            }
        }

        public void Flush()
        {
            Array.Clear(hits);
            put = get = 0;
        }
    }
}

using System.Runtime.InteropServices;

namespace Bolt.SmokeTests;

/// <summary>Real key messages through the platform layer: a WM_KEYDOWN posted to the window goes through GLFW's message
/// loop, which translates it (TranslateMessage) into a WM_CHAR, as a key press on the keyboard does. Windows only; posts
/// messages to the test's own window and touches no other window or the system keyboard state.</summary>
[Collection("Gpu")]
[Trait("Category", "Gpu")]
public sealed class KeyboardEventsSmokeTests(GpuFixture fixture)
{
    private const uint WmKeyDown = 0x0100, WmKeyUp = 0x0101;
    private const int VkA = 0x41, ScanA = 0x1E;

    private static void Gpu(Action test) => GpuThread.Run(test);

    [DllImport("user32.dll")]
    private static extern bool PostMessageW(nint hwnd, uint message, nint wParam, nint lParam);

    [DllImport("user32.dll")]
    private static extern short GetKeyState(int virtualKey);

    /// <summary>The character a posted key press types depends on the modifiers the user physically holds: Shift gives
    /// "A" (still a letter), Ctrl or Alt give a control character or WM_SYSCHAR, which the platform does not report.</summary>
    private static bool CtrlOrAltHeld => (GetKeyState(0x11) & 0x8000) != 0 || (GetKeyState(0x12) & 0x8000) != 0;

    [InputFact] public void A_key_press_reports_the_key_then_the_character_it_typed() => Gpu(() => {
        if (!OperatingSystem.IsWindows()) return;
        using var window = new Window(200, 150, "Key events", vsync: false);
        var seen = new List<string>();
        window.Keyboard.KeyPressed += key => seen.Add($"+{key}");
        window.Keyboard.KeyReleased += key => seen.Add($"-{key}");
        window.Keyboard.CharTyped += c => seen.Add(char.IsLetter(c) ? "char" : $"char {(int)c}");
        nint hwnd = window.Win32Handle;
        Assert.NotEqual(0, hwnd);
        Assert.True(PostMessageW(hwnd, WmKeyDown, VkA, Down));
        window.PumpEvents();
        Assert.True(PostMessageW(hwnd, WmKeyUp, VkA, Up));
        window.PumpEvents();
        Assert.Equal(CtrlOrAltHeld ? ["+A", "-A"] : ["+A", "char", "-A"], seen);
        fixture.Window.BeginFrame().Dispose();
    });

    /// <summary>When the key's release is already queued as the press is handled (a quick tap while the application was
    /// busy), the character comes after the release: the translated WM_CHAR joins the end of the queue.</summary>
    [InputFact] public void A_tap_queued_whole_reports_the_character_after_the_release() => Gpu(() => {
        if (!OperatingSystem.IsWindows()) return;
        using var window = new Window(200, 150, "Key events", vsync: false);
        var seen = new List<string>();
        window.Keyboard.KeyPressed += key => seen.Add($"+{key}");
        window.Keyboard.KeyReleased += key => seen.Add($"-{key}");
        window.Keyboard.CharTyped += c => seen.Add(char.IsLetter(c) ? "char" : $"char {(int)c}");
        Assert.True(PostMessageW(window.Win32Handle, WmKeyDown, VkA, Down));
        Assert.True(PostMessageW(window.Win32Handle, WmKeyUp, VkA, Up));
        window.PumpEvents();
        Assert.Equal(CtrlOrAltHeld ? ["+A", "-A"] : ["+A", "-A", "char"], seen);
        fixture.Window.BeginFrame().Dispose();
    });

    private static nint Down => 1 | (ScanA << 16);
    private static nint Up => unchecked((nint)(1 | (ScanA << 16) | (3u << 30)));
}

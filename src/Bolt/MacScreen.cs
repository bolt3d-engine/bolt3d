using System.Runtime.InteropServices;

namespace Bolt;

/// <summary>What a window that covers a Mac's screen needs from AppKit and GLFW does not offer: being in front of the menu bar
/// and the Dock, and knowing how much of the screen's top the camera housing covers. Main thread only.</summary>
internal static class MacScreen
{
    private const string ObjC = "/usr/lib/libobjc.A.dylib";

    // NSWindowLevel: ordinary windows, and one above the menu bar (NSMainMenuWindowLevel + 1), which is above the Dock too.
    private const nint NormalLevel = 0, AboveMenuBar = 25;

    [StructLayout(LayoutKind.Sequential)]
    private struct EdgeInsets { public double Top, Left, Bottom, Right; }

    [DllImport(ObjC)] private static extern nint sel_registerName(string name);
    [DllImport(ObjC, EntryPoint = "objc_msgSend")] private static extern nint Send(nint receiver, nint selector);
    [DllImport(ObjC, EntryPoint = "objc_msgSend")] private static extern void SendLevel(nint receiver, nint selector, nint value);
    [DllImport(ObjC, EntryPoint = "objc_msgSend")] private static extern byte SendAsks(nint receiver, nint selector, nint asked);
    [DllImport(ObjC, EntryPoint = "objc_msgSend")] private static extern EdgeInsets SendInsets(nint receiver, nint selector);

    /// <summary>Puts the window in front of the menu bar and the Dock, or back among the other windows.</summary>
    public static void SetInFront(nint nsWindow, bool inFront) =>
        SendLevel(nsWindow, sel_registerName("setLevel:"), inFront ? AboveMenuBar : NormalLevel);

    /// <summary>The height, in screen units, the camera housing takes from the top of the window's screen; 0 without one.
    /// Only Macs with Apple silicon have one, and only there does a call return these insets in registers.</summary>
    public static double CameraHousing(nint nsWindow)
    {
        if (RuntimeInformation.ProcessArchitecture != Architecture.Arm64) return 0;
        nint screen = Send(nsWindow, sel_registerName("screen")), insets = sel_registerName("safeAreaInsets");
        if (screen == 0 || SendAsks(screen, sel_registerName("respondsToSelector:"), insets) == 0) return 0;   // before macOS 12
        return SendInsets(screen, insets).Top;
    }
}

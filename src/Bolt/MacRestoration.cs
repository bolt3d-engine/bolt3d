using System.Runtime.InteropServices;

namespace Bolt;

/// <summary>Turns off AppKit's window restoration for an app bundle (an exported game), before GLFW starts AppKit. A
/// game makes its own windows, so there is nothing to restore; and with restoration on, after the app quits unexpectedly
/// AppKit can stop the next launch inside glfwInit on the alert "quit unexpectedly while reopening windows" until
/// somebody answers it: an unattended run waits for ever, with no window and no output. Main thread only.</summary>
internal static class MacRestoration
{
    private const string ObjC = "/usr/lib/libobjc.A.dylib";

    /// <summary>The user default AppKit reads at launch: YES ignores the windows' saved state and keeps new state in a
    /// temporary folder. AppKit says so once on standard error ("ApplePersistenceIgnoreState: Existing state will not be
    /// touched...").</summary>
    internal const string IgnoreStateKey = "ApplePersistenceIgnoreState";

    [DllImport(ObjC)] private static extern nint objc_getClass(string name);
    [DllImport(ObjC)] private static extern nint sel_registerName(string name);
    [DllImport(ObjC)] private static extern nint objc_autoreleasePoolPush();
    [DllImport(ObjC)] private static extern void objc_autoreleasePoolPop(nint pool);
    [DllImport(ObjC, EntryPoint = "objc_msgSend")] private static extern nint Send(nint receiver, nint selector);
    [DllImport(ObjC, EntryPoint = "objc_msgSend")] private static extern nint SendText(nint receiver, nint selector, string utf8);
    [DllImport(ObjC, EntryPoint = "objc_msgSend")] private static extern nint SendBool(nint receiver, nint selector, byte value);
    [DllImport(ObjC, EntryPoint = "objc_msgSend")] private static extern nint SendTwo(nint receiver, nint selector, nint first, nint second);
    [DllImport(ObjC, EntryPoint = "objc_msgSend")] private static extern void SendOne(nint receiver, nint selector, nint argument);

    private static bool s_done;

    /// <summary>In an app bundle (one with a bundle id: AppKit keeps saved state only for those), registers
    /// <see cref="IgnoreStateKey"/> = YES among the defaults' registered values: for this process only, written nowhere,
    /// and overruled by a value the player sets with <c>defaults write</c>. Does nothing off macOS or outside a bundle
    /// (<c>bolt run</c>), and never throws: at worst the launch is as before.</summary>
    public static void TurnOff()
    {
        if (s_done || !OperatingSystem.IsMacOS()) return;
        s_done = true;
        try
        {
            var pool = objc_autoreleasePoolPush();
            try
            {
                var bundle = Send(objc_getClass("NSBundle"), sel_registerName("mainBundle"));
                if (bundle == 0 || Send(bundle, sel_registerName("bundleIdentifier")) == 0) return;
                var defaults = Send(objc_getClass("NSUserDefaults"), sel_registerName("standardUserDefaults"));
                var key = SendText(objc_getClass("NSString"), sel_registerName("stringWithUTF8String:"), IgnoreStateKey);
                var yes = SendBool(objc_getClass("NSNumber"), sel_registerName("numberWithBool:"), 1);
                if (defaults == 0 || key == 0 || yes == 0) return;
                var values = SendTwo(objc_getClass("NSDictionary"), sel_registerName("dictionaryWithObject:forKey:"), yes, key);
                if (values != 0) SendOne(defaults, sel_registerName("registerDefaults:"), values);
            }
            finally
            {
                objc_autoreleasePoolPop(pool);
            }
        }
        catch (Exception e) when (e is DllNotFoundException or EntryPointNotFoundException)
        {
        }
    }
}

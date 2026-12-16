using System.Runtime.InteropServices;
using Xunit.Abstractions;

namespace Bolt.Blitz.SmokeTests;

/// <summary>The window of <c>Graphics w,h</c> is the program's size in logical pixels: on a scaled desktop its
/// framebuffer has w x h times the scale, and on macOS (whose screen units are points) the window is w x h points.</summary>
[Collection(WindowCollection.Name)]
[Trait("Category", "Gpu")]
public sealed class WindowSizeTests(ITestOutputHelper output)
{
    [Fact] public void A_window_is_the_programs_size_in_logical_pixels()
    {
        var (_, printed) = GraphicsRun.Run("""
            Graphics 400,300,0,2
            Print ProbeSizes()
            Flip : Flip
            Print ProbeSizes()
            Graphics 640,360,0,2
            Flip
            Print ProbeSizes()
            """, null, typeof(WindowSizeProbe));
        output.WriteLine(printed);
        var lines = printed.TrimEnd('\n').Split('\n');
        Assert.Equal(3, lines.Length);
        foreach (var (line, (width, height)) in lines.Zip(new[] { (400, 300), (400, 300), (640, 360) }))
        {
            var sizes = WindowSizeProbe.Parse(line);
            // The framebuffer: the program's size times the desktop's scale.
            Assert.True(sizes.Framebuffer == (Round(width * sizes.Scale), Round(height * sizes.Scale)), line);
            if (OperatingSystem.IsMacOS())
            {
                // Screen units are points: the window, as GLFW and as AppKit see it, is the program's size.
                Assert.True(sizes.Window == (width, height), line);
                Assert.True(sizes.AppKit == (width, height), line);
            }
            else if (OperatingSystem.IsWindows())
                Assert.True(sizes.Window == sizes.Framebuffer, line);   // screen units are pixels
        }
    }

    static int Round(float value) => (int)MathF.Round(value);
}

/// <summary>The window's sizes as the platform reports them.</summary>
public static class WindowSizeProbe
{
    /// <summary>"window WxH framebuffer WxH scale S appkit WxH backing B screen WxH": the window's size in screen units
    /// (GLFW), its framebuffer in pixels, the desktop's scale (GLFW's content scale), and on macOS the size of the
    /// NSWindow's content view in points, the window's backing scale factor and its screen's size in points (0x0, 0 and
    /// 0x0 elsewhere).</summary>
    [BlitzCommand] public static string ProbeSizes(BlitzRuntime runtime)
    {
        var window = ((WindowHost)runtime.Host).OpenWindowForTests!;
        var (_, size, _) = window.Placement();
        var (appKitWidth, appKitHeight, backing, screen) = AppKit(window.CocoaHandle);
        return FormattableString.Invariant(
            $"window {size.X}x{size.Y} framebuffer {window.Width}x{window.Height} scale {window.ContentScale} appkit {appKitWidth}x{appKitHeight} backing {backing} screen {screen}");
    }

    public static (( int, int) Window, (int, int) Framebuffer, float Scale, (int, int) AppKit) Parse(string line)
    {
        var words = line.Split(' ');
        static (int, int) Pair(string text) => (int.Parse(text.Split('x')[0]), int.Parse(text.Split('x')[1]));
        return (Pair(words[1]), Pair(words[3]), float.Parse(words[5], System.Globalization.CultureInfo.InvariantCulture), Pair(words[7]));
    }

    const string ObjC = "/usr/lib/libobjc.A.dylib";

    [StructLayout(LayoutKind.Sequential)]
    struct CGRect { public double X, Y, Width, Height; }

    [DllImport(ObjC)] static extern nint sel_registerName(string name);
    [DllImport(ObjC, EntryPoint = "objc_msgSend")] static extern nint Send(nint receiver, nint selector);
    [DllImport(ObjC, EntryPoint = "objc_msgSend")] static extern CGRect SendRect(nint receiver, nint selector);
    [DllImport(ObjC, EntryPoint = "objc_msgSend")] static extern double SendDouble(nint receiver, nint selector);

    /// <summary>Asked of AppKit itself (on Apple silicon, where these calls return their structures in registers).</summary>
    static (int Width, int Height, double Backing, string Screen) AppKit(nint nsWindow)
    {
        if (nsWindow == 0 || !OperatingSystem.IsMacOS() || RuntimeInformation.ProcessArchitecture != Architecture.Arm64) return (0, 0, 0, "0x0");
        var view = Send(nsWindow, sel_registerName("contentView"));
        var frame = SendRect(view, sel_registerName("frame"));
        var screen = Send(nsWindow, sel_registerName("screen"));
        var screenFrame = screen == 0 ? default : SendRect(screen, sel_registerName("frame"));
        return ((int)Math.Round(frame.Width), (int)Math.Round(frame.Height), SendDouble(nsWindow, sel_registerName("backingScaleFactor")),
            $"{screenFrame.Width:0}x{screenFrame.Height:0}");
    }
}

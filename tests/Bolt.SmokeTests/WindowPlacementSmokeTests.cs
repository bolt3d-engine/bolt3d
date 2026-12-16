namespace Bolt.SmokeTests;

/// <summary>Content scale, client size and centring of a window. Opens windows on screen.</summary>
[Collection("Gpu")]
[Trait("Category", "Gpu")]
public sealed class WindowPlacementSmokeTests(GpuFixture fixture)
{
    private static void Gpu(Action test) => GpuThread.Run(test);

    [Fact] public void Content_scale_is_positive_and_the_framebuffer_follows_the_client_size() => Gpu(() => {
        using var window = new Window(200, 150, "Content scale", vsync: false);
        Assert.True(window.ContentScale >= 1f, $"ContentScale {window.ContentScale}");
        window.SetClientSize(640, 360);
        Assert.Equal(640, window.Width);
        Assert.Equal(360, window.Height);
        fixture.Window.BeginFrame().Dispose();   // the shared window is current again
    });

    /// <summary>On Linux the GLFW in use is the one in the test's output folder, also where the system has its own
    /// (Fedora's glfw package): <see cref="BundledGlfw"/>.</summary>
    [Fact] public void On_Linux_the_GLFW_in_use_is_Bolts_own_not_the_systems() => Gpu(() => {
        if (!OperatingSystem.IsLinux()) return;
        _ = fixture.Window.Width;   // a window is open, so GLFW is loaded
        var glfw = File.ReadAllLines("/proc/self/maps").Where(line => line.Contains('/'))
            .Select(line => line[line.IndexOf('/')..])   // the mapped file's path, the last field
            .Where(path => Path.GetFileName(path).StartsWith("libglfw", StringComparison.Ordinal))
            .Distinct().ToList();
        Assert.NotEmpty(glfw);
        Assert.All(glfw, path => Assert.StartsWith(AppContext.BaseDirectory, path));
    });

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern uint GetDpiForWindow(nint hwnd);

    [Fact] public void Content_scale_matches_the_Windows_dpi_of_the_window() => Gpu(() => {
        if (!OperatingSystem.IsWindows()) return;
        using var window = new Window(200, 150, "Scale check", vsync: false);
        Assert.Equal(GetDpiForWindow(window.Win32Handle) / 96f, window.ContentScale);
        fixture.Window.BeginFrame().Dispose();
    });

    [Fact] public void A_throwing_Resized_handler_surfaces_from_the_next_pump_not_from_the_platform_callback() => Gpu(() => {
        using var window = new Window(200, 150, "Throwing handler", vsync: false);
        window.Resized += (_, _) => throw new InvalidOperationException("from the handler");
        window.SetClientSize(260, 190);          // the resize event fires inside; nothing escapes yet
        var e = Assert.Throws<InvalidOperationException>(window.PumpEvents);
        Assert.Equal("from the handler", e.Message);
        window.PumpEvents();                     // delivered once
        fixture.Window.BeginFrame().Dispose();
    });

    [Fact] public void SetClientSize_rejects_sizes_below_one() => Gpu(() => {
        using var window = new Window(64, 64, "Bad size", vsync: false);
        Assert.Throws<ArgumentOutOfRangeException>(() => window.SetClientSize(0, 10));
        Assert.Throws<ArgumentOutOfRangeException>(() => window.SetClientSize(10, -1));
        fixture.Window.BeginFrame().Dispose();
    });

    [Fact] public void Center_puts_the_window_in_the_middle_of_its_monitor() => Gpu(() => {
        using var window = new Window(160, 120, "Centred", vsync: false);
        window.Center();
        if (!window.CanBePlaced)
        {
            // Wayland: the compositor alone places windows and does not say where. Centring changes nothing and fails nothing.
            fixture.Window.BeginFrame().Dispose();
            return;
        }
        var (position, size, monitor) = window.Placement();
        if (monitor.Width == 0)
        {
            fixture.Window.BeginFrame().Dispose();   // no monitor is awake: Center() did nothing, and did not fail
            return;
        }
        int centreX = position.X + size.X / 2, centreY = position.Y + size.Y / 2;
        int monitorX = monitor.X + monitor.Width / 2, monitorY = monitor.Y + monitor.Height / 2;
        Assert.True(Math.Abs(centreX - monitorX) <= 40 && Math.Abs(centreY - monitorY) <= 40,
            $"Window centre {centreX},{centreY}, monitor centre {monitorX},{monitorY}.");
        fixture.Window.BeginFrame().Dispose();
    });

    [Fact] public void A_window_created_hidden_shows_when_asked() => Gpu(() => {
        using var window = new Window(200, 150, "Hidden", vsync: false, visible: false);
        Assert.False(window.IsVisible);
        window.SetClientSize(640, 220);   // wide enough for Windows' smallest titled window at any display scale
        window.Center();
        var before = (window.Width, window.Height, window.Placement());
        window.IsVisible = true;
        Assert.True(window.IsVisible);
        if (window.CanBePlaced && before.Item3.Monitor.Width > 0)
            Assert.Equal((640, 220, before.Item3), (window.Width, window.Height, window.Placement()));
        else   // Wayland says how the desktop is scaled only when the window shows: the pixels stay, the screen units follow (no monitor awake: macOS may move it)
            Assert.Equal((640, 220), (window.Width, window.Height));
        fixture.Window.BeginFrame().Dispose();
    });

    [Fact] public void ContentScale_checks_the_thread_when_diagnostics_are_on() => Gpu(() => {
        bool was = Diagnostics.Enabled;
        Diagnostics.Enabled = true;
        try
        {
            Exception? caught = null;
            var t = new Thread(() => { try { _ = fixture.Window.ContentScale; } catch (Exception e) { caught = e; } });
            t.Start(); t.Join();
            Assert.IsType<InvalidOperationException>(caught);
        }
        finally { Diagnostics.Enabled = was; }
    });

    [Fact] public void Placement_calls_on_a_disposed_window_throw() => Gpu(() => {
        var window = new Window(64, 64, "Disposed", vsync: false);
        window.Dispose();
        Assert.Throws<ObjectDisposedException>(() => window.SetClientSize(10, 10));
        Assert.Throws<ObjectDisposedException>(() => window.Center());
        fixture.Window.BeginFrame().Dispose();
    });
}

using System.Reflection;
using Silk.NET.OpenGL;

namespace Bolt.SmokeTests;

/// <summary>Pumps events without presenting, and ends a frame whose final flush fails. Opens windows on screen.</summary>
[Collection("Gpu")]
[Trait("Category", "Gpu")]
public sealed class PumpEventsSmokeTests(GpuFixture fixture)
{
    private Window w => fixture.Window;

    private static void Gpu(Action test) => GpuThread.Run(test);

    [Fact] public void Pumping_inside_an_open_frame_does_not_throw_and_the_frame_still_draws_and_ends() => Gpu(() => {
        using (var f = w.BeginFrame(Color.Black))
        {
            for (int i = 0; i < 100; i++) w.PumpEvents();
            f.DrawRectangle(new Rect(0, 0, 8, 8), Color.Red);
            var pixel = f.ReadPixel(2, 2);
            Assert.True(pixel.R > 200 && pixel.G < 50, $"Expected red but read {pixel}.");
        }
        using var next = w.BeginFrame(Color.Black);   // the frame ended: the next one may begin
    });

    [Fact] public void Pumping_from_another_thread_says_so_when_diagnostics_are_on() => Gpu(() => {
        bool was = Diagnostics.Enabled;
        Diagnostics.Enabled = true;
        try
        {
            Exception? caught = null;
            var t = new Thread(() => { try { w.PumpEvents(); } catch (Exception e) { caught = e; } });
            t.Start(); t.Join();
            var ex = Assert.IsType<InvalidOperationException>(caught);
            Assert.Contains("thread", ex.Message);
        }
        finally { Diagnostics.Enabled = was; }
    });

    [Fact] public void Pumping_outside_a_frame_does_not_throw() => Gpu(() => {
        for (int i = 0; i < 100; i++) w.PumpEvents();
        Assert.True(w.IsOpen);
    });

    [Fact] public void Pumping_after_close_leaves_the_window_closed_and_keeps_the_input_objects() => Gpu(() => {
        var window = new Window(64, 64, "Pump after close", vsync: false);
        try
        {
            var keyboard = window.Keyboard;
            var mouse = window.Mouse;
            window.PumpEvents();
            Assert.True(window.IsOpen);
            window.Close();
            for (int i = 0; i < 10; i++) window.PumpEvents();   // Review Focus 4: nothing throws
            Assert.False(window.IsOpen);
            Assert.Same(keyboard, window.Keyboard);
            Assert.Same(mouse, window.Mouse);
        }
        finally { window.Dispose(); }
        window.PumpEvents();   // disposed: does nothing
        w.BeginFrame().Dispose();   // the shared window is current again
    });

    private sealed class Boom(string text) : Exception(text);

    [Fact] public void Disposing_with_an_open_frame_and_a_handler_error_pending_still_destroys_the_window_then_throws_once() => Gpu(() => {
        var window = new Window(64, 64, "Dispose with error", vsync: false);
        window.Keyboard.KeyPressed += _ => throw new Boom("handler");
        var frame = window.BeginFrame(Color.Black);
        window.Keyboard.Press(Key.A);   // the handler throws; the error waits for the frame to end
        Assert.Equal("handler", Assert.Throws<Boom>(window.Dispose).Message);
        Assert.False(window.IsOpen);
        Assert.Equal(0, window.Width);
        window.Dispose();               // already disposed: nothing more, and the error was delivered once
        frame.Dispose();
        w.BeginFrame().Dispose();       // the shared window is current again
    });

    [Fact] public void Disposing_with_no_open_frame_and_a_handler_error_pending_destroys_the_window_then_throws() => Gpu(() => {
        var window = new Window(64, 64, "Dispose with error", vsync: false);
        window.Mouse.ButtonPressed += _ => throw new Boom("pending");
        window.Mouse.Press(MouseButton.Left);
        Assert.Equal("pending", Assert.Throws<Boom>(window.Dispose).Message);
        Assert.False(window.IsOpen);
        window.Dispose();
        w.BeginFrame().Dispose();
    });

    [Fact] public void A_gl_error_in_the_final_flush_surfaces_and_the_next_frame_can_begin() => Gpu(() => {
        bool was = Diagnostics.Enabled;
        Diagnostics.Enabled = true;
        try
        {
            var f = w.BeginFrame(Color.Black);
            f.DrawRectangle(new Rect(0, 0, 8, 8), Color.Red);   // pending in the batch until the frame ends
            RaiseGlError();
            Assert.Throws<InvalidOperationException>(() => f.Dispose());
            Diagnostics.Enabled = was;
            using var next = w.BeginFrame(Color.Black);   // was "The previous frame is still open"
        }
        finally { Diagnostics.Enabled = was; }
    });

    /// <summary>Leaves OpenGL_INVALID_ENUM recorded, which the next checked GL call reports.</summary>
    private static void RaiseGlError()
    {
        var device = typeof(Window).GetField("s_device", BindingFlags.NonPublic | BindingFlags.Static)!.GetValue(null)!;
        var gl = (GL)device.GetType().GetField("_gl", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(device)!;
        gl.Enable((EnableCap)0);
    }
}

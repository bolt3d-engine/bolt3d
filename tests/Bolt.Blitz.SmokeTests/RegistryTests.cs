using System.Numerics;

namespace Bolt.Blitz.SmokeTests;

/// <summary>Items registered with the run's graphics (images and fonts later): freeing them while the open frame still
/// uses them, Graphics freeing them, and what Graphics leaves alone. Also the present rule under a busy pump loop and
/// RefreshRate 0.</summary>
[Collection(WindowCollection.Name)]
public class RegistryTests
{
    static readonly Type Probes = typeof(RegistryProbe);

    static string RunWithDiagnostics(string source, Action<WindowHost>? setup = null)
    {
        var was = Diagnostics.Enabled;
        Diagnostics.Enabled = true;
        try
        {
            return GraphicsRun.Run(source, setup, Probes, typeof(DisplayProbe)).Output;
        }
        finally
        {
            Diagnostics.Enabled = was;
        }
    }

    [Fact]
    public void Drawing_with_an_item_then_freeing_it_keeps_what_was_drawn() =>
        Assert.Equal("00FF0000\n0\n", RunWithDiagnostics(
            "h=ProbeMakeItem()\nProbeDrawItem h,0,0\nProbeFreeItem h\nFlip\na=ProbeDisplay(1,1) : b=ProbeDisplay(6,6)\nPrint Hex(a)\nPrint b"));

    [Fact]
    public void Freeing_the_item_the_frame_draws_into_does_not_spill_onto_the_window()
    {
        WindowHost? host = null;
        var output = RunWithDiagnostics("h=ProbeMakeItem()\nProbeDrawIntoItem h\nProbeFreeItem h\nClsColor 0,0,255\nCls\nFlip\nPrint Hex(ProbeDisplay(2,2))",
            h => { host = h; h.CapturePresents = true; });
        Assert.Equal("000000FF\n", output);
        var (width, _, pixels) = host!.LastPresented!.Value;
        Assert.Equal(new Color(0, 0, 255), pixels[2 * width + 2]);
    }

    [Fact]
    public void Graphics_frees_registered_items() =>
        Assert.Equal("0\n1\n", GraphicsRun.Run("ProbeResetCount()\nh=ProbeMakeItem()\nPrint ProbeItemsFreed()\nGraphics 320,200,0,2\nPrint ProbeItemsFreed()",
            null, Probes).Output);

    [Fact]
    public void Graphics_leaves_banks_files_and_timers_alive()
    {
        var path = Path.Combine(Path.GetTempPath(), $"bolt-d2-{Guid.NewGuid():N}.txt");
        try
        {
            var output = GraphicsRun.Run(
                $"b=CreateBank(4)\nPokeByte b,0,7\nt=CreateTimer(100)\nf=WriteFile(\"{path}\")\nGraphics 320,200,0,2\n" +
                "Print PeekByte(b,0)\nPrint WaitTimer(t)>0\nWriteLine f,\"kept\"\nCloseFile f\nFreeBank b\nFreeTimer t").Output;
            Assert.Equal("7\n1\n", output);
            Assert.Equal("kept", File.ReadAllText(path).TrimEnd());
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void A_busy_pump_loop_presents_at_most_once_every_16_ms()
    {
        var output = GraphicsRun.Run("p=ProbePresents()\nt=MilliSecs()\nWhile MilliSecs()-t<500 : Cls : Write \"\" : Wend\nPrint ProbePresents()-p\nPrint MilliSecs()-t",
            null, Probes).Output.Split('\n');
        int presents = int.Parse(output[0]), ms = int.Parse(output[1]);
        Assert.InRange(presents, 5, ms / 16 + 2);
    }

    [Fact]
    public void RefreshRate_0_follows_the_monitor()
    {
        var output = GraphicsRun.RunWithOptions(o => o.RefreshRate = 0,
            "Print ProbeVsync()\nt=MilliSecs()\nFor i=1 To 30 : Cls : Flip : Next\nPrint MilliSecs()-t", Probes).Output.Split('\n');
        Assert.Equal("1", output[0]);
        Assert.True(int.Parse(output[1]) < 1000, $"30 flips took {output[1]} ms");
    }
}

/// <summary>A registered item with a texture and a canvas, for freeing while the frame still uses them.</summary>
public static class RegistryProbe
{
    static int freed;

    sealed class Item(Texture texture, BlitzCanvas canvas) : IDisposable
    {
        public Texture Texture { get; } = texture;
        public BlitzCanvas Canvas { get; } = canvas;

        public void Dispose()
        {
            Texture.Dispose();
            Canvas.Dispose();
            freed++;
        }
    }

    [BlitzCommand] public static void ProbeResetCount() => freed = 0;
    [BlitzCommand] public static int ProbeItemsFreed() => freed;

    [BlitzCommand] public static int ProbeMakeItem(BlitzRuntime runtime)
    {
        var graphics = runtime.Graphics;
        var texture = Texture.Create(4, 4, Enumerable.Repeat(Color.Red, 16).ToArray());
        return graphics.Register(new Item(texture, graphics.CreateCanvas(8, 8)));
    }

    static Item Get(BlitzRuntime runtime, int handle) => runtime.Handles.Get<Item>(handle, "no item");

    [BlitzCommand] public static void ProbeDrawItem(BlitzRuntime runtime, int handle, int x, int y) =>
        runtime.Graphics.DrawInto(runtime.Graphics.Display).DrawTexture(Get(runtime, handle).Texture, new Vector2(x, y));

    [BlitzCommand] public static void ProbeDrawIntoItem(BlitzRuntime runtime, int handle) =>
        runtime.Graphics.DrawInto(Get(runtime, handle).Canvas).DrawRectangle(new Rect(0, 0, 8, 8), Color.Red);

    [BlitzCommand] public static void ProbeFreeItem(BlitzRuntime runtime, int handle) => runtime.Graphics.Release(handle);

    [BlitzCommand] public static int ProbePresents(BlitzRuntime runtime) => ((WindowHost)runtime.Host).Presents;

    [BlitzCommand] public static int ProbeVsync(BlitzRuntime runtime) => ((WindowHost)runtime.Host).OpenWindowForTests!.VSync ? 1 : 0;
}

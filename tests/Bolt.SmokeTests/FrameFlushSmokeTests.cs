namespace Bolt.SmokeTests;

/// <summary>Frame.Flush: pending drawing reaches the GPU before a resource it uses is freed. Opens windows on screen.</summary>
[Collection("Gpu")]
[Trait("Category", "Gpu")]
public sealed class FrameFlushSmokeTests(GpuFixture fixture)
{
    private Window w => fixture.Window;

    private static void Gpu(Action test) => GpuThread.Run(test);

    [Fact] public void Drawing_flushed_before_its_texture_is_freed_stays_drawn() => Gpu(() => {
        bool was = Diagnostics.Enabled;
        Diagnostics.Enabled = true;
        try
        {
            using var target = RenderTarget.Create(8, 8);
            var red = Enumerable.Repeat(Color.Red, 16).ToArray();
            var texture = Texture.Create(4, 4, red);
            using var f = w.BeginFrame(Color.Black);
            f.SetTarget(target);
            f.Clear(Color.Black);
            f.DrawTexture(texture, new System.Numerics.Vector2(0, 0));
            f.Flush();
            texture.Dispose();
            f.DrawRectangle(new Rect(6, 6, 2, 2), Color.Blue);   // the frame goes on after the free
            Assert.Equal(Color.Red, f.ReadPixel(1, 1));
            Assert.Equal(Color.Blue, f.ReadPixel(7, 7));
            f.SetTarget(null);
        }
        finally { Diagnostics.Enabled = was; }
    });

    [Fact] public void Flush_on_an_ended_frame_throws() => Gpu(() => {
        var f = w.BeginFrame();
        f.Dispose();
        Assert.Throws<InvalidOperationException>(() => f.Flush());
    });
}

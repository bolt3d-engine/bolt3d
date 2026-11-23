using Bolt.Graphics.Gpu;

namespace Bolt.Tests.Graphics;

[Collection("GraphicsDevice")]
public class GraphicsResourceTests
{
    [Fact]
    public void Require_without_device_explains_what_to_do()
    {
        GraphicsDevice.Set(null);
        var ex = Assert.Throws<InvalidOperationException>(() => GraphicsDevice.Require());
        Assert.Contains("Create a Window", ex.Message);
    }

    [Fact]
    public void Dispose_frees_once_and_use_after_dispose_throws()
    {
        using var _ = new DeviceScope(out var fake);
        var r = new TestResource();
        r.Dispose();
        r.Dispose();
        Assert.Equal(1, r.FreeCount);
        Assert.True(r.IsDisposed);
        Assert.Throws<ObjectDisposedException>(() => r.Touch());
    }

    [Fact]
    public void Leaked_resource_is_freed_on_drain_and_reported_only_when_enabled()
    {
        using var _ = new DeviceScope(out var fake);
        var log = new List<string>();
        Diagnostics.Log = log.Add;
        var freed = 0;
        Diagnostics.Enabled = false;
        GraphicsDevice.EnqueueLeak(() => freed++, "Texture 4x4");
        GraphicsDevice.DrainLeaks();
        Assert.Equal(1, freed);
        Assert.Empty(log);
        Diagnostics.Enabled = true;
        GraphicsDevice.EnqueueLeak(() => freed++, "Texture 4x4");
        GraphicsDevice.DrainLeaks();
        Assert.Equal(2, freed);
        Assert.Contains("Texture 4x4", Assert.Single(log));
    }

    [Fact]
    public void Check_thread_throws_from_other_thread_only_when_enabled()
    {
        using var _ = new DeviceScope(out var fake);
        Exception? caught = null;
        void OnOtherThread()
        {
            try { GraphicsDevice.CheckThread(); } catch (Exception e) { caught = e; }
        }

        Diagnostics.Enabled = false;
        var t = new Thread(OnOtherThread); t.Start(); t.Join();
        Assert.Null(caught);

        Diagnostics.Enabled = true;
        t = new Thread(OnOtherThread); t.Start(); t.Join();
        Assert.IsType<InvalidOperationException>(caught);
        GraphicsDevice.CheckThread();
    }

    [Fact]
    public void Finalizer_of_disposed_resource_enqueues_nothing_and_without_device_does_not_throw()
    {
        using var _ = new DeviceScope(out var fake);
        var log = new List<string>();
        Diagnostics.Log = log.Add;
        Diagnostics.Enabled = true;
        CreateAndDispose();
        GC.Collect();
        GC.WaitForPendingFinalizers();
        GraphicsDevice.Set(null);
        CreateUndisposed();
        GC.Collect();
        GC.WaitForPendingFinalizers();   // finalizer runs with no device: must not throw or enqueue
        GraphicsDevice.Set(fake);
        GraphicsDevice.DrainLeaks();
        Assert.Empty(log);

        static void CreateAndDispose() => new TestResource().Dispose();
        static void CreateUndisposed() { new TestResource(); }
    }

    [Fact]
    public void Undisposed_resource_is_queued_by_finalizer_and_freed_on_drain()
    {
        using var _ = new DeviceScope(out var fake);
        var log = new List<string>();
        Diagnostics.Log = log.Add;
        Diagnostics.Enabled = true;
        CountingResource.Freed = 0;
        Leak();
        GC.Collect();
        GC.WaitForPendingFinalizers();
        Assert.Empty(log);
        Assert.Equal(0, CountingResource.Freed);
        GraphicsDevice.DrainLeaks();
        Assert.Contains("CountingResource", Assert.Single(log));
        Assert.Equal(1, CountingResource.Freed);

        static void Leak() { new CountingResource(); }
    }

    private sealed class CountingResource : GraphicsResource
    {
        public static int Freed;
        private protected override void Free(IGpuDevice device) => Interlocked.Increment(ref Freed);
        private protected override string Describe() => "CountingResource";
    }

    [Fact]
    public void Leak_is_not_freed_after_device_replaced()
    {
        using var _ = new DeviceScope(out var a);
        var freed = 0;
        GraphicsDevice.EnqueueLeak(() => freed++, "x");
        GraphicsDevice.Set(new FakeGpuDevice());
        GraphicsDevice.DrainLeaks();
        Assert.Equal(0, freed);
    }

    [Fact]
    public void Leak_is_not_freed_after_device_cleared_then_recreated()
    {
        using var _ = new DeviceScope(out var a);
        var freed = 0;
        GraphicsDevice.EnqueueLeak(() => freed++, "x");
        GraphicsDevice.Set(null);
        GraphicsDevice.Set(new FakeGpuDevice());
        GraphicsDevice.DrainLeaks();
        Assert.Equal(0, freed);
    }

    [Fact]
    public void Throwing_log_sink_does_not_skip_the_free()
    {
        using var _ = new DeviceScope(out var a);
        Diagnostics.Enabled = true;
        Diagnostics.Log = _ => throw new InvalidOperationException("sink");
        var freed = 0;
        GraphicsDevice.EnqueueLeak(() => freed++, "x");
        Assert.Throws<InvalidOperationException>(() => GraphicsDevice.DrainLeaks());
        Assert.Equal(1, freed);
    }

    [Fact]
    public void Dispose_from_another_thread_frees_at_the_next_drain_without_a_leak_report()
    {
        using var _ = new DeviceScope(out var fake);
        var log = new List<string>();
        Diagnostics.Log = log.Add;
        Diagnostics.Enabled = true;
        var texture = Texture.Create(2, 2);
        int id = texture.Handle.Id;
        var thread = new Thread(texture.Dispose);
        thread.Start();
        thread.Join();
        Assert.True(texture.IsDisposed);
        Assert.DoesNotContain($"DestroyTexture {id}", fake.Calls);
        GraphicsDevice.DrainLeaks();
        Assert.Single(fake.Calls, $"DestroyTexture {id}");
        Assert.Empty(log);
    }
}

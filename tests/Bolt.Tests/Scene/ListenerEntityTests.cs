using System.Numerics;
using Bolt.Scene;

namespace Bolt.Tests.Scene;

/// <summary>The listener kind: a plain object of its own class (Blitz3D's <c>Listener</c>, EntityClass "Listener"), which
/// copies as a listener (listener.h overrides <c>clone()</c>). The scene layer holds no sound: the Blitz layer reads the
/// entity's transform and velocity.</summary>
public class ListenerEntityTests
{
    [Fact]
    public void A_listener_is_created_under_its_parent()
    {
        using var w = new World();
        var camera = w.CreateCamera();
        camera.SetPosition(1, 2, 3);
        var listener = w.CreateListener(camera);
        Assert.IsType<ListenerEntity>(listener);
        Assert.Same(camera, listener.Parent);
        Assert.Equal(new Vector3(1, 2, 3), listener.WorldMatrix.Translation);
        Assert.Contains(listener, w.Entities);
    }

    [Fact]
    public void A_listener_copies_as_a_listener()
    {
        using var w = new World();
        var parent = w.CreatePivot();
        w.CreateListener(parent);
        Assert.IsType<ListenerEntity>(w.CreateListener().Copy());
        Assert.IsType<ListenerEntity>(Assert.Single(parent.Copy().Children));
    }

    [Fact]
    public void A_freed_listener_says_so()
    {
        using var w = new World();
        var listener = w.CreateListener();
        listener.Free();
        Assert.True(listener.IsFreed);
    }
}

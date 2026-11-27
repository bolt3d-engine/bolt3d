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

    /// <summary>The world keeps its live listeners (created, copied, freed) and lists them in tree order, so a user of
    /// listeners need not walk every entity.</summary>
    [Fact]
    public void The_world_lists_its_live_listeners_in_tree_order()
    {
        using var w = new World();
        Assert.Empty(w.Listeners);
        var a = w.CreatePivot();
        var b = w.CreatePivot();
        var lb = w.CreateListener(b);
        var la = w.CreateListener(a);
        var root = w.CreateListener();
        Assert.Equal([la, lb, root], w.Listeners);
        var copy = b.Copy();                       // the copy of b brings a copy of lb, last in tree order
        var lc = Assert.IsType<ListenerEntity>(Assert.Single(copy.Children));
        Assert.Equal([la, lb, root, lc], w.Listeners);
        la.SetParent(b);                           // b's children: lb, la
        Assert.Equal([lb, la, root, lc], w.Listeners);
        b.Free();
        Assert.Equal([root, lc], w.Listeners);
        w.Clear();
        Assert.Empty(w.Listeners);
    }

    /// <summary>World.EntityFreeing is raised for each entity freed, the parent before its children (Blitz3D's ~Object of
    /// the parent runs before ~Entity deletes the children), while the entity can still be read: its world position is
    /// where it was.</summary>
    [Fact]
    public void EntityFreeing_comes_before_each_free_with_the_entity_still_readable()
    {
        using var w = new World();
        var parent = w.CreatePivot();
        parent.SetPosition(10, 0, 0);
        var child = w.CreatePivot(parent);
        child.SetPosition(1, 2, 3);
        var seen = new List<(Entity, Vector3)>();
        w.EntityFreeing += e => seen.Add((e, e.WorldMatrix.Translation));
        parent.Free();
        Assert.Equal([(parent, new Vector3(10, 0, 0)), (child, new Vector3(11, 2, 3))], seen);
        seen.Clear();
        var root = w.CreatePivot();
        w.Clear();
        Assert.Equal([(root, Vector3.Zero)], seen);
    }
}

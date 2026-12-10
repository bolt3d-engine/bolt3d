using Bolt.Scene;
using Bolt.Scene.Animation;

namespace Bolt.Tests.Scene.Animation;

/// <summary>
/// A copied animator animates entities of the same copied tree wherever they sit in it: a skinned mesh loaded before
/// its joints (as glTF trees do) gets the copied joints, not empty slots or an earlier copy's joints.
/// </summary>
public sealed class CopyAnimatorOrderTests : IDisposable
{
    readonly World _world = new();

    public void Dispose() => _world.Dispose();

    [Fact]
    public void Copy_AnimatedEntityBeforeItsObjects_SlotsAreTheCopiedEntities()
    {
        var r = _world.CreateModel();
        var m = _world.CreateModel(r);
        var j1 = _world.CreatePivot(r);
        var j2 = _world.CreatePivot(r);
        m.Animator = new Animator(new Entity[] { m, j1, j2 }, 0);

        var copy1 = r.Copy(); var copy2 = r.Copy();
        foreach (var c in new[] { copy1, copy2 })
        {
            var mc = c.Children[0]; var slots = mc.Animator!.Objects;
            Assert.Same(mc, slots[0]); Assert.Same(c.Children[1], slots[1]); Assert.Same(c.Children[2], slots[2]);
        }
    }
}

using Bolt.World;

namespace Bolt.Tests.World;

/// <summary><see cref="Entity.FindByName"/>, Blitz3D's <c>FindChild</c> (bbblitz3d.cpp <c>findChild</c>): the entity itself
/// first, then each child's subtree in order, depth first; names compare exactly (case-sensitive), so "" finds the first
/// unnamed entity.</summary>
public class EntityFindTests
{
    [Fact]
    public void FindByName_searches_the_entity_itself_then_depth_first()
    {
        var w = new Bolt.World.World();
        var root = w.CreatePivot();
        root.Name = "root";
        var a = w.CreatePivot(root);
        a.Name = "a";
        var b = w.CreatePivot(root);
        b.Name = "b";
        var deepA = w.CreatePivot(a);
        deepA.Name = "deep";
        var deepB = w.CreatePivot(b);
        deepB.Name = "deep";

        Assert.Same(root, root.FindByName("root"));
        Assert.Same(deepA, root.FindByName("deep"));
        Assert.Same(deepB, b.FindByName("deep"));
        Assert.Null(root.FindByName("DEEP"));
        Assert.Null(root.FindByName("none"));
        Assert.Null(a.FindByName("b"));

        var unnamed = w.CreatePivot(deepB);
        Assert.Same(unnamed, root.FindByName(""));
    }

    [Fact]
    public void FindByName_on_a_freed_entity_throws()
    {
        var w = new Bolt.World.World();
        var p = w.CreatePivot();
        p.Free();
        Assert.Throws<ObjectDisposedException>(() => p.FindByName(""));
    }
}

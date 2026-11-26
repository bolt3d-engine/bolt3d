using System.Numerics;
using Bolt.Scene;

namespace Bolt.Tests.Scene;

/// <summary>
/// The render seam: an entity kind other than <see cref="Model"/> contributes draw items of its own through
/// <c>CollectDrawItems</c>, and they take Blitz3D's queues and order (world.cpp <c>render</c>) like a model's
/// surfaces. Drawing them is covered by Bolt.SmokeTests' RenderSeamSmokeTests.
/// </summary>
public class RenderSeamTests
{
    /// <summary>A kind that draws one item per camera with the blend it is given, and records the eyes it saw.</summary>
    sealed class Card : Entity, IDrawSource
    {
        public Card(World world, string name, float z, MaterialBlend blend = MaterialBlend.Replace, int order = 0)
            : base(world)
        {
            Name = name;
            Blend = blend;
            AttachTo(null);
            SetPosition(0, 0, z);
            Order = order;
        }

        Card(Card source) : base(source) => Blend = source.Blend;

        public MaterialBlend Blend { get; }

        public bool DrawsNothing { get; set; }

        public List<Vector3> Eyes { get; } = [];

        public int Releases { get; private set; }

        private protected override void ReleaseGraphics() => Releases++;

        private protected override Entity Clone() => new Card(this);

        private protected override bool BeginRender(float tween) => true;

        private protected override void CollectDrawItems(RenderCollector collector)
        {
            Eyes.Add(collector.Eye.ToNumerics());
            if (DrawsNothing) return;
            collector.Add(this, part: null, Blend, alpha: 1, collector.RenderTform(this).ToNumerics());
        }

        public global::Bolt.Mesh GetMesh(in DrawItem item, out int triangles) => throw new NotSupportedException("not drawn here");

        public void Combine(in DrawItem item, CombinedBrush into) => throw new NotSupportedException("not drawn here");
    }

    static (World World, CameraEntity Camera) Scene()
    {
        var w = new World();
        w.SetDefaultViewport(0, 0, 320, 240);
        return (w, w.CreateCamera());
    }

    static Model Cube(World w, string name, float z, float alpha = 1)
    {
        var m = w.CreateCube();
        m.Name = name;
        m.SetPosition(0, 0, z);
        m.Alpha = alpha;
        return m;
    }

    static string[] Names(CameraPass pass) => pass.Items.Select(i => i.Entity.Name).Distinct().ToArray();

    [Fact]
    public void A_kind_s_items_take_the_queues_of_world_render()
    {
        var (w, _) = Scene();
        Cube(w, "farGlass", 20, alpha: 0.5f);
        _ = new Card(w, "midGlass", 15, MaterialBlend.Add);
        Cube(w, "nearGlass", 10, alpha: 0.5f);
        _ = new Card(w, "solid", 30);
        Cube(w, "cube", 5);
        _ = new Card(w, "first", 50, order: 1);
        _ = new Card(w, "last", 50, order: -1);

        var pass = Assert.Single(w.BuildRenderList(1, 320, 240).Cameras);

        // ordered above 0; opaque in tree order; transparent far to near; ordered below 0
        Assert.Equal(["first", "solid", "cube", "farGlass", "midGlass", "nearGlass", "last"], Names(pass));
        var mid = Assert.Single(pass.Items, i => i.Entity.Name == "midGlass");
        Assert.True(mid.Transparent);
        Assert.Equal(DepthMode.Test, mid.Depth);
        Assert.Equal(MaterialBlend.Add, mid.Blend);
        var solid = Assert.Single(pass.Items, i => i.Entity.Name == "solid");
        Assert.False(solid.Transparent);
        Assert.Equal(DepthMode.TestAndWrite, solid.Depth);
        Assert.Equal(new Vector3(0, 0, 30), solid.Transform.Translation);
        Assert.Equal(DepthMode.None, Assert.Single(pass.Items, i => i.Entity.Name == "first").Depth);
        Assert.IsType<Card>(solid.Source);
        Assert.Null(solid.Part);
    }

    [Fact]
    public void A_kind_is_asked_once_per_camera_and_may_draw_nothing()
    {
        var (w, _) = Scene();
        var second = w.CreateCamera();
        second.SetPosition(0, 5, 0);
        var card = new Card(w, "card", 10) { DrawsNothing = true };

        var list = w.BuildRenderList(1, 320, 240);

        Assert.Equal(2, list.Cameras.Count);
        Assert.All(list.Cameras, pass => Assert.Empty(pass.Items));
        Assert.Equal([Vector3.Zero, new Vector3(0, 5, 0)], card.Eyes);
    }

    [Fact]
    public void A_hidden_kind_is_not_asked()
    {
        var (w, _) = Scene();
        var card = new Card(w, "card", 10) { Hidden = true };
        Assert.Empty(Assert.Single(w.BuildRenderList(1, 320, 240).Cameras).Items);
        Assert.Empty(card.Eyes);
    }

    [Fact]
    public void Model_surfaces_are_items_of_the_surface_source_and_there_are_no_pre_passes_yet()
    {
        var (w, _) = Scene();
        var cube = Cube(w, "cube", 5);
        var list = w.BuildRenderList(1, 320, 240);
        var item = Assert.Single(Assert.Single(list.Cameras).Items);
        Assert.Same(cube, item.Entity);
        Assert.Same(cube.Surfaces[0], item.Part);
        Assert.Same(cube.Surfaces[0], item.Surface);
        Assert.Empty(list.PrePasses);
    }

    [Fact]
    public void Releasing_the_world_s_graphics_asks_every_kind()
    {
        var (w, _) = Scene();
        var parent = w.CreatePivot();
        var card = new Card(w, "card", 10);
        card.Parent = parent;
        var hidden = new Card(w, "hidden", 10) { Hidden = true };   // hidden kinds hold GPU objects too
        w.ReleaseGraphics();
        Assert.Equal(1, card.Releases);
        Assert.Equal(1, hidden.Releases);
    }
}

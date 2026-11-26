using System.Numerics;
using Bolt.Scene;

namespace Bolt.SmokeTests.Scene;

/// <summary>
/// The render seam on the real GPU: an entity kind that is not a <see cref="Model"/> contributes a draw item with its
/// own engine <see cref="Mesh"/> and its own render state (<see cref="IDrawSource"/>), and the world's renderer draws
/// it with the camera, depth and lights like a model's surface. Opens a window on screen (the shared one of the "Gpu"
/// collection).
/// </summary>
[Collection("Gpu")]
[Trait("Category", "Gpu")]
public sealed class RenderSeamSmokeTests(GpuFixture fixture)
{
    private const int Size = 64;

    /// <summary>A kind with its own two-triangle square (half-size 1, facing -Z) in a colour of its own.</summary>
    private sealed class Card : Entity, IDrawSource
    {
        private readonly Mesh _mesh;

        public Card(World world, Color color) : base(world)
        {
            Color = color;
            Vertex3D V(float x, float y) => new() { Position = new(x, y, 0), Normal = -Vector3.UnitZ, Color = Color.White };
            _mesh = Mesh.Create([V(-1, 1), V(1, 1), V(1, -1), V(-1, -1)], [0, 1, 2, 0, 2, 3]);
            AttachTo(null);
        }

        private Card(Card source) : base(source) => (_mesh, Color) = (source._mesh, source.Color);

        public Color Color { get; }

        public int MeshRequests { get; private set; }

        private protected override Entity Clone() => new Card(this);

        private protected override void OnFreed() => _mesh.Dispose();

        private protected override bool BeginRender(float tween) => true;

        private protected override void CollectDrawItems(RenderCollector collector) =>
            collector.Add(this, part: null, MaterialBlend.Replace, alpha: 1, collector.RenderTform(this).ToNumerics());

        public Mesh GetMesh(in DrawItem item, out int triangles)
        {
            MeshRequests++;
            triangles = 2;
            return _mesh;
        }

        public void Combine(in DrawItem item, CombinedBrush into)
        {
            into.ClearTextures();
            into.Rgb = Brush.ToVector(Color);
            into.Alpha = 1;
            into.Shininess = 0;
            into.RequestedBlend = into.Blend = MaterialBlend.Replace;
            into.Effects = MaterialEffects.FullBright;
            into.LayerCount = 0;
        }
    }

    private static Model Cube(World w, Color color, float x, float z)
    {
        var m = w.CreateCube();
        m.Color = color;
        m.Effects = MaterialEffects.FullBright;
        m.SetScale(0.5f, 0.5f, 0.5f);
        m.SetPosition(x, 0, z);
        return m;
    }

    private static void Near(Color expected, Color actual, string what)
    {
        bool near = Math.Abs(expected.R - actual.R) <= 2 && Math.Abs(expected.G - actual.G) <= 2
            && Math.Abs(expected.B - actual.B) <= 2;
        Assert.True(near, $"Expected {expected} but read {actual} {what}.");
    }

    [Fact] public void A_kind_with_its_own_mesh_is_drawn_in_depth_order_with_models() => GpuThread.Run(() =>
    {
        using var w = new World();
        w.SetDefaultViewport(0, 0, Size, Size);
        w.CreateCamera().ClearColor = Color.Black;
        var card = new Card(w, new Color(255, 0, 0));        // x and y -1..1 at z 5: pixels 26..38
        card.SetPosition(0, 0, 5);
        Cube(w, new Color(0, 255, 0), 0.5f, 4);              // in front of the card's right half: pixels 32..41
        Cube(w, new Color(0, 0, 255), -0.3f, 8);             // behind it, drawn after it

        using var rt = RenderTarget.Create(Size, Size, depth: true);
        using var f = fixture.Window.BeginFrame(Color.Black);
        f.SetTarget(rt);
        w.Render(f);
        var pixels = new Color[Size * Size];
        f.ReadPixels(0, 0, Size, Size, pixels);

        Near(new Color(255, 0, 0), pixels[Size / 2 * Size + 29], "where the card hides the cube behind it");
        Near(new Color(0, 255, 0), pixels[Size / 2 * Size + 36], "where the cube in front hides the card");
        Near(Color.Black, pixels[2 * Size + 2], "in the corner");
        Assert.Equal(1, card.MeshRequests);
        Assert.Equal(2 + 12 + 12, w.TrianglesRendered);
    });
}

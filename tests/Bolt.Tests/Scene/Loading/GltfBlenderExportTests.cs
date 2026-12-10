using System.Numerics;
using Bolt.Scene;
using Bolt.Scene.Animation;
using Bolt.Scene.Geom;
using Bolt.Scene.Loading;

namespace Bolt.Tests.Scene.Loading;

/// <summary>
/// The glTF loader against files it did not write itself: the three <c>.glb</c> files in <c>Exported/</c>, made by
/// Blender 5.0's own glTF exporter (tools/BlenderExport/gltf_fixtures.py; remake them with the command in that
/// folder's README). The other glTF tests read files of this project's <see cref="GltfWriter"/>, and a reader tested
/// only against its own writer can agree with it on a wrong convention; here Blender's file decides.
/// </summary>
/// <remarks>
/// <para><b>Where the expected numbers come from.</b> Every one is a fact the script printed about Blender's own data
/// (its "FACT" lines, kept beside the files in <c>Exported/gltf_fixtures.txt</c> and quoted at the assertions), in
/// Blender's space, converted here by two rules and never taken from what the loader gives:</para>
/// <list type="number">
/// <item>Blender is right-handed with Z up; its exporter writes glTF's +Y up: Blender (x, y, z) is glTF (x, z, -y).</item>
/// <item>glTF is right-handed, Bolt left-handed: the design negates x. So Blender (x, y, z) is Bolt (-x, z, -y):
/// <see cref="FromBlender"/>. Blender's front (-Y) faces Bolt +Z, its right (+X) is Bolt -X.</item>
/// </list>
/// <para>Headless, except the test that reads the pixels the box's texture was given: a fake graphics device takes
/// the upload (<see cref="DeviceScope"/>), which is why the class runs in the device's collection.</para>
/// </remarks>
[Collection("GraphicsDevice")]
public sealed class GltfBlenderExportTests : IDisposable
{
    readonly World _world = new();

    public GltfBlenderExportTests() => GraphicsDevice.Set(null);

    public void Dispose() => _world.Dispose();

    static string Fixture(string name) => Path.Combine(AppContext.BaseDirectory, "Scene", "Loading", "Exported", name);

    /// <summary>A point or direction of Blender's space in Bolt's (see the remarks).</summary>
    static Vector3 FromBlender(float x, float y, float z) => new(-x, z, -y);

    Entity LoadAnimated(string name)
    {
        using var problems = new LoaderProblems();
        var root = ModelLoader.LoadAnimated(_world, Fixture(name)) ?? throw new Xunit.Sdk.XunitException(name + " did not load");
        Assert.Empty(problems.Seen);
        return root;
    }

    static IEnumerable<Entity> Tree(Entity e) => new[] { e }.Concat(e.Children.SelectMany(Tree));

    static void AssertNear(Vector3 expected, Vector3 actual, float tolerance = 1e-4f) =>
        Assert.True(Vector3.Distance(expected, actual) <= tolerance, $"expected {expected}, got {actual}");

    static (Vector3 Min, Vector3 Max) Bounds(Model model)
    {
        var points = model.Surfaces.SelectMany(s => Enumerable.Range(0, s.VertexCount).Select(s.GetCoords)).ToList();
        return (points.Aggregate(Vector3.Min), points.Aggregate(Vector3.Max));
    }

    // ---------------------------------------------------------------- box_f.glb

    /// <summary>The image the script drew: 128 x 64, a red F on white, in rectangles (left, top, right, bottom)
    /// counted from the top left corner (the script's F_RECTANGLES).</summary>
    const int ImageWidth = 128, ImageHeight = 64;

    static readonly (int Left, int Top, int Right, int Bottom)[] LetterF = [(40, 8, 52, 56), (40, 8, 88, 18), (40, 28, 76, 38)];

    /// <summary>
    /// "box_f bounds min (-1, -0.5, -0.5) max (1, 0.5, 0.5)": the box is 2 x 1 x 1 in Blender X, Y, Z. By
    /// <see cref="FromBlender"/> Bolt's x is Blender's -x (still -1 to 1), y is Blender's z, z is Blender's -y.
    /// </summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void The_box_has_Blenders_size(bool animated)
    {
        var model = animated
            ? Assert.IsType<Model>(LoadAnimated("box_f.glb").FindByName("box"))
            : ModelLoader.Load(_world, Fixture("box_f.glb")) ?? throw new Xunit.Sdk.XunitException("box_f.glb did not load");
        var (min, max) = Bounds(model);
        AssertNear(new Vector3(-1, -0.5f, -0.5f), min);
        AssertNear(new Vector3(1, 0.5f, 0.5f), max);
    }

    /// <summary>
    /// The face with the F. Blender: "front face normal (0, -1, 0)", and its corners
    /// (-1, -0.5, -0.5) uv (0, 0), (1, -0.5, -0.5) uv (1, 0), (1, -0.5, 0.5) uv (1, 1), (-1, -0.5, 0.5) uv (0, 1),
    /// with Blender's v upwards. So the face is at Bolt z = +0.5 facing +Z; u = (Blender x + 1) / 2 =
    /// (1 - Bolt x) / 2: u grows as Bolt x <b>falls</b>. That is glTF's unmirrored picture: someone in front of the
    /// face (at Bolt +Z, looking along -Z, +Y up) has Bolt -X on the right in a left-handed space, so u grows to
    /// the right and the F reads the right way round. glTF's v runs down from the top of the image (the exporter
    /// writes 1 - Blender's v) and Bolt keeps it: v = 0.5 - Bolt y, 0 along the top edge.
    /// </summary>
    [Fact]
    public void The_front_of_the_box_faces_plus_Z_with_the_picture_unmirrored()
    {
        var surface = Assert.Single(Assert.IsType<Model>(LoadAnimated("box_f.glb").FindByName("box")).Surfaces);
        var front = Enumerable.Range(0, surface.VertexCount)
            .Where(i => Vector3.Distance(surface.GetNormal(i), Vector3.UnitZ) < 1e-4f).ToList();
        Assert.Equal(4, front.Count);
        Assert.Equal(4, front.Select(surface.GetCoords).Distinct().Count());
        foreach (var i in front)
        {
            var p = surface.GetCoords(i);
            Assert.Equal(0.5f, p.Z, 4);
            var uv = surface.GetTexCoords(i);
            Assert.Equal((1 - p.X) / 2, uv.X, 4);
            Assert.Equal(0.5f - p.Y, uv.Y, 4);
        }

        // Its triangles are wound to face +Z too (the engine's own rule, the cross product UpdateNormals forms).
        var frontTriangles = 0;
        for (var t = 0; t < surface.TriangleCount; t++)
        {
            var corners = Enumerable.Range(0, 3).Select(c => surface.TriangleVertex(t, c)).ToList();
            if (!corners.All(front.Contains)) continue;
            frontTriangles++;
            Vector3 a = surface.GetCoords(corners[0]), b = surface.GetCoords(corners[1]), c = surface.GetCoords(corners[2]);
            AssertNear(Vector3.UnitZ, Vector3.Normalize(Vector3.Cross(b - a, c - a)));
        }
        Assert.Equal(2, frontTriangles);

        // Every other face shows one white texel: the script gave it Blender uv (0.5/128, 1 - 0.5/64), the middle
        // of the image's top left texel; glTF's v is 1 minus Blender's.
        foreach (var i in Enumerable.Range(0, surface.VertexCount).Except(front))
        {
            Assert.Equal(0.5f / ImageWidth, surface.GetTexCoords(i).X, 4);
            Assert.Equal(0.5f / ImageHeight, surface.GetTexCoords(i).Y, 4);
        }
    }

    /// <summary>
    /// One texture layer, and the picture in it is the script's, row 0 the top row (glTF's v = 0, which the face's
    /// top edge has): red inside the F's rectangles, white elsewhere, pixel for pixel. With the coordinates of the
    /// test above, the F's stem (image x 40 to 52 of 128, the left part) is towards Bolt +X on the face, which is
    /// the left of someone in front of it.
    /// </summary>
    [Fact]
    public void The_box_carries_Blenders_picture_the_right_way_up()
    {
        using var scope = new DeviceScope(out var fake);
        var root = LoadAnimated("box_f.glb");
        var brush = Assert.Single(Assert.IsType<Model>(root.FindByName("box")).Surfaces).BrushState;
        Assert.Equal(1, brush.LayerCount);
        var texture = brush.GetTexture(0)!;
        Assert.Equal((ImageWidth, ImageHeight), (texture.Width, texture.Height));
        var pixels = fake.LastTexturePixels;
        Assert.Equal(ImageWidth * ImageHeight * 4, pixels.Length);
        for (var y = 0; y < ImageHeight; y++)
            for (var x = 0; x < ImageWidth; x++)
            {
                var red = LetterF.Any(r => x >= r.Left && x < r.Right && y >= r.Top && y < r.Bottom);
                var at = (y * ImageWidth + x) * 4;
                var expected = red ? (255, 0, 0, 255) : (255, 255, 255, 255);
                Assert.True(expected == (pixels[at], pixels[at + 1], pixels[at + 2], pixels[at + 3]),
                    $"pixel ({x}, {y}) is ({pixels[at]}, {pixels[at + 1]}, {pixels[at + 2]}, {pixels[at + 3]}), expected {expected}");
            }
        root.Free();
    }

    // ---------------------------------------------------------------- tree.glb

    /// <summary>
    /// Blender: base (mesh, no parent), arm (empty, parent base, location (1, 0, 2), turned 30 degrees about Z),
    /// hand (mesh, parent arm, scale 0.5), lamp (empty, no parent); the file's scene roots are base and lamp. A
    /// node with a mesh is a model, any other a pivot.
    /// </summary>
    [Fact]
    public void The_tree_has_Blenders_names_parents_and_places()
    {
        var root = LoadAnimated("tree.glb");
        Assert.Equal(new[] { "base", "lamp" }, root.Children.Select(e => e.Name));
        var @base = Assert.IsType<Model>(root.Children[0]);
        var lamp = Assert.IsType<Pivot>(root.Children[1]);
        Assert.Empty(lamp.Children);
        var arm = Assert.IsType<Pivot>(Assert.Single(@base.Children));
        Assert.Equal("arm", arm.Name);
        var hand = Assert.IsType<Model>(Assert.Single(arm.Children));
        Assert.Equal("hand", hand.Name);
        Assert.Empty(hand.Children);

        AssertNear(Vector3.Zero, @base.GetPosition());
        AssertNear(Vector3.One, @base.GetScale());
        AssertNear(Vector3.Zero, lamp.GetPosition());

        // arm location (1, 0, 2) in Blender: glTF (1, 2, 0), Bolt (-1, 2, 0).
        AssertNear(FromBlender(1, 0, 2), arm.GetPosition());
        Assert.Equal(new Vector3(-1, 2, 0), FromBlender(1, 0, 2));
        AssertNear(Vector3.One, arm.GetScale());

        // "arm local +X axis turned to (0.866025, 0.5, 0)": 30 degrees about Blender Z takes +X towards +Y. The
        // same turn in Bolt's space takes Blender's +X (Bolt -X) to Bolt (-0.866025, 0, -0.5), and leaves up
        // (Blender Z, Bolt Y) alone.
        var turn = arm.LocalTform.M;
        AssertNear(FromBlender(0.866025f, 0.5f, 0), (turn * new BVector(-1, 0, 0)).ToNumerics());
        AssertNear(Vector3.UnitY, (turn * new BVector(0, 1, 0)).ToNumerics());

        // hand: scale 0.5 at its parent's place ("hand world position (1, 0, 2)").
        AssertNear(new Vector3(0.5f), hand.GetScale());
        AssertNear(Vector3.Zero, hand.GetPosition());
        AssertNear(FromBlender(1, 0, 2), hand.GetPosition(global: true));

        // Both cubes are 1 x 1 x 1 about their own origin.
        foreach (var cube in new[] { @base, hand })
        {
            var (min, max) = Bounds(cube);
            AssertNear(new Vector3(-0.5f), min);
            AssertNear(new Vector3(0.5f), max);
        }
    }

    // ---------------------------------------------------------------- strip.glb

    /// <summary>A vertex of the strip in Blender (the script's "rest" and "deformed" columns: where Blender's own
    /// evaluated mesh has it at rest, and in the action's last frame).</summary>
    readonly record struct Moved(Vector3 Rest, Vector3 Deformed)
    {
        public Moved(float rx, float ry, float rz, float dx, float dy, float dz)
            : this(FromBlender(rx, ry, rz), FromBlender(dx, dy, dz)) { }
    }

    /// <summary>"strip bend frame 30 row R left/right rest ... deformed ...", rows 6, 9 and 12 (the top).</summary>
    static readonly Moved[] BendAtFrame30 =
    [
        new(-0.25f, 0, 1.5f, -0.25f, -0.379936f, 1.280644f),
        new(0.25f, 0, 1.5f, 0.25f, -0.379936f, 1.280644f),
        new(-0.25f, 0, 2.25f, -0.25f, -1.082532f, 1.625f),
        new(0.25f, 0, 2.25f, 0.25f, -1.082532f, 1.625f),
        new(-0.25f, 0, 3, -0.25f, -1.732051f, 2),
        new(0.25f, 0, 3, 0.25f, -1.732051f, 2),
    ];

    /// <summary>"strip bend frame 10 row R ...": a third of the way, bone2 turned 20 degrees.</summary>
    static readonly Moved[] BendAtFrame10 =
    [
        new(-0.25f, 0, 1.5f, -0.25f, -0.150048f, 1.473542f),
        new(0.25f, 0, 1.5f, 0.25f, -0.150048f, 1.473542f),
        new(-0.25f, 0, 2.25f, -0.25f, -0.427525f, 2.174616f),
        new(0.25f, 0, 2.25f, 0.25f, -0.427525f, 2.174616f),
        new(-0.25f, 0, 3, -0.25f, -0.684040f, 2.879385f),
        new(0.25f, 0, 3, 0.25f, -0.684040f, 2.879385f),
    ];

    /// <summary>"strip twist frame 5 row R ...": a quarter of the way, bone3 turned 22.5 degrees.</summary>
    static readonly Moved[] TwistAtFrame5 =
    [
        new(-0.25f, 0, 1.5f, -0.247667f, -0.011727f, 1.5f),
        new(0.25f, 0, 1.5f, 0.247667f, 0.011727f, 1.5f),
        new(-0.25f, 0, 2.25f, -0.235627f, -0.072257f, 2.25f),
        new(0.25f, 0, 2.25f, 0.235627f, 0.072257f, 2.25f),
        new(-0.25f, 0, 3, -0.232104f, -0.089970f, 3),
        new(0.25f, 0, 3, 0.232104f, 0.089970f, 3),
    ];

    /// <summary>"strip twist frame 20 row R left/right rest ... deformed ...".</summary>
    static readonly Moved[] TwistAtFrame20 =
    [
        new(-0.25f, 0, 1.5f, -0.219356f, -0.030644f, 1.5f),
        new(0.25f, 0, 1.5f, 0.219356f, 0.030644f, 1.5f),
        new(-0.25f, 0, 2.25f, -0.061183f, -0.188817f, 2.25f),
        new(0.25f, 0, 2.25f, 0.061183f, 0.188817f, 2.25f),
        new(-0.25f, 0, 3, -0.014897f, -0.235103f, 3),
        new(0.25f, 0, 3, 0.014897f, 0.235103f, 3),
    ];

    static Model SkinnedModel(Entity root) => Assert.Single(Tree(root).OfType<Model>(), m => LoadedSkin.Of(m) is not null);

    /// <summary>Poses the last frame of <paramref name="sequence"/>: played backwards one-shot, it is posed at its
    /// end at once. <c>SetAnimTime</c> cannot name that frame: as Blitz3D's, it wraps a time equal to the length to
    /// 0.</summary>
    static void PoseEnd(Entity e, int sequence) => Assert.True(e.Animate(3, -1, sequence));

    /// <summary>Where the bone shader draws each vertex of the strip now, in the world: the weighted sum of the
    /// stored vertex through this moment's bone matrices (<see cref="Bones.PoseMatrices"/>), then the model's own
    /// matrix (ClassicShader's <c>animate</c>).</summary>
    static List<Vector3> Drawn(Model model)
    {
        var skin = LoadedSkin.Of(model)!;
        var surface = Assert.Single(model.Surfaces);
        var bones = new Matrix4x4[skin.InverseBind.Count];
        Bones.PoseMatrices(model, skin, null, bones);
        var world = model.WorldTform.ToNumerics();
        var drawn = new List<Vector3>();
        for (var i = 0; i < surface.VertexCount; i++)
        {
            var w = Bones.WeightsOf(skin.Surfaces[0][i]);
            var p = Vector3.Zero;
            foreach (var (bone, weight) in new[] { (w.B0, w.W0), (w.B1, w.W1), (w.B2, w.W2), (w.B3, w.W3) })
                p += weight * Vector3.Transform(surface.GetCoords(i), bones[bone]);
            drawn.Add(Vector3.Transform(p, world));
        }
        return drawn;
    }

    /// <summary>The strip stands in Blender's XZ plane, x from -0.25 to 0.25, z from 0 to 3, 13 rows of two vertices,
    /// facing -Y; bones "bone1", "bone2", "bone3" with heads at (0, 0, 0), (0, 0, 1), (0, 0, 2).</summary>
    [Fact]
    public void The_strip_is_one_skinned_model_on_three_joints_at_rest_where_Blender_has_it()
    {
        var root = LoadAnimated("strip.glb");
        var model = SkinnedModel(root);
        Assert.Equal("strip", model.Name);
        var skin = LoadedSkin.Of(model)!;

        // the model itself, then the skin's joints in the skin's order (the file's: bone1, bone2, bone3)
        Assert.Equal(4, skin.Bones.Count);
        Assert.Same(model, skin.Bones[0]);
        Assert.Equal(new[] { "bone1", "bone2", "bone3" }, skin.Bones.Skip(1).Select(b => b.Name));
        for (var k = 1; k <= 3; k++)
        {
            Assert.IsType<Pivot>(skin.Bones[k]);
            AssertNear(FromBlender(0, 0, k - 1), skin.Bones[k].GetPosition(global: true));   // the bone's head
        }

        // At rest every vertex is drawn where Blender's undeformed mesh has it: 13 rows of two, facing Blender -Y,
        // which is Bolt +Z.
        var surface = Assert.Single(model.Surfaces);
        var expected = new List<Vector3>();
        for (var row = 0; row <= 12; row++)
        {
            expected.Add(FromBlender(-0.25f, 0, 3f * row / 12));
            expected.Add(FromBlender(0.25f, 0, 3f * row / 12));
        }
        var drawn = Drawn(model);
        foreach (var p in expected) Assert.Contains(drawn, d => Vector3.Distance(d, p) <= 1e-4f);
        foreach (var d in drawn) Assert.Contains(expected, p => Vector3.Distance(d, p) <= 1e-4f);
        for (var i = 0; i < surface.VertexCount; i++) AssertNear(Vector3.UnitZ, surface.GetNormal(i));
        for (var t = 0; t < surface.TriangleCount; t++)
        {
            Vector3 a = drawn[surface.TriangleVertex(t, 0)], b = drawn[surface.TriangleVertex(t, 1)], c = drawn[surface.TriangleVertex(t, 2)];
            AssertNear(Vector3.UnitZ, Vector3.Normalize(Vector3.Cross(b - a, c - a)));
        }
    }

    /// <summary>"strip.glb: animation bend last key at 0.5 s = frame 30", "animation twist last key at 0.333333 s =
    /// frame 20", in that order in the file; Blender's actions run over frames 0 to 30 and 0 to 20 at 60 frames a
    /// second, and one second of glTF is 60 Bolt frames.</summary>
    [Fact]
    public void The_two_actions_are_two_sequences_in_file_order_with_Blenders_lengths()
    {
        var root = LoadAnimated("strip.glb");
        Assert.Equal(2, root.AnimSeqCount);
        root.SetAnimTime(0, 0);
        Assert.Equal(30, root.AnimLength);
        root.SetAnimTime(0, 1);
        Assert.Equal(20, root.AnimLength);
    }

    /// <summary>
    /// "bend": bone2 turns 60 degrees about Blender X by frame 30. Blender: "bend frame 30 bone2 head (0, 0, 1) tail
    /// (0, -0.866025, 1.5)", "bone3 head (0, -0.866025, 1.5) tail (0, -1.732051, 2)": the strip bends towards
    /// Blender -Y, its front, which is Bolt +Z. The vertices are where Blender's own evaluated mesh has them
    /// (<see cref="BendAtFrame30"/>); the top row, (x, 0, 3) at rest, is also where a 60 degree turn about bone2's
    /// head puts it by hand: 2 above the head, so (x, -2 sin 60, 1 + 2 cos 60) = (x, -1.732051, 2).
    /// </summary>
    [Fact]
    public void Bend_at_frame_30_puts_the_strip_where_Blender_puts_it()
    {
        var root = LoadAnimated("strip.glb");
        var model = SkinnedModel(root);
        var rest = Drawn(model);
        PoseEnd(root, 0);
        Assert.Equal(30, root.AnimTime);

        AssertNear(FromBlender(0, 0, 0), root.FindByName("bone1")!.GetPosition(global: true), 1e-3f);
        AssertNear(FromBlender(0, 0, 1), root.FindByName("bone2")!.GetPosition(global: true), 1e-3f);
        AssertNear(FromBlender(0, -0.866025f, 1.5f), root.FindByName("bone3")!.GetPosition(global: true), 1e-3f);

        AssertMoved(BendAtFrame30, rest, Drawn(model));
        foreach (var x in new[] { -0.25f, 0.25f })
            Assert.Contains(BendAtFrame30, m => m.Rest == FromBlender(x, 0, 3)
                && Vector3.Distance(m.Deformed, FromBlender(x, -2 * MathF.Sin(MathF.PI / 3), 1 + 2 * MathF.Cos(MathF.PI / 3))) <= 1e-5f);
    }

    /// <summary>
    /// "twist": bone3 turns 90 degrees about its own length (Blender Z) by frame 20; no bone's head moves. The
    /// vertices are where Blender's own evaluated mesh has them (<see cref="TwistAtFrame20"/>): the left edge
    /// (Blender -X, Bolt +X) comes forward (Blender -Y, Bolt +Z).
    /// </summary>
    [Fact]
    public void Twist_at_frame_20_puts_the_strip_where_Blender_puts_it()
    {
        var root = LoadAnimated("strip.glb");
        var model = SkinnedModel(root);
        var rest = Drawn(model);
        PoseEnd(root, 1);
        Assert.Equal(20, root.AnimTime);

        for (var k = 1; k <= 3; k++)
            AssertNear(FromBlender(0, 0, k - 1), root.FindByName($"bone{k}")!.GetPosition(global: true), 1e-3f);
        AssertMoved(TwistAtFrame20, rest, Drawn(model));
    }

    /// <summary>
    /// A Blender frame is a Bolt frame (the scene runs at 60 frames a second, and a second of glTF is 60 Bolt
    /// frames): part of the way through each action (<c>SetAnimTime</c>), the strip is where Blender's own evaluated
    /// mesh has it at that frame (<see cref="BendAtFrame10"/>, <see cref="TwistAtFrame5"/>). "bend frame 10 bone3
    /// head (0, -0.342020, 1.939693)": bone2 has turned 20 of its 60 degrees.
    /// </summary>
    [Fact]
    public void Part_way_through_each_action_the_strip_is_where_Blender_has_it_at_that_frame()
    {
        var root = LoadAnimated("strip.glb");
        var model = SkinnedModel(root);
        var rest = Drawn(model);

        root.SetAnimTime(10, 0);
        AssertNear(FromBlender(0, -0.342020f, 1.939693f), root.FindByName("bone3")!.GetPosition(global: true), 1e-3f);
        AssertMoved(BendAtFrame10, rest, Drawn(model));

        root.SetAnimTime(5, 1);
        AssertNear(FromBlender(0, 0, 2), root.FindByName("bone3")!.GetPosition(global: true), 1e-3f);
        AssertMoved(TwistAtFrame5, rest, Drawn(model));
    }

    /// <summary>After a sequence that moved a bone, the other sequence's first frame has the strip at rest again
    /// (Blender's actions each start from the rest pose).</summary>
    [Fact]
    public void Each_sequence_starts_from_rest()
    {
        var root = LoadAnimated("strip.glb");
        var model = SkinnedModel(root);
        var rest = Drawn(model);
        PoseEnd(root, 0);
        Assert.Contains(rest.Zip(Drawn(model)), p => Vector3.Distance(p.First, p.Second) > 1);
        root.SetAnimTime(0, 1);
        foreach (var (before, after) in rest.Zip(Drawn(model))) AssertNear(before, after, 1e-3f);
        PoseEnd(root, 1);
        Assert.Contains(rest.Zip(Drawn(model)), p => Vector3.Distance(p.First, p.Second) > 0.1f);
        root.SetAnimTime(0, 0);
        foreach (var (before, after) in rest.Zip(Drawn(model))) AssertNear(before, after, 1e-3f);
    }

    /// <summary>Every vertex that was drawn at a row's <see cref="Moved.Rest"/> (at least one: the loader may have
    /// split a vertex) is now drawn at its <see cref="Moved.Deformed"/>, within 1e-3.</summary>
    static void AssertMoved(Moved[] table, List<Vector3> rest, List<Vector3> now)
    {
        foreach (var moved in table)
        {
            var which = Enumerable.Range(0, rest.Count).Where(i => Vector3.Distance(rest[i], moved.Rest) <= 1e-4f).ToList();
            Assert.NotEmpty(which);
            foreach (var i in which) AssertNear(moved.Deformed, now[i], 1e-3f);
        }
    }
}

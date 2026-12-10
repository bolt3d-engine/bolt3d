using System.Numerics;
using Bolt.Scene;
using Bolt.Scene.Animation;
using Bolt.Scene.Geom;
using Bolt.Scene.Loading;
using Xunit.Abstractions;

namespace Bolt.Tests.Scene.Loading;

/// <summary>
/// glTF skins (<see cref="GltfSkins"/>): a skinned mesh node becomes a model with a <see cref="LoadedSkin"/> and an
/// animator over itself and its joints. The fixture is a strip bent by three joints, written in glTF's right-handed
/// space; what is expected of it is worked out here with plain System.Numerics from glTF's own formula (a vertex is
/// the weighted sum of <c>position x inverse bind x joint world</c>), in glTF's space, and only then mirrored in X,
/// so that the tests do not check the loader's conversion with itself. Headless.
/// </summary>
public sealed class GltfSkinTests(ITestOutputHelper output) : IDisposable
{
    readonly World _world = new();
    readonly string _temp = Path.Combine(Path.GetTempPath(), "bolt-gltf-skin-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        _world.Dispose();
        try { Directory.Delete(_temp, true); } catch (IOException) { } catch (UnauthorizedAccessException) { }
    }

    // ---------------------------------------------------------------- the fixture

    /// <summary>How the strip is written; the defaults are the plain strip.</summary>
    internal sealed class StripOptions
    {
        /// <summary>The mesh node's own scale.</summary>
        public Vector3 MeshScale = Vector3.One;

        /// <summary>The mesh node under a parent translated (5, 0, 0) and scaled 0.01.</summary>
        public bool Held;

        /// <summary>The scale of a node above the root joint (1: no such node).</summary>
        public float ArmatureScale = 1;

        /// <summary>Joints in the skin: the three of the chain, then loose ones at the origin.</summary>
        public int JointCount = 3;

        public bool Normals = true;

        /// <summary>False: the skin has no inverse bind matrices.</summary>
        public bool InverseBindWritten = true;

        /// <summary>The vertices are in the mesh node's own space and every inverse bind matrix takes them through
        /// the mesh node's world transform first, as exporters that keep a mesh's own transform write it.</summary>
        public bool BindThroughMesh;

        /// <summary>What every inverse bind matrix takes a vertex through first (a mesh transform kept in the
        /// inverse binds, as real exports have it).</summary>
        public Matrix4x4 Bind = Matrix4x4.Identity;

        /// <summary>The same for one joint at a time: joints that differ make a rest pose that is not the bind
        /// pose.</summary>
        public Func<int, Matrix4x4>? BindOfJoint;

        /// <summary>How far each joint of the chain is from the one before, in its parent's space.</summary>
        public float JointStep = 1;

        /// <summary>j0 at (1, 0, 0) and turned about Y, j1 and j2 offset in X and Z too, j1 turned about X: nothing
        /// in the inverse bind matrices is then the same mirrored in X.</summary>
        public bool Skewed;

        /// <summary>A second primitive in the mesh: a triangle without joints or weights (vertices 8 to 10).</summary>
        public bool Loose;

        /// <summary>Changes the joints and weights (four a vertex) before they are written.</summary>
        public Action<ushort[], float[]>? Influences;

        /// <summary>Changes the strip's attributes before the mesh is written.</summary>
        public Action<GltfWriter, Dictionary<string, int>>? Attributes;
    }

    /// <summary>A written strip and what the tests need to know of it, all in glTF's space; matrices the
    /// System.Numerics way (a point is <c>Vector3.Transform(p, m)</c>).</summary>
    internal sealed class Strip
    {
        public readonly GltfWriter W = new();
        public Vector3[] Positions = [];
        public ushort[] Joints = [];
        public float[] Weights = [];
        public Matrix4x4[] JointWorld = [];
        public Vector3[] JointTranslation = [];
        public Quaternion[] JointRotation = [];
        public Matrix4x4 ArmatureWorld;
        public Matrix4x4[] InverseBind = [];
        public Matrix4x4 MeshWorld;
    }

    static readonly Vector3[] LoosePositions = [new(2, 0, 0), new(3, 0, 0), new(2, 1, 0)];

    /// <summary>The strip: joints j0, j1, j2 in a chain along +Y at heights 0, 1, 2; four rows of two vertices at
    /// y = 0, 1, 2, 3 and x = -0.25, +0.25, facing +Z; rows 0 and 3 on one joint, rows 1 and 2 half on each of the two
    /// nearest; every inverse bind matrix the inverse of its joint's rest world matrix. The mesh node ("skinned")
    /// is written before the joints and is no ancestor of them. <c>TEXCOORD_0.x</c> is the vertex's number.</summary>
    internal static Strip Make(StripOptions? options = null)
    {
        var o = options ?? new StripOptions();
        var s = new Strip();
        var w = s.W;

        var holder = o.Held ? w.AddNode("holder", t: new Vector3(5, 0, 0), s: new Vector3(0.01f)) : -1;
        var meshNode = w.AddNode("skinned", holder, s: o.MeshScale == Vector3.One ? null : o.MeshScale);
        s.MeshWorld = Matrix4x4.CreateScale(o.MeshScale)
                      * (o.Held ? Matrix4x4.CreateScale(0.01f) * Matrix4x4.CreateTranslation(5, 0, 0) : Matrix4x4.Identity);

        var armature = o.ArmatureScale == 1 ? -1 : w.AddNode("armature", s: new Vector3(o.ArmatureScale));
        var joints = new int[o.JointCount];
        s.ArmatureWorld = Matrix4x4.CreateScale(o.ArmatureScale);
        s.JointTranslation = new Vector3[o.JointCount];
        s.JointRotation = new Quaternion[o.JointCount];
        for (var k = 0; k < o.JointCount; k++)
        {
            Vector3? t = null;
            Quaternion? r = null;
            if (k == 0 && o.Skewed)
                (t, r) = (new Vector3(1, 0, 0), Quaternion.CreateFromAxisAngle(Vector3.UnitY, 0.7f));
            else if (k is 1 or 2)
                t = o.Skewed ? new Vector3(0.3f, o.JointStep, 0.2f) : new Vector3(0, o.JointStep, 0);
            if (k == 1 && o.Skewed)
                r = Quaternion.CreateFromAxisAngle(Vector3.UnitX, -0.4f);
            joints[k] = w.AddNode(k < 3 ? "j" + k : "extra" + k, k == 0 ? armature : k < 3 ? joints[k - 1] : -1, t: t, r: r);
            s.JointTranslation[k] = t ?? Vector3.Zero;
            s.JointRotation[k] = r ?? Quaternion.Identity;
        }
        s.JointWorld = JointWorlds(s);

        s.Positions = new Vector3[8];
        s.Joints = new ushort[32];
        s.Weights = new float[32];
        for (var row = 0; row < 4; row++)
            for (var side = 0; side < 2; side++)
            {
                var i = 2 * row + side;
                s.Positions[i] = new Vector3(side == 0 ? -0.25f : 0.25f, row, 0);
                var (a, b) = row switch { 0 => (0, -1), 1 => (0, 1), 2 => (1, 2), _ => (2, -1) };
                s.Joints[4 * i] = (ushort)a;
                s.Weights[4 * i] = b < 0 ? 1 : 0.5f;
                if (b >= 0)
                {
                    s.Joints[4 * i + 1] = (ushort)b;
                    s.Weights[4 * i + 1] = 0.5f;
                }
            }
        o.Influences?.Invoke(s.Joints, s.Weights);

        s.InverseBind = new Matrix4x4[o.JointCount];
        for (var k = 0; k < o.JointCount; k++)
        {
            Assert.True(Matrix4x4.Invert(s.JointWorld[k], out var inverse));
            s.InverseBind[k] = (o.BindOfJoint?.Invoke(k) ?? (o.BindThroughMesh ? s.MeshWorld : o.Bind)) * inverse;
        }

        Dictionary<string, int> Attributes(Vector3[] positions, int firstNumber)
        {
            var numbers = positions.Select((_, i) => new Vector2(firstNumber + i, 0)).ToArray();
            var attributes = new Dictionary<string, int>
            {
                ["POSITION"] = w.AddAccessor<Vector3>(positions, "VEC3", GltfWriter.Float),
                ["TEXCOORD_0"] = w.AddAccessor<Vector2>(numbers, "VEC2", GltfWriter.Float),
            };
            if (o.Normals)
                attributes["NORMAL"] = w.AddAccessor<Vector3>([.. Enumerable.Repeat(Vector3.UnitZ, positions.Length)], "VEC3", GltfWriter.Float);
            return attributes;
        }

        var strip = Attributes(s.Positions, 0);
        strip["JOINTS_0"] = w.AddAccessor<ushort>(s.Joints, "VEC4", GltfWriter.UnsignedShort);
        strip["WEIGHTS_0"] = w.AddAccessor<float>(s.Weights, "VEC4", GltfWriter.Float);
        o.Attributes?.Invoke(w, strip);
        // counter-clockwise seen from +Z: the front faces +Z
        ushort[] indices = [0, 1, 2, 1, 3, 2, 2, 3, 4, 3, 5, 4, 4, 5, 6, 5, 7, 6];
        var primitives = new List<GltfWriter.Primitive>
        {
            new(strip, w.AddAccessor<ushort>(indices, "SCALAR", GltfWriter.UnsignedShort)),
        };
        if (o.Loose)
            primitives.Add(new GltfWriter.Primitive(Attributes(LoosePositions, 8),
                w.AddAccessor<ushort>([0, 1, 2], "SCALAR", GltfWriter.UnsignedShort)));

        var skin = w.AddSkin(joints, o.InverseBindWritten ? s.InverseBind : null);
        w.SetMesh(meshNode, w.AddMesh([.. primitives]), skin);
        return s;
    }

    /// <summary>The world matrix of every joint of the strip, in glTF's space, from what was written for the nodes:
    /// at rest, or <paramref name="bent"/>: j1's rotation replaced by a quarter turn about Z, clockwise seen from +Z
    /// (what <see cref="TurnQuarterAboutZ"/> does to its entity, seen in glTF's space).</summary>
    static Matrix4x4[] JointWorlds(Strip s, bool bent = false)
    {
        var world = new Matrix4x4[s.JointTranslation.Length];
        for (var k = 0; k < world.Length; k++)
        {
            var rotation = bent && k == 1 ? Quaternion.CreateFromAxisAngle(Vector3.UnitZ, -MathF.PI / 2) : s.JointRotation[k];
            var local = Matrix4x4.CreateFromQuaternion(rotation) * Matrix4x4.CreateTranslation(s.JointTranslation[k]);
            world[k] = k == 0 ? local * s.ArmatureWorld : k < 3 ? local * world[k - 1] : local;
        }
        return world;
    }

    /// <summary>glTF's formula for vertex <paramref name="i"/> of the strip with its joints at
    /// <paramref name="jointWorld"/>, in glTF's space.</summary>
    static Vector3 GltfPosition(Strip s, int i, Matrix4x4[] jointWorld)
    {
        var sum = Vector3.Zero;
        for (var slot = 0; slot < 4; slot++)
        {
            var weight = s.Weights[4 * i + slot];
            var joint = s.Joints[4 * i + slot];
            if (weight != 0)
                sum += weight * Vector3.Transform(s.Positions[i], s.InverseBind[joint] * jointWorld[joint]);
        }
        return sum;
    }

    /// <summary>The mirror, written out here so that the tests do not check <see cref="GltfSpace"/> with itself.</summary>
    static Vector3 Mirror(Vector3 v) => new(-v.X, v.Y, v.Z);

    // ---------------------------------------------------------------- loading and looking

    Entity Load(Strip s, string name = "strip") =>
        ModelLoader.LoadAnimated(_world, s.W.WriteGltf(_temp, name)) ?? throw new Xunit.Sdk.XunitException(name + " did not load");

    /// <summary>The file is refused: null, exactly one problem sentence (returned), nothing left in the world.</summary>
    string Refused(Strip s, string name)
    {
        using var failures = new LoaderFailures();
        using var problems = new LoaderProblems();
        Assert.Null(ModelLoader.LoadAnimated(_world, s.W.WriteGltf(_temp, name)));
        Assert.Empty(_world.Entities);
        failures.AssertNone();
        var sentence = Assert.Single(problems.Seen);
        output.WriteLine(sentence);
        return sentence;
    }

    static Model Skinned(Entity root) => Assert.IsType<Model>(root.FindByName("skinned"));

    /// <summary>A vertex of the one surface as it is shown: the number the file gave it, where it is in the world
    /// and where its normal points there.</summary>
    readonly record struct Shown(int Number, Vector3 Position, Vector3 Normal);

    static int Number(Surface surface, int i) => (int)MathF.Round(surface.GetTexCoords(i).X);

    /// <summary>The world matrix of <paramref name="model"/> and the matrix its normals are turned by (the inverse
    /// transpose, as the renderer's <c>uNormalMatrix</c>).</summary>
    static (Matrix4x4 World, Matrix4x4 Normal) WorldOf(Model model)
    {
        var world = model.WorldTform.ToNumerics();
        Assert.True(Matrix4x4.Invert(world, out var inverse));
        return (world, Matrix4x4.Transpose(inverse));
    }

    /// <summary>The model's vertices as the bone shader draws them (ClassicShader's <c>animate</c>): position and
    /// normal summed over the vertex's bones with this moment's bone matrices, then the model's world matrix.</summary>
    static List<Shown> DrawnSkinned(Model model)
    {
        var skin = LoadedSkin.Of(model)!;
        var surface = Assert.Single(model.Surfaces);
        var bones = new Matrix4x4[skin.InverseBind.Count];
        Bones.PoseMatrices(model, skin, null, bones);
        var (world, normalMatrix) = WorldOf(model);
        var shown = new List<Shown>();
        for (var i = 0; i < surface.VertexCount; i++)
        {
            var w = Bones.WeightsOf(skin.Surfaces[0][i]);
            Vector3 p = Vector3.Zero, n = Vector3.Zero;
            foreach (var (bone, weight) in new[] { (w.B0, w.W0), (w.B1, w.W1), (w.B2, w.W2), (w.B3, w.W3) })
            {
                p += weight * Vector3.Transform(surface.GetCoords(i), bones[bone]);
                n += weight * Vector3.TransformNormal(surface.GetNormal(i), bones[bone]);
            }
            shown.Add(new Shown(Number(surface, i), Vector3.Transform(p, world), Vector3.Normalize(Vector3.TransformNormal(n, normalMatrix))));
        }
        return shown;
    }

    /// <summary>The model's vertices as they are drawn without bones: as stored, by the model's world matrix.</summary>
    static List<Shown> DrawnUnskinned(Model model)
    {
        var surface = Assert.Single(model.Surfaces);
        var (world, normalMatrix) = WorldOf(model);
        return [.. Enumerable.Range(0, surface.VertexCount).Select(i => new Shown(Number(surface, i),
            Vector3.Transform(surface.GetCoords(i), world),
            Vector3.Normalize(Vector3.TransformNormal(surface.GetNormal(i), normalMatrix))))];
    }

    /// <summary>The side each triangle's front is on when its corners are at <paramref name="shown"/>, by the
    /// engine's rule (the cross product its own <c>UpdateNormals</c> forms).</summary>
    static List<Vector3> Fronts(Model model, List<Shown> shown)
    {
        var surface = Assert.Single(model.Surfaces);
        var fronts = new List<Vector3>();
        for (var t = 0; t < surface.TriangleCount; t++)
        {
            Vector3 a = shown[surface.TriangleVertex(t, 0)].Position, b = shown[surface.TriangleVertex(t, 1)].Position,
                c = shown[surface.TriangleVertex(t, 2)].Position;
            fronts.Add(Vector3.Normalize(Vector3.Cross(b - a, c - a)));
        }
        return fronts;
    }

    static void AssertNear(Vector3 expected, Vector3 actual, float tolerance = 1e-4f) =>
        Assert.True(Vector3.Distance(expected, actual) <= tolerance, $"expected {expected}, got {actual}");

    /// <summary>Every vertex of the strip is shown where glTF's formula puts it with the joints at
    /// <paramref name="jointWorld"/> (mirrored), each exactly once.</summary>
    static void AssertStripAt(Strip s, Matrix4x4[] jointWorld, List<Shown> shown, float tolerance = 1e-4f)
    {
        Assert.Equal(Enumerable.Range(0, 8), shown.Select(v => v.Number).Where(n => n < 8).Order());
        foreach (var v in shown.Where(v => v.Number < 8))
            AssertNear(Mirror(GltfPosition(s, v.Number, jointWorld)), v.Position, tolerance);
    }

    /// <summary>Every face and every normal shown faces +Z: the side the file's strip faces, which the mirror in X
    /// leaves where it is.</summary>
    static void AssertFacesFront(Model model, List<Shown> shown)
    {
        Assert.All(Fronts(model, shown), front => AssertNear(Vector3.UnitZ, front));
        Assert.All(shown, v => AssertNear(Vector3.UnitZ, v.Normal));
    }

    static Matrix4x4[] PoseOf(Model model)
    {
        var skin = LoadedSkin.Of(model)!;
        var bones = new Matrix4x4[skin.InverseBind.Count];
        Bones.PoseMatrices(model, skin, null, bones);
        return bones;
    }

    /// <summary>Gives <paramref name="joint"/> the rotation of a quarter turn about Z that takes its parent's X axis
    /// to its +Y, in the engine's space (asserted): mirrored in X, that is the quarter turn the other way in glTF's
    /// space.</summary>
    static void TurnQuarterAboutZ(Entity joint)
    {
        joint.SetLocalRotation(BQuat.FromNumerics(Quaternion.CreateFromAxisAngle(Vector3.UnitZ, MathF.PI / 2)));
        AssertNear(Vector3.UnitY, (joint.LocalTform.M * new BVector(1, 0, 0)).ToNumerics());
    }

    // ---------------------------------------------------------------- the skin as loaded

    [Fact]
    public void Skin_BonesWeightsAndInverseBind()
    {
        using var failures = new LoaderFailures();
        using var problems = new LoaderProblems();
        var root = Load(Make());
        failures.AssertNone();
        Assert.Empty(problems.Seen);

        var model = Skinned(root);
        var skin = LoadedSkin.Of(model);
        Assert.NotNull(skin);
        Entity[] bones = [model, root.FindByName("j0")!, root.FindByName("j1")!, root.FindByName("j2")!];
        Assert.Equal(bones, skin.Bones);
        Assert.IsType<Pivot>(bones[1]);
        Assert.Same(root, model.Parent);   // the mesh node is no ancestor of its joints
        Assert.Same(root, bones[1].Parent);

        // an animator over the bones with one empty sequence, so that a copy gets its own bones
        Assert.NotNull(model.Animator);
        Assert.Equal(bones, model.Animator.Objects);
        Assert.Equal(1, model.Animator.SequenceCount);
        Assert.Equal(0, model.Animator.AnimLen);
        Assert.Null(LoadedSkin.Of(Assert.IsType<Model>(root)));

        // the model sits at the origin: each inverse bind undoes its joint's rest transform
        Assert.Equal(4, skin.InverseBind.Count);
        Assert.True(skin.InverseBind[0].EpsilonEquals(BTransform.Identity));
        for (var k = 1; k < 4; k++)
            Assert.True((bones[k].WorldTform * skin.InverseBind[k]).EpsilonEquals(BTransform.Identity), $"bone {k}");

        var surface = Assert.Single(model.Surfaces);
        var loaded = Assert.Single(skin.Surfaces);
        Assert.Equal(8, loaded.Length);
        for (var i = 0; i < surface.VertexCount; i++)
        {
            var expected = (Number(surface, i) / 2) switch
            {
                0 => new LoadedVertexBones(1, 255, 255, 255, 1, 0, 0, 0),
                1 => new LoadedVertexBones(1, 2, 255, 255, 0.5f, 0.5f, 0, 0),
                2 => new LoadedVertexBones(2, 3, 255, 255, 0.5f, 0.5f, 0, 0),
                _ => new LoadedVertexBones(3, 255, 255, 255, 1, 0, 0, 0),
            };
            Assert.Equal(expected, loaded[i]);
        }
    }

    [Fact]
    public void Skin_WithoutInverseBindMatrices_TheyAreIdentity()
    {
        using var failures = new LoaderFailures();
        var skin = LoadedSkin.Of(Skinned(Load(Make(new StripOptions { InverseBindWritten = false }))))!;
        failures.AssertNone();
        Assert.All(skin.InverseBind, inverseBind => Assert.True(inverseBind.EpsilonEquals(BTransform.Identity)));
    }

    [Fact]
    public void Skin_AtRest_DrawsTheBindPose()
    {
        using var failures = new LoaderFailures();
        var s = Make();
        var model = Skinned(Load(s));
        failures.AssertNone();

        var shown = DrawnSkinned(model);
        AssertStripAt(s, s.JointWorld, shown);
        foreach (var v in shown)
            AssertNear(Mirror(s.Positions[v.Number]), v.Position);
        AssertFacesFront(model, shown);
    }

    [Fact]
    public void Skin_JointRotated_MatchesTheGltfFormula()
    {
        using var failures = new LoaderFailures();
        var s = Make();
        var root = Load(s);
        failures.AssertNone();
        TurnQuarterAboutZ(root.FindByName("j1")!);

        // the same in glTF's space: j1 turned a quarter the other way about Z, in place; j2 follows it
        var jointWorld = JointWorlds(s, bent: true);

        var shown = DrawnSkinned(Skinned(root));
        AssertStripAt(s, jointWorld, shown);
        // the tip, by hand: (0.25, 3, 0) is 2 above j1 and 0.25 to its +X; turned clockwise about j1 at (0, 1, 0) it
        // is at (2, 0.75, 0) in glTF's space, (-2, 0.75, 0) in the engine's
        AssertNear(new Vector3(-2, 0.75f, 0), shown.Single(v => v.Number == 7).Position);
        AssertNear(new Vector3(0.25f, 0, 0), shown.Single(v => v.Number == 0).Position);   // on j0 alone: not moved
    }

    [Fact]
    public void Skin_MeshNodeMovedAndScaled_SameWorldPositionsAndBoxAtTheModel()
    {
        using var failures = new LoaderFailures();
        var s = Make(new StripOptions { Held = true, ArmatureScale = 100 });
        var root = Load(s);
        failures.AssertNone();
        var model = Skinned(root);
        AssertNear(new Vector3(-5, 0, 0), model.WorldTform.V.ToNumerics());
        AssertNear(new Vector3(0, 200, 0), root.FindByName("j2")!.WorldTform.V.ToNumerics());

        // drawn where the joints put it, whatever the mesh node's own transform
        var shown = DrawnSkinned(model);
        AssertStripAt(s, s.JointWorld, shown);
        foreach (var v in shown)
            AssertNear(Mirror(s.Positions[v.Number]), v.Position);
        AssertFacesFront(model, shown);

        // and stored so that the model's own transform puts the vertices in the bind pose: the box, picks and
        // culling are where the model is drawn
        var stored = DrawnUnskinned(model);
        foreach (var v in stored)
            AssertNear(Mirror(s.Positions[v.Number]), v.Position);
        AssertFacesFront(model, stored);
        Assert.True(LoadedSkin.Of(model)!.InverseBind[0].EpsilonEquals(BTransform.Identity));

        // bent, it still follows glTF's formula
        TurnQuarterAboutZ(root.FindByName("j1")!);
        var jointWorld = JointWorlds(s, bent: true);
        AssertStripAt(s, jointWorld, DrawnSkinned(model));
    }

    [Fact]
    public void Skin_Copy_BendsByItsOwnBones()
    {
        using var failures = new LoaderFailures();
        var root = Load(Make());
        failures.AssertNone();
        var rest = PoseOf(Skinned(root));

        var copy1 = root.Copy();
        var copy2 = root.Copy();
        Model model1 = Skinned(copy1), model2 = Skinned(copy2);
        Assert.Same(LoadedSkin.Of(Skinned(root)), LoadedSkin.Of(model1));
        Assert.Equal(new Entity?[] { model1, copy1.FindByName("j0"), copy1.FindByName("j1"), copy1.FindByName("j2") },
            model1.Animator!.Objects);
        Assert.Equal(new Entity?[] { model2, copy2.FindByName("j0"), copy2.FindByName("j1"), copy2.FindByName("j2") },
            model2.Animator!.Objects);

        TurnQuarterAboutZ(copy1.FindByName("j1")!);
        Assert.NotEqual(rest, PoseOf(model1));
        Assert.Equal(rest, PoseOf(model2));
        Assert.Equal(rest, PoseOf(Skinned(root)));
    }

    /// <summary>The model is moved, the joints are not: what hangs on joints stays, what has no joint goes with the
    /// model.</summary>
    static void AssertFollowsTheModel(Model model, Func<int, bool> hasNoJoints)
    {
        var skin = LoadedSkin.Of(model)!;
        var surface = Assert.Single(model.Surfaces);
        for (var i = 0; i < surface.VertexCount; i++)
            Assert.Equal(hasNoJoints(Number(surface, i)), skin.Surfaces[0][i] == LoadedVertexBones.Empty);

        var before = DrawnSkinned(model);
        model.Translate(0, 0, 7, global: true);
        var after = DrawnSkinned(model);
        for (var i = 0; i < before.Count; i++)
            AssertNear(before[i].Position + (hasNoJoints(before[i].Number) ? new Vector3(0, 0, 7) : Vector3.Zero), after[i].Position);
    }

    [Fact]
    public void Skin_PrimitiveWithoutJoints_FollowsTheModel()
    {
        using var failures = new LoaderFailures();
        using var problems = new LoaderProblems();
        var s = Make(new StripOptions { Loose = true });
        var model = Skinned(Load(s));
        failures.AssertNone();
        Assert.Empty(problems.Seen);

        var shown = DrawnSkinned(model);
        Assert.Equal(11, shown.Count);
        AssertStripAt(s, s.JointWorld, shown);
        foreach (var v in shown.Where(v => v.Number >= 8))
            AssertNear(Mirror(LoosePositions[v.Number - 8]), v.Position);
        AssertFollowsTheModel(model, number => number >= 8);
    }

    [Fact]
    public void Skin_ZeroWeights_FollowTheModel()
    {
        using var failures = new LoaderFailures();
        // vertex 5 has no weight at all; its joint numbers are then not looked at
        var s = Make(new StripOptions
        {
            Influences = (joints, weights) =>
            {
                Array.Clear(weights, 20, 4);
                Array.Fill(joints, (ushort)9, 20, 4);
            },
        });
        var model = Skinned(Load(s));
        failures.AssertNone();
        AssertFollowsTheModel(model, number => number == 5);
    }

    [Fact]
    public void Skin_UnsortedWeights_AreSortedAndNormalised()
    {
        using var failures = new LoaderFailures();
        var s = Make(new StripOptions
        {
            Influences = (joints, weights) =>
            {
                new ushort[] { 0, 1, 2, 2 }.CopyTo(joints, 0);
                new[] { 0.1f, 0.6f, 0, 0.1f }.CopyTo(weights, 0);
            },
        });
        var model = Skinned(Load(s));
        failures.AssertNone();

        var surface = Assert.Single(model.Surfaces);
        var at = Enumerable.Range(0, surface.VertexCount).Single(i => Number(surface, i) == 0);
        var bones = LoadedSkin.Of(model)!.Surfaces[0][at];
        // 0.6 first; the two of 0.1 in the file's order; the slot of weight 0 dropped
        Assert.Equal((2, 1, 3, 255), (bones.B0, bones.B1, bones.B2, bones.B3));
        Assert.Equal(0.75f, bones.W0, 6);
        Assert.Equal(0.125f, bones.W1, 6);
        Assert.Equal(0.125f, bones.W2, 6);
        Assert.Equal(0, bones.W3);
    }

    [Fact]
    public void Skin_LoadMesh_IsTheBindPose_NoSkin()
    {
        using var failures = new LoaderFailures();
        using var problems = new LoaderProblems();
        var s = Make(new StripOptions { Held = true, ArmatureScale = 100 });
        var collapsed = ModelLoader.Load(_world, s.W.WriteGltf(_temp, "strip"));
        failures.AssertNone();
        Assert.Empty(problems.Seen);
        Assert.NotNull(collapsed);
        Assert.Null(LoadedSkin.Of(collapsed));
        Assert.Null(collapsed.Animator);
        Assert.Same(collapsed, Assert.Single(_world.Entities));

        var shown = DrawnUnskinned(collapsed);
        Assert.Equal(8, shown.Count);
        foreach (var v in shown)
            AssertNear(Mirror(s.Positions[v.Number]), v.Position);
        AssertFacesFront(collapsed, shown);
    }

    // ---------------------------------------------------------------- too many joints

    /// <summary>A skin of too many joints in a file refused later, by a broken animation: one sentence, the reason
    /// the file is refused (the skin's sentence is held until the read succeeds).</summary>
    [Fact]
    public void Skin_TooManyJoints_InARefusedFile_GivesOnlyTheRefusal()
    {
        var s = Make(new StripOptions { JointCount = 300, Held = true });
        s.W.AddAnimation("broken", new GltfWriter.Channel(0, "translation", [0, 1], [0, 0, 0, float.NaN, 0, 0]));
        Assert.DoesNotContain("300", Refused(s, "refused"));
    }

    [Fact]
    public void Skin_TooManyJoints()
    {
        using var failures = new LoaderFailures();

        // more than a vertex can name: no skin, the mesh in its bind pose where the model is
        var s = Make(new StripOptions { JointCount = 300, Held = true });
        using (var problems = new LoaderProblems())
        {
            var model = Skinned(Load(s, "300"));
            output.WriteLine(Assert.Single(problems.Seen));
            Assert.Contains("300", problems.Seen[0]);
            Assert.Null(LoadedSkin.Of(model));
            Assert.Null(model.Animator);
            var shown = DrawnUnskinned(model);
            foreach (var v in shown)
                AssertNear(Mirror(s.Positions[v.Number]), v.Position);
            AssertFacesFront(model, shown);
        }

        // more than are drawn: the skin is there; a surface that uses a joint past the limit is drawn without bones
        s = Make(new StripOptions { JointCount = 200, Held = true, Influences = (joints, _) => joints[28] = joints[24] = 199 });
        using (var problems = new LoaderProblems())
        {
            var root = Load(s, "200");
            var model = Skinned(root);
            output.WriteLine(Assert.Single(problems.Seen));
            Assert.Contains("200", problems.Seen[0]);
            var skin = LoadedSkin.Of(model);
            Assert.NotNull(skin);
            Assert.Equal(201, skin.Bones.Count);
            Assert.Same(root.FindByName("extra199"), skin.Bones[200]);
            Assert.Equal(201, model.Animator!.Objects.Count);
            Assert.Equal(200, skin.Surfaces[0].Max(b => b.B0));

            var weights = new BoneWeights[8];
            Assert.False(Bones.TryWeights(8, skin.Surfaces[0], skin.InverseBind.Count, Bolt.Mesh.MaxBones, weights, out _));
            var shown = DrawnUnskinned(model);
            foreach (var v in shown)
                AssertNear(Mirror(s.Positions[v.Number]), v.Position);
            AssertFacesFront(model, shown);
        }
        failures.AssertNone();
    }

    // ---------------------------------------------------------------- a mirrored mesh node

    /// <summary>The mesh node has scale (-1, 1, 1) and the joints do not mirror. The joints place the vertices, so
    /// the strip is where it would be without that scale and shows the same side: drawn with its bones, drawn
    /// without them (a joint past the limit), and after <c>LoadMesh</c>; with the file's normals or computed
    /// ones.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Skin_MirroredMeshNode_FacesTheSameWay(bool normals)
    {
        using var failures = new LoaderFailures();
        var mirror = new Vector3(-1, 1, 1);

        var s = Make(new StripOptions { MeshScale = mirror, Normals = normals });
        var path = s.W.WriteGltf(_temp, "mirrored");
        var model = Skinned(ModelLoader.LoadAnimated(_world, path)!);
        Assert.True(model.WorldTform.M.Determinant() < 0);
        var shown = DrawnSkinned(model);
        AssertStripAt(s, s.JointWorld, shown);
        AssertFacesFront(model, shown);
        // the stored mesh too is the bind pose with its faces outwards (the box, picks)
        var stored = DrawnUnskinned(model);
        foreach (var v in stored)
            AssertNear(Mirror(s.Positions[v.Number]), v.Position);
        AssertFacesFront(model, stored);

        var collapsed = ModelLoader.Load(_world, path)!;
        var flat = DrawnUnskinned(collapsed);
        foreach (var v in flat)
            AssertNear(Mirror(s.Positions[v.Number]), v.Position);
        AssertFacesFront(collapsed, flat);

        s = Make(new StripOptions
        {
            MeshScale = mirror, Normals = normals, JointCount = 200, Influences = (joints, _) => joints[28] = joints[24] = 199,
        });
        model = Skinned(Load(s, "mirrored200"));
        var skin = LoadedSkin.Of(model)!;
        Assert.False(Bones.TryWeights(8, skin.Surfaces[0], skin.InverseBind.Count, Bolt.Mesh.MaxBones, new BoneWeights[8], out _));
        var unbent = DrawnUnskinned(model);
        foreach (var v in unbent)
            AssertNear(Mirror(s.Positions[v.Number]), v.Position);
        AssertFacesFront(model, unbent);
        failures.AssertNone();
    }

    /// <summary>The vertices are in the mesh node's space and the inverse bind matrices take them through the mesh
    /// node's mirroring transform: the joints draw the strip mirrored, and its faces still show the side the file
    /// means (in glTF's space the mirrored strip still faces +Z).</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Skin_MirroredByItsInverseBindMatrices_FacesTheSameWay(bool normals)
    {
        using var failures = new LoaderFailures();
        var s = Make(new StripOptions { MeshScale = new Vector3(-1, 1, 1), BindThroughMesh = true, Normals = normals });
        var path = s.W.WriteGltf(_temp, "strip");
        var model = Skinned(ModelLoader.LoadAnimated(_world, path)!);

        var shown = DrawnSkinned(model);
        AssertStripAt(s, s.JointWorld, shown);
        foreach (var v in shown)   // mirrored by the bind, mirrored again into the engine's space
            AssertNear(s.Positions[v.Number], v.Position);
        AssertFacesFront(model, shown);

        // the stored mesh is that rest shape too, and so is LoadMesh's
        var stored = DrawnUnskinned(model);
        AssertStripAt(s, s.JointWorld, stored);
        AssertFacesFront(model, stored);
        var collapsed = ModelLoader.Load(_world, path)!;
        var flat = DrawnUnskinned(collapsed);
        AssertStripAt(s, s.JointWorld, flat);
        AssertFacesFront(collapsed, flat);
        failures.AssertNone();
    }

    // ---------------------------------------------------------------- the conversion of the inverse binds

    /// <summary>Joints offset in X and turned about Y and X: their inverse bind matrices are not the same mirrored
    /// in X, so this tells S M S from no conversion, at rest and bent.</summary>
    [Fact]
    public void Skin_JointsOffsetAndTurned_MatchTheGltfFormula()
    {
        using var failures = new LoaderFailures();
        using var problems = new LoaderProblems();
        var s = Make(new StripOptions { Skewed = true });
        var root = Load(s);
        failures.AssertNone();
        Assert.Empty(problems.Seen);
        var model = Skinned(root);
        AssertNear(new Vector3(-1, 0, 0), root.FindByName("j0")!.WorldTform.V.ToNumerics());

        var shown = DrawnSkinned(model);
        AssertStripAt(s, s.JointWorld, shown);
        foreach (var v in shown)
            AssertNear(Mirror(s.Positions[v.Number]), v.Position);
        AssertFacesFront(model, shown);

        TurnQuarterAboutZ(root.FindByName("j1")!);
        var bent = DrawnSkinned(model);
        AssertStripAt(s, JointWorlds(s, bent: true), bent);
        Assert.True(Vector3.Distance(shown.Single(v => v.Number == 7).Position, bent.Single(v => v.Number == 7).Position) > 1);
    }

    // ---------------------------------------------------------------- the stored mesh is the rest shape

    /// <summary>The usual export: an armature scaled 0.01 with its joints 100 apart, and inverse bind matrices that
    /// keep a mesh transform (scale 100 and a translation); the mesh node somewhere else. The rest shape is the
    /// file's vertices through that mesh transform: drawn so with bones, stored so (the box, picks), and so after
    /// <c>LoadMesh</c>.</summary>
    [Fact]
    public void Skin_MeshTransformInTheInverseBinds_StoredMeshIsTheRestShape()
    {
        using var failures = new LoaderFailures();
        using var problems = new LoaderProblems();
        const float tolerance = 2e-3f;   // of positions up to 300 from the origin
        var s = Make(new StripOptions
        {
            Held = true, ArmatureScale = 0.01f, JointStep = 100,
            Bind = Matrix4x4.CreateScale(100) * Matrix4x4.CreateTranslation(30, -20, 10),
        });
        Assert.Equal(new Vector3(55, 280, 10), GltfPosition(s, 7, s.JointWorld));   // (0.25, 3, 0) x 100 + (30, -20, 10)
        var path = s.W.WriteGltf(_temp, "export");
        var root = ModelLoader.LoadAnimated(_world, path)!;
        var model = Skinned(root);

        var shown = DrawnSkinned(model);
        AssertStripAt(s, s.JointWorld, shown, tolerance);
        AssertFacesFront(model, shown);
        var stored = DrawnUnskinned(model);
        AssertStripAt(s, s.JointWorld, stored, tolerance);
        AssertFacesFront(model, stored);

        TurnQuarterAboutZ(root.FindByName("j1")!);
        AssertStripAt(s, JointWorlds(s, bent: true), DrawnSkinned(model), tolerance);

        var collapsed = ModelLoader.Load(_world, path)!;
        var flat = DrawnUnskinned(collapsed);
        Assert.Equal(8, flat.Count);
        AssertStripAt(s, s.JointWorld, flat, tolerance);
        AssertFacesFront(collapsed, flat);
        failures.AssertNone();
        Assert.Empty(problems.Seen);
    }

    /// <summary>The joints' bind matrices differ (j1's inverse bind shifts its vertices), so the rest pose is not
    /// the bind pose: <c>LoadMesh</c> is still exactly the rest shape; <c>LoadAnimMesh</c> draws it right with its
    /// bones, keeps the file's vertices as the stored mesh and says so.</summary>
    [Fact]
    public void Skin_RestPoseNotTheBindPose_LoadMeshIsExact_LoadAnimMeshSaysSo()
    {
        using var failures = new LoaderFailures();
        var s = Make(new StripOptions
        {
            Held = true,
            BindOfJoint = k => k == 1 ? Matrix4x4.CreateTranslation(0.5f, 0, 0.25f) : Matrix4x4.Identity,
        });
        // rows 1 and 2 are half on j1: shifted by half of that; row 3 not at all
        Assert.Equal(new Vector3(0, 1, 0.125f), GltfPosition(s, 2, s.JointWorld));
        Assert.Equal(s.Positions[7], GltfPosition(s, 7, s.JointWorld));
        var path = s.W.WriteGltf(_temp, "shifted");

        using (var problems = new LoaderProblems())
        {
            var collapsed = ModelLoader.Load(_world, path)!;
            Assert.Empty(problems.Seen);
            var flat = DrawnUnskinned(collapsed);
            AssertStripAt(s, s.JointWorld, flat);
            Assert.All(Fronts(collapsed, flat), front => Assert.True(front.Z > 0.9f));
            Assert.All(flat, v => Assert.True(v.Normal.Z > 0.9f));
        }

        using (var problems = new LoaderProblems())
        {
            var root = ModelLoader.LoadAnimated(_world, path)!;
            var sentence = Assert.Single(problems.Seen);
            output.WriteLine(sentence);
            Assert.Contains("rest pose", sentence);
            var model = Skinned(root);
            AssertStripAt(s, s.JointWorld, DrawnSkinned(model));
            foreach (var v in DrawnUnskinned(model))   // stored: the file's vertices as they are
                AssertNear(Mirror(s.Positions[v.Number]), v.Position);
            TurnQuarterAboutZ(root.FindByName("j1")!);
            AssertStripAt(s, JointWorlds(s, bent: true), DrawnSkinned(model));
        }
        failures.AssertNone();
    }

    /// <summary>The mesh node is scaled unevenly and the file's normals lean: the stored normals are turned so that
    /// the model's transform gives the file's normal back, as the renderer turns them (inverse transpose), through
    /// the bones at rest, and as <c>LoadMesh</c> turns them (cofactor matrix).</summary>
    [Theory]
    [InlineData(1)]
    [InlineData(-1)]
    public void Skin_UnevenlyScaledMeshNode_NormalsComeBackAsTheFiles(int x)
    {
        using var failures = new LoaderFailures();
        var leaning = Vector3.Normalize(new Vector3(1, 2, 3));
        var s = Make(new StripOptions
        {
            MeshScale = new Vector3(x, 2, 4),
            Attributes = (w, attributes) =>
                attributes["NORMAL"] = w.AddAccessor<Vector3>([.. Enumerable.Repeat(leaning, 8)], "VEC3", GltfWriter.Float),
        });
        var path = s.W.WriteGltf(_temp, "uneven");
        var model = Skinned(ModelLoader.LoadAnimated(_world, path)!);

        var stored = Assert.Single(model.Surfaces);
        Assert.All(Enumerable.Range(0, 8), i => Assert.Equal(1, stored.GetNormal(i).Length(), 4));
        Assert.All(DrawnUnskinned(model), v => AssertNear(Mirror(leaning), v.Normal));
        var shown = DrawnSkinned(model);
        AssertStripAt(s, s.JointWorld, shown);
        Assert.All(shown, v => AssertNear(Mirror(leaning), v.Normal));
        Assert.All(Fronts(model, shown), front => AssertNear(Vector3.UnitZ, front));

        var collapsed = ModelLoader.Load(_world, path)!;
        var flat = DrawnUnskinned(collapsed);
        Assert.All(flat, v => AssertNear(Mirror(s.Positions[v.Number]), v.Position));
        Assert.All(flat, v => AssertNear(Mirror(leaning), v.Normal));
        Assert.All(Fronts(collapsed, flat), front => AssertNear(Vector3.UnitZ, front));
        failures.AssertNone();
    }

    /// <summary>The joints' bind matrices share a large translation and differ only in their linear parts (j1's
    /// scales by 1.01): that is not one matrix, however small the difference is beside the translation. The rest pose
    /// is not the bind pose, and <c>LoadAnimMesh</c> says so and still draws the strip as the file says.</summary>
    [Fact]
    public void Skin_BindMatricesThatDifferOnlyInTheirLinearParts_AreNotOne()
    {
        using var failures = new LoaderFailures();
        using var problems = new LoaderProblems();
        var far = Matrix4x4.CreateTranslation(1000, 0, 0);
        var s = Make(new StripOptions { BindOfJoint = k => k == 1 ? Matrix4x4.CreateScale(1.01f) * far : far });
        var model = Skinned(Load(s));
        failures.AssertNone();
        output.WriteLine(Assert.Single(problems.Seen));
        Assert.Contains("rest pose", problems.Seen[0]);
        AssertStripAt(s, s.JointWorld, DrawnSkinned(model), 1e-2f);
    }

    // ---------------------------------------------------------------- refused

    /// <summary>Finite inverse bind matrices that a joint's scale takes past the largest float (the bind matrix is not
    /// finite), a finite bind matrix that takes a vertex there, and a rest shape that is finite but would be stored
    /// past it (seen from a mesh node scaled almost to nothing): both reads refuse the file (<c>LoadMesh</c> would
    /// store numbers that are not finite, <c>LoadAnimMesh</c> would draw or store them).</summary>
    [Theory]
    [InlineData("bind", "bind matrix that is not finite")]
    [InlineData("vertex", "rest shape position that is not finite")]
    [InlineData("stored", "stored position that is not finite")]
    public void Skin_RestShapeBeyondTheLargestFloat_IsRefusedByBothReads(string what, string reason)
    {
        Strip s;
        if (what == "bind")
        {
            s = Make(new StripOptions { ArmatureScale = 10 });
            ((System.Text.Json.Nodes.JsonObject)s.W.Json["skins"]![0]!)["inverseBindMatrices"] =
                s.W.AddAccessor<Matrix4x4>([.. Enumerable.Repeat(Matrix4x4.CreateScale(1e38f), 3)], "MAT4", GltfWriter.Float);
        }
        else if (what == "vertex")
        {
            s = Make(new StripOptions { Bind = Matrix4x4.CreateScale(3e38f) });
        }
        else
        {
            s = Make(new StripOptions { MeshScale = new Vector3(1e-30f, 1, 1), Bind = Matrix4x4.CreateScale(1e10f) });
        }
        var path = s.W.WriteGltf(_temp, what);
        using var failures = new LoaderFailures();
        using var problems = new LoaderProblems();
        Assert.Null(ModelLoader.Load(_world, path));
        Assert.Null(ModelLoader.LoadAnimated(_world, path));
        failures.AssertNone();
        Assert.Empty(_world.Entities);
        Assert.Equal(2, problems.Seen.Count);
        output.WriteLine(problems.Seen[0]);
        Assert.Contains(reason, problems.Seen[0]);
    }

    [Fact]
    public void Skin_JointIndexBeyondTheSkin_IsRefused()
    {
        var sentence = Refused(Make(new StripOptions { Influences = (joints, _) => joints[12] = 3 }), "beyond");
        Assert.Contains("joint 3", sentence);
    }

    [Fact]
    public void Skin_JointsAndWeights_AreCheckedLikeTheOtherAttributes()
    {
        // a count that is not the primitive's vertex count, and a type that is not VEC4: from the accessor alone
        Assert.Contains("JOINTS_0", Refused(Make(new StripOptions
        {
            Attributes = (w, attributes) => attributes["JOINTS_0"] = w.AddAccessor<ushort>(new ushort[28], "VEC4", GltfWriter.UnsignedShort),
        }), "count"));
        Assert.Contains("WEIGHTS_0", Refused(Make(new StripOptions
        {
            Attributes = (w, attributes) => attributes["WEIGHTS_0"] = w.AddAccessor<float>(new float[24], "VEC3", GltfWriter.Float),
        }), "type"));
        Assert.Contains("weight", Refused(Make(new StripOptions { Influences = (_, weights) => weights[9] = -0.5f }), "negative"));
        Assert.Contains("weight", Refused(Make(new StripOptions { Influences = (_, weights) => weights[9] = float.NaN }), "nan"));
        Assert.Contains("weight", Refused(Make(new StripOptions { Influences = (_, weights) => weights[2] = float.PositiveInfinity }), "infinite"));
    }

    [Fact]
    public void Skin_InverseBindMatrices_AreChecked()
    {
        // fewer matrices than joints
        var s = Make();
        ((System.Text.Json.Nodes.JsonObject)s.W.Json["skins"]![0]!)["inverseBindMatrices"] =
            s.W.AddAccessor<Matrix4x4>(new Matrix4x4[2], "MAT4", GltfWriter.Float);
        Assert.Contains("inverse bind", Refused(s, "few"));

        // not matrices
        s = Make();
        ((System.Text.Json.Nodes.JsonObject)s.W.Json["skins"]![0]!)["inverseBindMatrices"] =
            s.W.AddAccessor<float>(new float[48], "VEC4", GltfWriter.Float);
        Assert.Contains("inverse bind", Refused(s, "type"));

        // not finite
        s = Make();
        var broken = (Matrix4x4[])s.InverseBind.Clone();
        broken[1].M42 = float.NaN;
        ((System.Text.Json.Nodes.JsonObject)s.W.Json["skins"]![0]!)["inverseBindMatrices"] =
            s.W.AddAccessor<Matrix4x4>(broken, "MAT4", GltfWriter.Float);
        Assert.Contains("inverse bind", Refused(s, "nan"));
    }

    /// <summary>An inverse bind accessor without bytes behind it and a huge count (which the library would allocate
    /// from the count alone, a gigabyte here) is refused from its count.</summary>
    [Fact]
    public void Skin_InverseBindMatricesWithoutBytes_AreRefusedFromTheCount()
    {
        var s = Make();
        var accessors = s.W.Json["accessors"]!.AsArray();
        accessors.Add(new System.Text.Json.Nodes.JsonObject
        {
            ["componentType"] = GltfWriter.Float, ["count"] = GltfLimits.MaxUnbackedAccessorElements, ["type"] = "MAT4",
        });
        ((System.Text.Json.Nodes.JsonObject)s.W.Json["skins"]![0]!)["inverseBindMatrices"] = accessors.Count - 1;

        var before = GC.GetAllocatedBytesForCurrentThread();
        var sentence = Refused(s, "unbacked");
        var allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        output.WriteLine($"{allocated} bytes allocated");
        Assert.True(allocated < 64L << 20, $"{allocated} bytes allocated");
        Assert.Contains("inverse bind", sentence);
    }

    /// <summary>A joint that is no node of the scene has no entity: the mesh loads without bones, with a
    /// sentence.</summary>
    [Fact]
    public void Skin_JointOutsideTheScene_LoadsWithoutBones()
    {
        using var failures = new LoaderFailures();
        using var problems = new LoaderProblems();
        var s = Make();
        // j0 (and with it j1, j2) taken out of the scene
        var listed = (System.Text.Json.Nodes.JsonArray)s.W.Json["scenes"]![0]!["nodes"]!;
        listed.RemoveAt(1);
        var model = Skinned(Load(s));
        failures.AssertNone();
        output.WriteLine(Assert.Single(problems.Seen));
        Assert.Null(LoadedSkin.Of(model));
        Assert.Null(model.Animator);
        foreach (var v in DrawnUnskinned(model))
            AssertNear(Mirror(s.Positions[v.Number]), v.Position);
    }
}

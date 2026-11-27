using System.Globalization;
using System.Numerics;
using System.Text;
using Bolt.Scene;
using Bolt.Scene.Animation;
using Bolt.Scene.Loading;
using Bolt.Tests.Scene.Loading;

namespace Bolt.Tests.Scene.Animation;

/// <summary>
/// Skinned <c>.b3d</c> models without a graphics device: the bone matrices a draw passes (meshmodel.cpp <c>render</c>:
/// bone render transform times inverse bind transform, here relative to the model), the weights handed to the mesh layer
/// (surface.cpp <c>getMesh(bones)</c>), copies, and what reads and picks see (the unanimated mesh; confirmed on Blitz3D
/// 1.98: <c>Oracle/b3d-skin.bb</c> and <c>.txt</c>, run with the generated <c>bend.b3d</c>).
/// </summary>
public sealed class BonesTests : IDisposable
{
    readonly string _dir = Directory.CreateTempSubdirectory("bolt-bones-").FullName;

    public void Dispose() => Directory.Delete(_dir, recursive: true);

    static string F(float v) => v.ToString("R", CultureInfo.InvariantCulture);

    Model LoadBend(World w)
    {
        var path = Path.Combine(_dir, "bend.b3d");
        File.WriteAllBytes(path, B3dFiles.Bend());
        return (Model)ModelLoader.LoadAnimated(w, path)!;
    }

    /// <summary>Where the matrices <see cref="Bones.PoseMatrices"/> gives put <paramref name="v"/> of a vertex with
    /// these weights, in world space (the draw's skinning, then the model's matrix).</summary>
    static Vector3 Skinned(Model m, ReadOnlySpan<Matrix4x4> bones, Vector3 v, BoneWeights w)
    {
        var p = Vector3.Zero;
        if (w.W0 != 0) p += w.W0 * Vector3.Transform(v, bones[w.B0]);
        if (w.W1 != 0) p += w.W1 * Vector3.Transform(v, bones[w.B1]);
        if (w.W2 != 0) p += w.W2 * Vector3.Transform(v, bones[w.B2]);
        if (w.W3 != 0) p += w.W3 * Vector3.Transform(v, bones[w.B3]);
        return Vector3.Transform(p, m.WorldMatrix);
    }

    static void Near(Vector3 expected, Vector3 actual, string what)
    {
        Assert.True(Vector3.Distance(expected, actual) < 1e-5f, $"{what}: expected {expected}, got {actual}");
    }

    static Matrix4x4[] Pose(Model m)
    {
        var skin = LoadedSkin.Of(m)!;
        var bones = new Matrix4x4[skin.InverseBind.Count];
        Bones.PoseMatrices(m, skin, null, bones);
        return bones;
    }

    // ------------------------------------------------------------------ against real Blitz3D

    [Fact]
    public void Vertex_reads_and_picks_see_the_unanimated_mesh_as_on_Blitz3D()
    {
        using var w = new World();
        var o = new StringBuilder();
        var m = LoadBend(w);
        o.AppendLine($"class Mesh {m.Name} len {m.AnimLength}");
        m.SetPickMode(2);
        m.SetAnimTime(10);
        var s = m.Surfaces[0];
        var tip = s.GetCoords(9);
        o.AppendLine($"tip {F(tip.X)} {F(tip.Y)} {F(tip.Z)}");
        var hit = w.LinePick(new Vector3(0.5f, 3.5f, -5), new Vector3(0, 0, 10));
        var at = w.LastPick.Position;
        o.AppendLine($"pick {(hit?.Entity == m ? 1 : 0)} {F(at.X)} {F(at.Y)} {F(at.Z)}");
        // where the animated strip's tip is drawn: nothing is hit there
        hit = w.LinePick(new Vector3(1.3f, 1.6f, -5), new Vector3(0, 0, 10));
        at = w.LastPick.Position;
        o.AppendLine($"pick2 {(hit?.Entity == m ? 1 : 0)} {F(at.X)} {F(at.Y)} {F(at.Z)}");
        var c = m.Copy();
        o.AppendLine($"copy {(c is Model ? "Mesh" : "?")} {c.AnimLength} {c.Children.Count}");
        AnimationProbe.AssertSameAsBlitz(AnimationProbe.Expected("b3d-skin.txt"), o.ToString());
    }

    // ------------------------------------------------------------------ bone matrices

    [Fact]
    public void In_the_bind_pose_every_bone_matrix_is_the_identity()
    {
        using var w = new World();
        var m = LoadBend(w);
        m.SetAnimTime(0);
        foreach (var b in Pose(m))
            Assert.True(BoneIsIdentity(b), $"not the identity: {b}");
    }

    static bool BoneIsIdentity(Matrix4x4 b)
    {
        var d = b - Matrix4x4.Identity;
        return new[] { d.M11, d.M12, d.M13, d.M14, d.M21, d.M22, d.M23, d.M24, d.M31, d.M32, d.M33, d.M34, d.M41, d.M42, d.M43, d.M44 }
            .All(x => Math.Abs(x) < 1e-6f);
    }

    /// <summary>A vertex on one bone goes where that bone carries its bind position; the seam vertex weighted 50/50 goes
    /// halfway between where each bone carries it; the model moved and turned carries all of them.</summary>
    [Fact]
    public void Bone_matrices_put_each_vertex_where_its_bones_carry_it()
    {
        using var w = new World();
        var m = LoadBend(w);
        var skin = LoadedSkin.Of(m)!;
        var bone0 = m.FindByName("bone0")!;
        var bone1 = m.FindByName("bone1")!;
        Assert.Equal([m, bone0, bone1], skin.Bones);
        var weights = skin.Surfaces[0].Select(Bones.WeightsOf).ToArray();
        foreach (var (time, place) in new[] { (5f, false), (10f, false), (15f, true) })
        {
            if (place)
            {
                m.SetPosition(3, -2, 7);
                m.SetRotation(10, 40, -20);
                m.SetScale(2, 2, 2);
            }
            m.SetAnimTime(time);
            var bones = Pose(m);
            // the tip (1, 4, 0) follows bone1 alone; bone1's bind position is (0, 2, 0)
            Near(Entity.TFormPoint(new Vector3(1, 2, 0), bone1, null), Skinned(m, bones, new Vector3(1, 4, 0), weights[9]), $"tip at {time}");
            // the root row (1, 0, 0) follows bone0, bound at the origin
            Near(Entity.TFormPoint(new Vector3(1, 0, 0), bone0, null), Skinned(m, bones, new Vector3(1, 0, 0), weights[1]), $"root at {time}");
            // the seam (0, 2, 0): half each
            var half = (Entity.TFormPoint(new Vector3(0, 2, 0), bone0, null) + Entity.TFormPoint(Vector3.Zero, bone1, null)) / 2;
            Near(half, Skinned(m, bones, new Vector3(0, 2, 0), weights[4]), $"seam at {time}");
        }
    }

    [Fact]
    public void A_copy_is_drawn_by_its_own_bones()
    {
        using var w = new World();
        var m = LoadBend(w);
        m.SetAnimTime(0);
        var c = m.Copy();
        Assert.Same(LoadedSkin.Of(m), LoadedSkin.Of(c));   // shared with the mesh, as meshmodel.cpp's rep
        c.SetPosition(5, 0, 0);
        c.SetAnimTime(10);
        var weights = LoadedSkin.Of(c)!.Surfaces[0].Select(Bones.WeightsOf).ToArray();
        var copyBone1 = c.FindByName("bone1")!;
        Near(Entity.TFormPoint(new Vector3(1, 2, 0), copyBone1, null), Skinned(c, Pose(c), new Vector3(1, 4, 0), weights[9]), "copy tip");
        foreach (var b in Pose(m)) Assert.True(BoneIsIdentity(b), "the original stays in its bind pose");
    }

    [Fact]
    public void A_freed_bone_leaves_its_vertices_to_the_model()
    {
        using var w = new World();
        var m = LoadBend(w);
        m.SetAnimTime(10);
        m.FindByName("bone1")!.Free();
        var bones = Pose(m);
        Assert.Equal(bones[0], bones[2]);
        w.Update(1);   // the animator skips the freed bone
        Pose(m);
    }

    /// <summary>The matrices come from the render transforms, so a render between two captures draws the bones where
    /// tweening puts them: at the captured pose at tween 0, at the current one at tween 1.</summary>
    [Fact]
    public void Bone_matrices_follow_render_tweening()
    {
        using var w = new World();
        w.CreateCamera().SetPosition(0, 2, -10);
        var m = LoadBend(w);
        m.SetAnimTime(0);
        w.Capture();
        m.SetAnimTime(10);
        var now = Pose(m);

        static ReadOnlySpan<Matrix4x4> Built(World w, Model m, float tween)
        {
            var pass = Assert.Single(w.BuildRenderList(tween, 320, 240).Cameras);
            return ((SkinnedDrawSource)Assert.Single(pass.Items, i => i.Entity == m).Source).Matrices;
        }

        foreach (var b in Built(w, m, 0)) Assert.True(BoneIsIdentity(b), $"captured bind pose expected: {b}");
        var at1 = Built(w, m, 1).ToArray();
        for (var k = 0; k < now.Length; k++)
            Assert.Equal(now[k], at1[k]);
    }

    // ------------------------------------------------------------------ weights for the mesh layer

    [Fact]
    public void Weights_map_to_the_mesh_layer_as_surface_cpp_draws_them()
    {
        // no bone: bone 0, the model
        Assert.Equal(Bw(0, 0, 0, 0, 1, 0, 0, 0), Bones.WeightsOf(LoadedVertexBones.Empty));
        // one bone: that bone unweighted (its weight is not used)
        Assert.Equal(Bw(3, 0, 0, 0, 1, 0, 0, 0), Bones.WeightsOf(new(3, 255, 255, 255, 0.7f, 0, 0, 0)));
        Assert.Equal(Bw(3, 0, 0, 0, 1, 0, 0, 0), Bones.WeightsOf(new(3, 255, 255, 255, float.NaN, float.NaN, float.NaN, float.NaN)));
        // two or more: as given, up to the first 255
        Assert.Equal(Bw(3, 5, 0, 0, 0.6f, 0.4f, 0, 0), Bones.WeightsOf(new(3, 5, 255, 255, 0.6f, 0.4f, 0, 0)));
        Assert.Equal(Bw(3, 5, 7, 9, 0.4f, 0.3f, 0.2f, 0.1f), Bones.WeightsOf(new(3, 5, 7, 9, 0.4f, 0.3f, 0.2f, 0.1f)));
        Assert.Equal(Bw(3, 5, 0, 0, 0.5f, 0.3f, 0, 0), Bones.WeightsOf(new(3, 5, 255, 9, 0.5f, 0.3f, 0.2f, 0.1f)));
        // a slot of weight 0 adds nothing (surface.cpp multiplies by 0): it names bone 0, so neither the mesh layer's
        // 128-bone index check nor an unset matrix sees the bone it named
        Assert.Equal(Bw(5, 0, 0, 0, 1, 0, 0, 0), Bones.WeightsOf(new(5, 200, 255, 255, 1, 0, 0, 0)));
        Assert.Equal(Bw(5, 0, 7, 0, 0.5f, 0, 0.5f, 0), Bones.WeightsOf(new(5, 90, 7, 130, 0.5f, 0, 0.5f, 0)));
    }

    /// <summary>A vertex named in a high bone's chunk with weight 0 (a file with 129 bones or more) is still skinned by
    /// its real bone; the weights handed to the mesh layer name no bone of 128 or more.</summary>
    [Fact]
    public void A_zero_weight_high_bone_does_not_stop_skinning()
    {
        var skin = new LoadedVertexBones[] { new(5, 200, 255, 255, 1, 0, 0, 0) };
        var into = new BoneWeights[1];
        Assert.True(Bones.TryWeights(1, skin, boneMatrices: 210, capacity: 128, into, out var needed));
        Assert.Equal(6, needed);
        Assert.Equal(Bw(5, 0, 0, 0, 1, 0, 0, 0), into[0]);
    }

    /// <summary>ClearSurface drops the loaded vertices: vertices added afterwards have no bones (surface.cpp's new
    /// vertices), so they follow the model, not the weights loaded for those indices.</summary>
    [Fact]
    public void Vertices_added_after_ClearSurface_follow_the_model()
    {
        using var w = new World();
        var m = LoadBend(w);
        var s = m.Surfaces[0];
        Assert.Equal(int.MaxValue, s.BonedVertices);
        s.Clear(vertices: false, triangles: true);
        Assert.Equal(int.MaxValue, s.BonedVertices);   // only triangles cleared: the vertices keep their bones
        s.Clear();
        Assert.Equal(0, s.BonedVertices);
        for (var i = 0; i < 10; i++) s.AddVertex(i, 0, 0);
        var skin = LoadedSkin.Of(m)!;
        var into = new BoneWeights[10];
        Assert.True(Bones.TryWeights(10, skin.Surfaces[0], skin.InverseBind.Count, 128, into, out var needed, s.BonedVertices));
        Assert.Equal(1, needed);
        Assert.All(into, b => Assert.Equal(Bw(0, 0, 0, 0, 1, 0, 0, 0), b));
    }

    static BoneWeights Bw(byte b0, byte b1, byte b2, byte b3, float w0, float w1, float w2, float w3) =>
        new() { B0 = b0, B1 = b1, B2 = b2, B3 = b3, W0 = w0, W1 = w1, W2 = w2, W3 = w3 };

    /// <summary>A surface is skinned when the bones its vertices use fit the draw (128, or fewer on a small device);
    /// otherwise it is drawn unskinned. Vertices added after loading follow the model (bone 0), as a new
    /// surface.cpp vertex has no bones.</summary>
    [Fact]
    public void A_surface_is_skinned_only_when_its_bones_fit_the_draw()
    {
        var skin = new LoadedVertexBones[] { new(2, 255, 255, 255, 1, 0, 0, 0), new(1, 2, 255, 255, 0.5f, 0.5f, 0, 0) };
        var into = new BoneWeights[3];
        Assert.True(Bones.TryWeights(3, skin, boneMatrices: 3, capacity: 128, into, out var needed));
        Assert.Equal(3, needed);
        Assert.Equal(Bw(0, 0, 0, 0, 1, 0, 0, 0), into[2]);   // added after loading

        var big = new LoadedVertexBones[] { new(130, 255, 255, 255, 1, 0, 0, 0) };
        Assert.False(Bones.TryWeights(1, big, boneMatrices: 200, capacity: 128, new BoneWeights[1], out _));
        var mid = new LoadedVertexBones[] { new(40, 255, 255, 255, 1, 0, 0, 0) };
        Assert.False(Bones.TryWeights(1, mid, boneMatrices: 50, capacity: 32, new BoneWeights[1], out _));
        Assert.True(Bones.TryWeights(1, mid, boneMatrices: 50, capacity: 128, new BoneWeights[1], out needed));
        Assert.Equal(41, needed);
        // a bone number beyond the matrices (only a damaged skin could name one)
        Assert.False(Bones.TryWeights(1, mid, boneMatrices: 10, capacity: 128, new BoneWeights[1], out _));
        // no skin array for the surface at all (a surface made after loading): every vertex follows the model
        Assert.True(Bones.TryWeights(2, null, boneMatrices: 3, capacity: 128, into, out needed));
        Assert.Equal(1, needed);
    }

    // ------------------------------------------------------------------ the render list

    [Fact]
    public void A_skinned_model_queues_its_surfaces_with_a_source_of_its_own_and_its_render_matrix()
    {
        using var w = new World();
        var cam = w.CreateCamera();
        cam.SetPosition(0, 2, -10);
        var m = LoadBend(w);
        var plain = w.CreateCube();
        plain.SetPosition(4, 0, 0);
        var c = m.Copy();
        c.SetPosition(-3, 0, 0);
        var pass = Assert.Single(w.BuildRenderList(1, 320, 240).Cameras);
        var mine = Assert.Single(pass.Items, i => i.Entity == m);
        var copy = Assert.Single(pass.Items, i => i.Entity == c);
        var cube = Assert.Single(pass.Items, i => i.Entity == plain);
        Assert.Same(SurfaceDrawSource.Instance, cube.Source);
        Assert.NotSame(SurfaceDrawSource.Instance, mine.Source);
        Assert.NotSame(mine.Source, copy.Source);
        Assert.Same(m.Surfaces[0], mine.Surface);
        Assert.Equal(m.WorldMatrix, mine.Transform);
        Assert.Equal(c.WorldMatrix, copy.Transform);
    }
}

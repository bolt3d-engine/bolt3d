using System.Numerics;
using System.Runtime.InteropServices;
using Bolt.Graphics.Gpu;
using Bolt.Scene;
using Bolt.Scene.Geom;
using Bolt.Scene.Loading;
using Bolt.Tests.Scene.Loading;

namespace Bolt.Tests.Scene;

/// <summary>
/// Instances (<see cref="Entity.CopyInstance"/>) on the recording fake device: what a model and its instances share
/// and what each keeps, which draw calls a render makes for them (one per surface for the opaque members a camera
/// sees), and that a world without instances draws exactly what it drew before instances existed.
/// </summary>
[Collection("GraphicsDevice")]
public class InstanceTests
{
    const int Size = 64;

    /// <summary>A world with a camera at the origin looking along +Z (far 1000) and a fake device to render on.</summary>
    static (World World, CameraEntity Camera, FakeGpuDevice Fake, TestFrame Frame, DeviceScope Scope) Scene()
    {
        var scope = new DeviceScope(out var fake);
        fake.UniformArrayLengths["uLayerInfo"] = 8;
        var tf = new TestFrame(fake, Size, Size);
        var w = new World();
        w.SetDefaultViewport(0, 0, Size, Size);
        var cam = w.CreateCamera();
        cam.Far = 1000;
        return (w, cam, fake, tf, scope);
    }

    /// <summary>A cube at (0, 0, 10) with a second surface of one triangle.</summary>
    static Model TwoSurfaceCube(World w)
    {
        var m = w.CreateCube();
        var s = m.CreateSurface();
        s.AddVertex(-1, 2, 0);
        s.AddVertex(1, 2, 0);
        s.AddVertex(0, 3, 0);
        s.AddTriangle(0, 1, 2);
        m.SetPosition(0, 0, 10);
        return m;
    }

    /// <summary><paramref name="count"/> instances of <paramref name="original"/> in rows of 25 in front of the
    /// camera, all in view.</summary>
    static List<Model> Instances(Model original, int count)
    {
        var list = new List<Model>(count);
        for (var i = 0; i < count; i++)
        {
            var m = (Model)original.CopyInstance();
            m.SetPosition((i % 25 - 12) * 3, (i / 25 - 10) * 3, 200);
            list.Add(m);
        }
        return list;
    }

    static List<DrawCall> MeshDraws(FakeGpuDevice fake) => fake.DrawCalls;

    static int ShadersCreated(FakeGpuDevice fake) => fake.Calls.Count(c => c == "CreateShader");

    /// <summary>The world matrices of an instanced draw, as uploaded.</summary>
    static Matrix4x4[] Worlds(FakeGpuDevice fake, DrawCall call) =>
        MemoryMarshal.Cast<byte, Matrix4x4>(fake.BufferData[call.InstanceBuffer.Id]).ToArray();

    // ------------------------------------------------------------------ unchanged programs

    [Fact]
    public void A_world_without_instances_draws_what_it_drew_before_instances_existed()
    {
        var (w, _, fake, tf, scope) = Scene();
        using var s = scope;
        using var f = tf;
        w.CreateLight();
        var a = TwoSurfaceCube(w);
        var b = a.Copy();
        b.SetPosition(3, 0, 12);
        var glass = a.Copy();
        glass.SetPosition(-3, 0, 8);
        glass.Alpha = 0.5f;
        var front = w.CreateSphere();
        front.SetPosition(0, 2, 6);
        front.Order = -1;
        var c = a.Copy();
        c.SetPosition(0, -3, 14);

        w.Render(tf.Frame);
        // Recorded before the renderer knew of instances: the 2D program and the two plain mesh programs, then one
        // draw per item in the render list's order (opaque in entity order, each entity's surfaces last first; then
        // blended; then the ordered entity).
        Assert.Equal(
        [
            "CreateShader",
            "CreateShader",
            "CreateShader",
            "Draw vb=5 ib=6 shader=8 tex=[7,7,7,7,7,7,7,7] blend=None indices=0+3",
            "Draw vb=10 ib=11 shader=8 tex=[7,7,7,7,7,7,7,7] blend=None indices=0+36",
            "Draw vb=5 ib=6 shader=8 tex=[7,7,7,7,7,7,7,7] blend=None indices=0+3",
            "Draw vb=10 ib=11 shader=8 tex=[7,7,7,7,7,7,7,7] blend=None indices=0+36",
            "Draw vb=5 ib=6 shader=8 tex=[7,7,7,7,7,7,7,7] blend=None indices=0+3",
            "Draw vb=10 ib=11 shader=8 tex=[7,7,7,7,7,7,7,7] blend=None indices=0+36",
            "Draw vb=5 ib=6 shader=8 tex=[7,7,7,7,7,7,7,7] blend=Alpha indices=0+3",
            "Draw vb=10 ib=11 shader=8 tex=[7,7,7,7,7,7,7,7] blend=Alpha indices=0+36",
            "Draw vb=12 ib=13 shader=8 tex=[7,7,7,7,7,7,7,7] blend=None indices=0+672",
        ], fake.Calls.Where(call => call == "CreateShader" || call.StartsWith("Draw ")));
        // No buffer but the 2D batcher's two and the three meshes' (vertices and indices each).
        Assert.Equal(8, fake.Calls.Count(call => call.StartsWith("CreateBuffer ")));
        Assert.Equal(9, w.DrawCallsLastRender);
        Assert.Equal(0, w.InstanceGroupCount);
        w.Dispose();
    }

    // ------------------------------------------------------------------ what is drawn

    [Fact]
    public void Five_hundred_instances_of_a_two_surface_mesh_are_drawn_with_two_draw_calls()
    {
        var (w, _, fake, tf, scope) = Scene();
        using var s = scope;
        using var f = tf;
        var original = TwoSurfaceCube(w);
        original.SetPosition(0, 0, 200);
        var instances = Instances(original, 499);
        int programs = ShadersCreated(fake);

        w.Render(tf.Frame);
        Assert.Equal(2, w.DrawCallsLastRender);
        Assert.Equal(2, MeshDraws(fake).Count);
        Assert.All(MeshDraws(fake), call => Assert.Equal(500, call.InstanceCount));
        Assert.Equal([3, 36], MeshDraws(fake).Select(call => call.IndexCount));   // the surfaces last first, as one model's
        Assert.Equal(500 * 13, w.TrianglesRendered);
        Assert.Equal(programs + 3, ShadersCreated(fake));   // the two plain programs and the instanced one
        Assert.Contains("layout(location = 8) in mat4 aInstanceWorld;", fake.VertexSources[^1]);

        // Each member's render transform, in drawing order: the original first, then the instances as created.
        var worlds = Worlds(fake, MeshDraws(fake)[1]);
        Assert.Equal(500, worlds.Length);
        Assert.Equal(original.WorldMatrix, worlds[0]);
        Assert.Equal(instances[0].WorldMatrix, worlds[1]);
        Assert.Equal(instances[498].WorldMatrix, worlds[499]);
        var layout = MeshDraws(fake)[0].InstanceLayout!;
        Assert.Equal((8, 4, 64), (layout.FirstLocation, layout.Elements.Count, layout.Stride));

        // A second render makes no program and no buffer.
        fake.Calls.Clear();
        w.Render(tf.Frame);
        Assert.Equal(2, w.DrawCallsLastRender);
        Assert.DoesNotContain(fake.Calls, call => call == "CreateShader" || call.StartsWith("CreateBuffer"));
        w.Dispose();
    }

    [Fact]
    public void Ten_thousand_instances_are_drawn_with_one_draw_call()
    {
        var (w, _, fake, tf, scope) = Scene();
        using var s = scope;
        using var f = tf;
        var original = w.CreateCube();
        original.SetPosition(0, 0, 900);
        for (var i = 1; i < 10000; i++)
            original.CopyInstance().SetPosition((i % 100 - 50) * 3, (i / 100 - 50) * 3, 900);
        w.Render(tf.Frame);
        Assert.Equal(1, w.DrawCallsLastRender);
        Assert.Equal(10000, Assert.Single(MeshDraws(fake)).InstanceCount);
        Assert.Equal(10000 * 64, fake.BufferData[MeshDraws(fake)[0].InstanceBuffer.Id].Length);
        w.Dispose();
    }

    [Fact]
    public void Hidden_and_culled_members_are_not_in_the_buffer_and_a_group_nobody_sees_draws_nothing()
    {
        var (w, _, fake, tf, scope) = Scene();
        using var s = scope;
        using var f = tf;
        var original = w.CreateCube();
        original.SetPosition(0, 0, 200);
        var instances = Instances(original, 9);

        instances[3].Hidden = true;
        fake.DrawCalls.Clear();
        w.Render(tf.Frame);
        Assert.Equal(9, Assert.Single(MeshDraws(fake)).InstanceCount);
        Assert.DoesNotContain(instances[3].WorldMatrix, Worlds(fake, MeshDraws(fake)[0]));

        instances[5].SetPosition(0, 0, -50);   // behind the camera
        fake.DrawCalls.Clear();
        w.Render(tf.Frame);
        Assert.Equal(8, Assert.Single(MeshDraws(fake)).InstanceCount);
        Assert.DoesNotContain(instances[5].WorldMatrix, Worlds(fake, MeshDraws(fake)[0]));
        Assert.Contains(instances[4].WorldMatrix, Worlds(fake, MeshDraws(fake)[0]));

        // One member left in view: drawn as any model, without instancing.
        foreach (var m in instances) m.Hidden = true;
        fake.DrawCalls.Clear();
        w.Render(tf.Frame);
        Assert.Equal(0, Assert.Single(MeshDraws(fake)).InstanceCount);
        Assert.Equal(1, w.DrawCallsLastRender);

        original.Hidden = true;
        fake.DrawCalls.Clear();
        fake.Calls.Clear();
        w.Render(tf.Frame);
        Assert.Empty(MeshDraws(fake));
        Assert.Equal(0, w.DrawCallsLastRender);
        Assert.DoesNotContain(fake.Calls, call => call.StartsWith("UpdateBuffer"));
        w.Dispose();
    }

    [Fact]
    public void A_lone_member_compiles_no_instanced_program()
    {
        var (w, _, fake, tf, scope) = Scene();
        using var s = scope;
        using var f = tf;
        var original = w.CreateCube();
        original.SetPosition(0, 0, 10);
        var far = original.CopyInstance();
        far.SetPosition(0, 0, -10);   // never seen
        int programs = ShadersCreated(fake);
        w.Render(tf.Frame);
        Assert.Equal(programs + 2, ShadersCreated(fake));   // the two plain mesh programs only
        Assert.Equal(0, Assert.Single(MeshDraws(fake)).InstanceCount);
        w.Dispose();
    }

    [Fact]
    public void Blended_members_are_drawn_one_by_one_sorted_with_the_other_transparent_entities()
    {
        var (w, _, fake, tf, scope) = Scene();
        using var s = scope;
        using var f = tf;
        var original = w.CreateCube();
        original.Name = "i0";
        original.SetPosition(0, 0, 10);
        var i1 = original.CopyInstance(); i1.Name = "i1"; i1.SetPosition(0, 0, 30);
        var i2 = (Model)original.CopyInstance(); i2.Name = "i2"; i2.SetPosition(0, 0, 50);
        var other = w.CreateSphere(); other.Name = "glass"; other.SetPosition(0, 0, 40); other.Alpha = 0.5f;
        var solid = w.CreateSphere(); solid.Name = "solid"; solid.SetPosition(3, 0, 40);

        i2.Alpha = 0.5f;   // through any member: the whole group is blended
        var pass = w.BuildRenderList(1, Size, Size).Cameras[0];
        Assert.Equal(["solid/O", "i2/T", "glass/T", "i1/T", "i0/T"],
            pass.Items.Select(i => $"{i.Entity.Name}/{(i.Transparent ? "T" : "O")}"));
        w.Render(tf.Frame);
        Assert.Equal(5, w.DrawCallsLastRender);
        Assert.All(MeshDraws(fake), call => Assert.Equal(0, call.InstanceCount));
        Assert.Equal([BlendMode.None, BlendMode.Alpha, BlendMode.Alpha, BlendMode.Alpha, BlendMode.Alpha],
            MeshDraws(fake).Select(call => call.State.Blend));

        // Opaque again: together, in the place of the first member in drawing order.
        original.Alpha = 1;
        fake.DrawCalls.Clear();
        w.Render(tf.Frame);
        Assert.Equal([3, 0, 0], MeshDraws(fake).Select(call => call.InstanceCount));   // the group, solid, glass
        Assert.Equal([BlendMode.None, BlendMode.None, BlendMode.Alpha], MeshDraws(fake).Select(call => call.State.Blend));
        w.Dispose();
    }

    [Fact]
    public void A_member_that_fades_or_has_a_drawing_order_leaves_the_batch_for_that_render()
    {
        var (w, _, fake, tf, scope) = Scene();
        using var s = scope;
        using var f = tf;
        var original = w.CreateCube();
        original.SetPosition(0, 0, 200);
        var instances = Instances(original, 5);
        instances[1].AutoFade(150, 250);   // partly faded at its distance: blended, by itself
        instances[2].Order = 1;            // drawn first, without depth
        instances[4].AutoFade(10, 100);    // faded out: not drawn

        w.Render(tf.Frame);
        Assert.Equal([0, 3, 0], MeshDraws(fake).Select(call => call.InstanceCount));
        Assert.Equal([DepthMode.None, DepthMode.TestAndWrite, DepthMode.Test], MeshDraws(fake).Select(call => call.State.Depth));
        Assert.Equal([BlendMode.None, BlendMode.None, BlendMode.Alpha], MeshDraws(fake).Select(call => call.State.Blend));
        var together = Worlds(fake, MeshDraws(fake)[1]);
        Assert.Equal([original.WorldMatrix, instances[0].WorldMatrix, instances[3].WorldMatrix], together);
        Assert.Equal(3, w.DrawCallsLastRender);
        Assert.Equal(5 * 12, w.TrianglesRendered);
        w.Dispose();
    }

    [Fact]
    public void A_member_whose_tweened_alpha_differs_is_not_drawn_with_the_others_alpha()
    {
        var (w, _, fake, tf, scope) = Scene();
        using var s = scope;
        using var f = tf;
        var original = w.CreateCube();
        original.SetPosition(0, 0, 200);
        var instances = Instances(original, 3);
        original.Alpha = 2;
        instances[0].Hidden = true;
        w.Capture();                    // the visible members remember alpha 2; the hidden one keeps 1
        instances[0].Hidden = false;
        original.Alpha = 4;
        // tween 0.5: the others draw with alpha 3 (2 to 4), instances[0] with 2.5 (1 to 4): all opaque
        w.Render(tf.Frame, 0.5f);
        Assert.Equal([3, 0], MeshDraws(fake).Select(call => call.InstanceCount));
        Assert.Equal(3f, fake.Uniforms[(MeshDraws(fake)[0].Shader.Id, "uMaterialColor")][3]);
        Assert.Equal(2.5f, fake.Uniforms[(MeshDraws(fake)[1].Shader.Id, "uMaterialColor")][3]);
        w.Dispose();
    }

    [Fact]
    public void A_mirror_pass_and_a_camera_drawn_into_a_texture_draw_members_together_too()
    {
        var (w, cam, fake, tf, scope) = Scene();
        using var s = scope;
        using var f = tf;
        var original = w.CreateCube();
        original.SetPosition(0, 3, 20);
        for (var i = 1; i < 5; i++) original.CopyInstance().SetPosition(i * 3 - 7, 3, 20);
        var texture = WorldTexture.Create(32, 32, TextureFlags.Color);
        cam.RenderTo(tf.Frame, texture);
        Assert.Equal(5, MeshDraws(fake)[0].InstanceCount);
        Assert.Equal(2, MeshDraws(fake).Count);   // and the rectangle that makes the texture opaque
        Assert.Equal(0, w.DrawCallsLastRender);   // counts World.Render only

        fake.DrawCalls.Clear();
        w.CreateMirror();   // the plane y = 0
        w.Render(tf.Frame);
        Assert.Equal(2, MeshDraws(fake).Count(call => call.InstanceCount == 5));   // the reflected pass and the camera's own
        Assert.Equal(2, w.DrawCallsLastRender);
        texture.Free();
        w.Dispose();
    }

    // ------------------------------------------------------------------ what is shared, what is each member's own

    [Fact]
    public void Drawing_properties_set_through_any_member_change_for_all()
    {
        var w = new World();
        var original = TwoSurfaceCube(w);
        original.Color = new Color(10, 20, 30);
        var list = new List<Model> { original };
        for (var i = 1; i < 50; i++) list.Add((Model)original.CopyInstance());
        Assert.All(list, m => Assert.True(m.IsInstanced));
        Assert.All(list, m => Assert.Equal(new Color(10, 20, 30), m.Color));
        Assert.Equal(1, w.InstanceGroupCount);

        var texture = WorldTexture.Create(2, 2, TextureFlags.Color);
        list[37].Color = new Color(200, 100, 50);
        list[12].Alpha = 0.25f;
        list[49].Shininess = 0.5f;
        list[1].Blend = MaterialBlend.Add;
        list[2].Effects = MaterialEffects.FullBright;
        list[3].SetTexture(texture, 0, 2);
        foreach (var m in list)
        {
            Assert.Equal(new Color(200, 100, 50), m.Color);
            Assert.Equal(0.25f, m.Alpha);
            Assert.Equal(0.5f, m.Shininess);
            Assert.Equal(MaterialBlend.Add, m.Blend);
            Assert.Equal(MaterialEffects.FullBright, m.Effects);
            var brush = m.GetBrush();
            Assert.Same(texture, brush.GetTexture(2));
            brush.Free();
        }

        // Painting any member replaces the shared brush.
        var paint = new Brush(new Color(1, 2, 3)) { Shininess = 0.75f };
        list[20].Paint(paint);
        paint.Free();
        Assert.All(list, m => Assert.Equal((new Color(1, 2, 3), 0.75f, 1f), (m.Color, m.Shininess, m.Alpha)));
        texture.Free();
        Assert.True(texture.IsReleased);   // the painted-over brush let go of it

        // The mesh is the same one.
        Assert.All(list, m => Assert.Same(original.Surfaces[0], m.Surfaces[0]));
        list[5].Surfaces[1].SetCoords(0, 9, 9, 9);
        Assert.Equal(new Vector3(9, 9, 9), original.Surfaces[1].GetCoords(0));
        w.Dispose();
    }

    [Fact]
    public void Each_member_has_its_own_place_name_visibility_fade_and_collision_and_pick_settings()
    {
        var w = new World();
        var parent = w.CreatePivot();
        var original = w.CreateCube();
        original.Name = "palm";
        original.SetPosition(1, 2, 3);
        original.SetScale(2, 2, 2);
        original.CollisionType = 3;
        original.SetRadius(1.5f, 2.5f);
        original.SetPickMode(2);
        original.AutoFade(10, 20);
        original.Order = 4;
        original.Hidden = true;

        var instance = (Model)original.CopyInstance(parent);
        // starts as a copy does: the original's settings, shown
        Assert.Equal("palm", instance.Name);
        Assert.Same(parent, instance.Parent);
        Assert.Equal(new Vector3(1, 2, 3), instance.GetPosition());
        Assert.Equal(new Vector3(2, 2, 2), instance.GetScale());
        Assert.Equal((3, 1.5f, 2.5f, 2), (instance.CollisionType, instance.RadiusX, instance.RadiusY, instance.PickMode));
        Assert.Equal((true, 10f, 20f, 4), (instance.HasAutoFade, instance.AutoFadeNear, instance.AutoFadeFar, instance.Order));
        Assert.False(instance.Hidden);
        Assert.True(original.Hidden);

        instance.Name = "second";
        instance.SetPosition(7, 8, 9);
        instance.SetRotation(0, 90, 0);
        instance.SetScale(1, 3, 1);
        instance.CollisionType = 5;
        instance.SetRadius(4);
        instance.SetPickMode(1);
        instance.AutoFade(1, 2);
        instance.Order = 0;
        Assert.Equal("palm", original.Name);
        Assert.Null(original.Parent);
        Assert.Equal(new Vector3(1, 2, 3), original.GetPosition());
        Assert.Equal(new Vector3(2, 2, 2), original.GetScale());
        Assert.Equal((3, 1.5f, 2.5f, 2), (original.CollisionType, original.RadiusX, original.RadiusY, original.PickMode));
        Assert.Equal((10f, 20f, 4), (original.AutoFadeNear, original.AutoFadeFar, original.Order));
        w.Dispose();
    }

    [Fact]
    public void An_instance_is_picked_where_it_stands()
    {
        var w = new World();
        var original = w.CreateCube();
        original.SetPickMode(2);
        var instance = (Model)original.CopyInstance();
        instance.SetPosition(50, 0, 0);
        var hit = w.LinePick(new Vector3(50, 0, -10), new Vector3(0, 0, 20));
        Assert.Same(instance, hit?.Entity);
        w.Dispose();
    }

    [Fact]
    public void Children_are_instanced_with_their_parent()
    {
        var w = new World();
        var trunk = w.CreateCube();
        trunk.Name = "trunk";
        var crown = w.CreateSphere(8, trunk);
        crown.Name = "crown";
        crown.SetPosition(0, 3, 0);
        var marker = w.CreatePivot(crown);
        marker.Name = "marker";

        var palm = (Model)trunk.CopyInstance();
        var crown2 = Assert.IsType<Model>(palm.FindByName("crown"));
        Assert.NotSame(crown, crown2);
        Assert.IsType<Pivot>(crown2.FindByName("marker"));
        Assert.Same(palm, crown2.Parent);
        Assert.Equal(new Vector3(0, 3, 0), crown2.GetPosition());
        Assert.Equal(2, w.InstanceGroupCount);   // trunks, crowns

        crown2.Color = new Color(0, 255, 0);
        Assert.Equal(new Color(0, 255, 0), crown.Color);
        Assert.Equal(Color.White, trunk.Color);   // another group
        Assert.Equal(Color.White, palm.Color);
        w.Dispose();
    }

    [Fact]
    public void An_instance_of_an_instance_joins_the_group_and_a_copy_of_one_is_an_ordinary_copy()
    {
        var (w, _, fake, tf, scope) = Scene();
        using var s = scope;
        using var f = tf;
        var original = w.CreateCube();
        original.SetPosition(-3, 0, 20);
        var second = (Model)original.CopyInstance();
        second.SetPosition(0, 0, 20);
        var third = (Model)second.CopyInstance();
        third.SetPosition(3, 0, 20);
        var copy = second.Copy();
        copy.SetPosition(0, 3, 20);
        Assert.Equal(1, w.InstanceGroupCount);
        Assert.True(third.IsInstanced);
        Assert.False(copy.IsInstanced);
        Assert.Same(original.Surfaces[0], copy.Surfaces[0]);   // the mesh is shared, as by any copy

        third.Color = new Color(255, 0, 0);
        Assert.Equal(new Color(255, 0, 0), original.Color);
        Assert.Equal(Color.White, copy.Color);
        copy.Color = new Color(0, 0, 255);
        Assert.Equal(new Color(255, 0, 0), second.Color);

        w.Render(tf.Frame);
        Assert.Equal([3, 0], MeshDraws(fake).Select(call => call.InstanceCount));

        // An instance of the copy starts a group of its own over the same mesh.
        var fourth = (Model)copy.CopyInstance();
        fourth.SetPosition(3, 3, 20);
        Assert.Equal(2, w.InstanceGroupCount);
        fake.DrawCalls.Clear();
        w.Render(tf.Frame);
        Assert.Equal([3, 2], MeshDraws(fake).Select(call => call.InstanceCount));
        w.Dispose();
    }

    // ------------------------------------------------------------------ freeing

    [Fact]
    public void Freeing_the_original_keeps_the_instances_and_the_last_member_releases_what_was_shared()
    {
        var (w, _, fake, tf, scope) = Scene();
        using var s = scope;
        using var f = tf;
        var original = w.CreateCube();
        original.SetPosition(0, 0, 200);
        var texture = WorldTexture.Create(2, 2, TextureFlags.Color);
        original.SetTexture(texture);
        texture.Free();   // the brush keeps it alive
        var instances = Instances(original, 200);
        w.Render(tf.Frame);
        Assert.Equal(201, Assert.Single(MeshDraws(fake)).InstanceCount);
        var meshBuffer = MeshDraws(fake)[0].VertexBuffer;

        original.Free();
        Assert.True(original.IsFreed);
        Assert.Throws<ObjectDisposedException>(() => original.Color);
        Assert.False(texture.IsReleased);
        Assert.Equal(1, w.InstanceGroupCount);
        instances[7].Color = new Color(9, 9, 9);
        Assert.Equal(new Color(9, 9, 9), instances[150].Color);
        fake.DrawCalls.Clear();
        w.Render(tf.Frame);
        Assert.Equal(200, Assert.Single(MeshDraws(fake)).InstanceCount);
        Assert.Equal(meshBuffer, MeshDraws(fake)[0].VertexBuffer);

        for (var i = 0; i < 199; i++) instances[i].Free();
        Assert.False(texture.IsReleased);
        Assert.DoesNotContain($"DestroyBuffer {meshBuffer.Id}", fake.Calls);
        fake.DrawCalls.Clear();
        w.Render(tf.Frame);
        Assert.Equal(0, Assert.Single(MeshDraws(fake)).InstanceCount);   // the last one, drawn plainly

        instances[199].Free();
        Assert.True(texture.IsReleased);
        Assert.Contains($"DestroyBuffer {meshBuffer.Id}", fake.Calls);
        Assert.Equal(0, w.InstanceGroupCount);
        fake.DrawCalls.Clear();
        w.Render(tf.Frame);
        Assert.Empty(MeshDraws(fake));
        w.Dispose();
    }

    [Fact]
    public void Clearing_the_world_frees_every_group_and_the_instance_buffer_goes_with_the_graphics()
    {
        var (w, _, fake, tf, scope) = Scene();
        using var s = scope;
        using var f = tf;
        var original = w.CreateCube();
        original.SetPosition(0, 0, 200);
        Instances(original, 20);
        w.Render(tf.Frame);
        var buffer = MeshDraws(fake)[0].InstanceBuffer;
        w.ReleaseGraphics();
        Assert.Contains($"DestroyBuffer {buffer.Id}", fake.Calls);
        fake.DrawCalls.Clear();
        w.Render(tf.Frame);   // made again
        Assert.Equal(21, Assert.Single(MeshDraws(fake)).InstanceCount);
        Assert.NotEqual(buffer, MeshDraws(fake)[0].InstanceBuffer);
        w.Clear();
        Assert.Equal(0, w.InstanceGroupCount);
        Assert.Contains($"DestroyBuffer {MeshDraws(fake)[0].InstanceBuffer.Id}", fake.Calls);
    }

    // ------------------------------------------------------------------ kinds that are not instanced

    [Fact]
    public void A_model_with_bones_gives_an_ordinary_copy_and_one_warning()
    {
        var w = new World();
        var warnings = new List<string>();
        w.Warning += (key, text) => warnings.Add(key + ": " + text);
        var model = w.CreateCube();
        LoadedSkin.Attach(model, new LoadedSkin([model], [new BTransform()], []));
        model.Color = new Color(1, 2, 3);

        var copy = Assert.IsType<Model>(model.CopyInstance());
        Assert.False(copy.IsInstanced);
        Assert.False(model.IsInstanced);
        Assert.Equal(0, w.InstanceGroupCount);
        copy.Color = new Color(4, 5, 6);
        Assert.Equal(new Color(1, 2, 3), model.Color);
        model.CopyInstance();
        var warning = Assert.Single(warnings);
        Assert.StartsWith("InstanceOfSkinnedModel: ", warning);
        Assert.Contains("ordinary copy", warning);
        w.Dispose();
    }

    [Fact]
    public void An_md2_model_gives_an_ordinary_copy_and_one_warning()
    {
        var dir = Directory.CreateTempSubdirectory("bolt-instance-").FullName;
        try
        {
            var path = Path.Combine(dir, "t.md2");
            File.WriteAllBytes(path, new Md2Builder().Build());
            var w = new World();
            var warnings = new List<string>();
            w.Warning += (key, _) => warnings.Add(key);
            var model = w.LoadMd2(path)!;
            var copy = Assert.IsType<Md2Model>(model.CopyInstance());
            Assert.False(copy.IsInstanced);
            model.CopyInstance();
            Assert.Equal(["InstanceOfMd2Model"], warnings);
            w.Dispose();
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Fact]
    public void Other_kinds_give_what_a_copy_gives_without_a_warning()
    {
        var w = new World();
        var warnings = new List<string>();
        w.Warning += (key, _) => warnings.Add(key);
        var parent = w.CreatePivot();
        Assert.IsType<Pivot>(parent.CopyInstance());
        var sprite = w.CreateSprite();
        sprite.Color = new Color(1, 2, 3);
        var sprite2 = Assert.IsType<Sprite>(sprite.CopyInstance(parent));
        Assert.False(sprite2.IsInstanced);
        Assert.Same(parent, sprite2.Parent);
        sprite2.Color = new Color(4, 5, 6);
        Assert.Equal(new Color(1, 2, 3), sprite.Color);
        Assert.False(Assert.IsType<Bolt.Scene.Plane>(w.CreatePlane().CopyInstance()).IsInstanced);
        Assert.IsType<Pivot>(w.CreateCamera().CopyInstance());
        Assert.IsType<Pivot>(w.CreateLight().CopyInstance());
        Assert.IsType<Mirror>(w.CreateMirror().CopyInstance());
        Assert.Empty(warnings);
        Assert.Equal(0, w.InstanceGroupCount);

        var other = new World();
        Assert.Throws<ArgumentException>(() => sprite.CopyInstance(other.CreatePivot()));
        Assert.Throws<ArgumentException>(() => w.CreateCube().CopyInstance(other.CreatePivot()));
        var freed = w.CreateCube();
        freed.Free();
        Assert.Throws<ObjectDisposedException>(() => freed.CopyInstance());
        other.Dispose();
        w.Dispose();
    }

    // ------------------------------------------------------------------ garbage

    [Fact]
    public void Sorting_a_pass_into_batches_allocates_nothing_once_warm()
    {
        var w = new World();
        w.SetDefaultViewport(0, 0, Size, Size);
        w.CreateCamera().Far = 1000;
        var original = TwoSurfaceCube(w);
        original.SetPosition(0, 0, 200);
        Instances(original, 300);
        var other = w.CreateSphere();
        other.SetPosition(0, 0, 100);
        Instances(other, 40);
        var items = w.BuildRenderList(1, Size, Size).Cameras[0].Items;
        var batcher = new InstanceBatcher();

        int Round()
        {
            var copies = 0;
            Assert.True(batcher.Begin(items));
            for (var i = 0; i < items.Count; i++)
                if (batcher.CopiesAt(i) > 1) copies += batcher.WorldsAt(i).Length;
            batcher.End();
            return copies;
        }

        Assert.Equal(2 * 301 + 41, Round());
        Round();
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < 100; i++) Round();
        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
        w.Dispose();
    }

    // ------------------------------------------------------------------ the mesh layer's instanced draw

    static Vertex3D V(float x) => new() { Position = new Vector3(x, 0, 2), Normal = new Vector3(0, 0, -1) };

    [Fact]
    public void An_instanced_mesh_draw_is_one_draw_call_with_the_instanced_program()
    {
        using var scope = new DeviceScope(out var fake);
        fake.UniformArrayLengths["uLayerInfo"] = 8;
        using var tf = new TestFrame(fake);
        using var mesh = Bolt.Mesh.Create([V(0), V(1), V(2)], [0u, 1u, 2u]);
        using var worlds = InstanceBuffer.Create(Bolt.Mesh.InstanceLayout);
        var material = new Material { Effects = MaterialEffects.FlatShaded };
        var camera = new Camera();
        var scene = new SceneSettings();

        tf.Frame.DrawMeshInstanced(mesh, material, worlds, camera, scene);   // no instances yet: nothing
        Assert.Empty(fake.DrawCalls);
        tf.Frame.DrawMesh(mesh, material, Matrix4x4.Identity, camera, scene);   // the plain programs are made
        fake.DrawCalls.Clear();

        worlds.Update<Matrix4x4>([Matrix4x4.Identity, Matrix4x4.CreateTranslation(1, 0, 0), Matrix4x4.CreateScale(-1, 2, 1)]);
        int programs = ShadersCreated(fake);
        tf.Frame.DrawMeshInstanced(mesh, material, worlds, camera, scene, DepthMode.Test, MaterialBlend.Add, colorWrite: false,
            offset: new PolygonOffset(1, 2));
        var call = Assert.Single(fake.DrawCalls);
        Assert.Equal(3, call.InstanceCount);
        Assert.Same(Bolt.Mesh.InstanceLayout, call.InstanceLayout);
        Assert.Equal((mesh.FlatIndexStart, 3), (call.IndexStart, call.IndexCount));
        Assert.Equal(new RenderState(BlendMode.Additive, DepthMode.Test, CullMode.Back, ColorWrite: false, Offset: new PolygonOffset(1, 2)), call.State);
        Assert.Equal(programs + 1, ShadersCreated(fake));
        string vertex = fake.VertexSources[^1];
        Assert.Contains("layout(location = 8) in mat4 aInstanceWorld;", vertex);
        Assert.Contains("worldMatrix = aInstanceWorld;", vertex);

        // The same mesh drawn plainly afterwards uses the plain program, and a second instanced draw makes nothing.
        tf.Frame.DrawMesh(mesh, material, Matrix4x4.Identity, camera, scene);
        tf.Frame.DrawMeshInstanced(mesh, material, worlds, camera, scene);
        Assert.Equal(programs + 1, ShadersCreated(fake));
        Assert.NotEqual(fake.DrawCalls[0].Shader, fake.DrawCalls[1].Shader);
        Assert.Equal(fake.DrawCalls[0].Shader, fake.DrawCalls[2].Shader);
        Assert.Equal(0, fake.DrawCalls[1].InstanceCount);
    }

    [Fact]
    public void An_instanced_mesh_draw_refuses_animated_meshes_and_other_layouts()
    {
        using var scope = new DeviceScope(out var fake);
        using var tf = new TestFrame(fake);
        using var mesh = Bolt.Mesh.Create([V(0), V(1), V(2)], [0u, 1u, 2u]);
        using var skinned = Bolt.Mesh.CreateSkinned([V(0), V(1), V(2)], new BoneWeights[3], [0u, 1u, 2u]);
        using var morphed = Bolt.Mesh.CreateMorphed([V(0), V(1), V(2)], new MorphTarget[3], [0u, 1u, 2u]);
        using var worlds = InstanceBuffer.Create(Bolt.Mesh.InstanceLayout);
        worlds.Update<Matrix4x4>([Matrix4x4.Identity]);
        var (material, camera, scene) = (new Material(), new Camera(), new SceneSettings());

        var e = Assert.Throws<ArgumentException>(() => tf.Frame.DrawMeshInstanced(skinned, material, worlds, camera, scene));
        Assert.Contains("skinned", e.Message);
        e = Assert.Throws<ArgumentException>(() => tf.Frame.DrawMeshInstanced(morphed, material, worlds, camera, scene));
        Assert.Contains("morphed", e.Message);

        using var vectors = InstanceBuffer.Create(new VertexLayout(new VertexElement("aInstanceWorld", VertexFormat.Float4)) { FirstLocation = 8 });
        e = Assert.Throws<ArgumentException>(() => tf.Frame.DrawMeshInstanced(mesh, material, vectors, camera, scene));
        Assert.Contains("Mesh.InstanceLayout", e.Message);
        using var elsewhere = InstanceBuffer.Create(new VertexLayout(new VertexElement("a", VertexFormat.Float4),
            new VertexElement("b", VertexFormat.Float4), new VertexElement("c", VertexFormat.Float4),
            new VertexElement("d", VertexFormat.Float4)) { FirstLocation = 9 });
        Assert.Throws<ArgumentException>(() => tf.Frame.DrawMeshInstanced(mesh, material, elsewhere, camera, scene));

        var gone = InstanceBuffer.Create(Bolt.Mesh.InstanceLayout);
        gone.Dispose();
        Assert.Throws<ObjectDisposedException>(() => tf.Frame.DrawMeshInstanced(mesh, material, gone, camera, scene));
        Assert.Throws<ArgumentNullException>(() => tf.Frame.DrawMeshInstanced(mesh, material, null!, camera, scene));
        Assert.Empty(fake.DrawCalls);
    }
}

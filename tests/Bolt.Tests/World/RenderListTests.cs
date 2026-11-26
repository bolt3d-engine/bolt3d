using System.Numerics;
using Bolt.World;

namespace Bolt.Tests.World;

/// <summary>
/// <see cref="Bolt.World.World.BuildRenderList"/>: which cameras, surfaces and lights a render draws, in which order
/// and with which depth mode, following blitz3d/world.cpp <c>render</c>, model.cpp (queues, auto fade, alpha
/// tween), meshmodel.cpp (frustum cull, surface brushes) and object.cpp (capture and tween). Blitz3D cannot print
/// any of this, so the expectations are read from that source; ties Blitz3D leaves unspecified go by creation
/// order (spec, "Render order").
/// </summary>
public class RenderListTests
{
    /// <summary>A world with a 320x240 default viewport and a camera at the origin looking along +Z.</summary>
    static (Bolt.World.World World, CameraEntity Camera) Scene()
    {
        var w = new Bolt.World.World();
        w.SetDefaultViewport(0, 0, 320, 240);
        return (w, w.CreateCamera());
    }

    static Model Cube(Bolt.World.World w, string name, float z, int order = 0, Entity? parent = null)
    {
        var m = w.CreateCube(parent);
        m.Name = name;
        m.SetPosition(0, 0, z);
        m.Order = order;
        return m;
    }

    /// <summary>The camera's items as "name/surface index/depth/T or O", one string per item.</summary>
    static string[] Describe(CameraPass pass) =>
        pass.Items.Select(i => $"{i.Model.Name}/{IndexOf(i)}/{i.Depth}/{(i.Transparent ? "T" : "O")}").ToArray();

    static int IndexOf(DrawItem i)
    {
        for (var k = 0; k < i.Model.Surfaces.Count; k++)
            if (ReferenceEquals(i.Model.Surfaces[k], i.Surface)) return k;
        return -1;
    }

    [Fact]
    public void Draw_order_follows_world_render()
    {
        var (w, cam) = Scene();
        var neg2 = Cube(w, "neg2", 10, -2);
        var ord1 = Cube(w, "ord1", 10, 1);
        ord1.CreateSurface(new Brush { Alpha = 0.5f }).AddVertex(0, 0, 0);
        ord1.Surfaces[1].AddVertex(1, 0, 0); ord1.Surfaces[1].AddVertex(0, 1, 0); ord1.Surfaces[1].AddTriangle(0, 1, 2);
        var near = Cube(w, "near", 5); near.Alpha = 0.5f;
        var opaque = Cube(w, "opaque", 10);
        var ord2 = Cube(w, "ord2", 10, 2);
        var far = Cube(w, "far", 20); far.Blend = MaterialBlend.Add;
        var neg1 = Cube(w, "neg1", 10, -1);
        var hidden = w.CreatePivot(); hidden.Hidden = true;
        Cube(w, "hiddenChild", 10, 0, hidden);
        Cube(w, "hiddenSelf", 10).Hidden = true;
        Cube(w, "alpha0", 10).Alpha = 0;
        Cube(w, "alphaNeg", 10).Alpha = -1;
        Cube(w, "fadedOut", 10).AutoFade(1, 5);
        Cube(w, "behind", -10);
        _ = (neg2, near, opaque, ord2, far, neg1);

        var list = w.BuildRenderList(1, 320, 240);
        var pass = Assert.Single(list.Cameras);
        Assert.Same(cam, pass.Camera);
        Assert.Equal(
        [
            "ord2/0/None/O",
            "ord1/0/None/O", "ord1/1/None/T",
            "opaque/0/TestAndWrite/O",
            "far/0/Test/T", "near/0/Test/T",
            "neg1/0/None/O",
            "neg2/0/None/O",
        ], Describe(pass));
        Assert.Equal(MaterialBlend.Add, pass.Items[4].Blend);
        Assert.Equal(MaterialBlend.Alpha, pass.Items[5].Blend);
        Assert.Equal(0.5f, pass.Items[5].Alpha);
        Assert.Equal(1f, pass.Items[0].Alpha);
    }

    [Fact]
    public void Transparent_models_go_far_to_near_by_entity_distance_then_creation_order()
    {
        var (w, cam) = Scene();
        cam.SetPosition(0, 0, -5);
        foreach (var (name, x, z) in new[] { ("a", 0f, 10f), ("b", 0f, 30f), ("c", 3f, 4f), ("d", 0f, 20f), ("e", -3f, 4f), ("f", 0f, 15f) })
        {
            var m = Cube(w, name, z);
            m.SetPosition(x, 0, z);
            m.Alpha = 0.25f;
        }
        var pass = Assert.Single(w.BuildRenderList(1, 320, 240).Cameras);
        // distances 15, 35, 9.49, 25, 9.49, 20; c and e tie
        Assert.Equal(["b", "d", "f", "a", "c", "e"], pass.Items.Select(i => i.Model.Name).ToArray());
        Assert.All(pass.Items, i => Assert.Equal(DepthMode.Test, i.Depth));
    }

    [Fact]
    public void Surfaces_of_one_model_come_out_last_created_first()
    {
        // model.cpp renderQueue pops each queue from the back
        var (w, _) = Scene();
        var m = Cube(w, "m", 10);
        var s1 = m.CreateSurface();
        s1.AddVertex(0, 0, 0); s1.AddVertex(1, 0, 0); s1.AddVertex(0, 1, 0); s1.AddTriangle(0, 1, 2);
        var s2 = m.CreateSurface(new Brush { Alpha = 0.5f });
        s2.AddVertex(0, 0, 0); s2.AddVertex(1, 0, 0); s2.AddVertex(0, 1, 0); s2.AddTriangle(0, 1, 2);
        var s3 = m.CreateSurface(new Brush { Alpha = 0.5f });
        s3.AddVertex(0, 0, 0); s3.AddVertex(1, 0, 0); s3.AddVertex(0, 1, 0); s3.AddTriangle(0, 1, 2);
        var pass = Assert.Single(w.BuildRenderList(1, 320, 240).Cameras);
        Assert.Equal(["m/1/TestAndWrite/O", "m/0/TestAndWrite/O", "m/3/Test/T", "m/2/Test/T"], Describe(pass));
    }

    [Fact]
    public void Entity_and_surface_brushes_combine_for_the_queue()
    {
        var (w, _) = Scene();
        var surfAlpha = Cube(w, "surfAlpha", 10);
        surfAlpha.Surfaces[0].Paint(new Brush { Alpha = 0.5f });
        var surfAdd = Cube(w, "surfAdd", 10);
        surfAdd.Surfaces[0].Paint(new Brush { Blend = MaterialBlend.Add });
        var entityMultiply = Cube(w, "entityMultiply", 10);
        entityMultiply.Surfaces[0].Paint(new Brush { Blend = MaterialBlend.Add });
        entityMultiply.Blend = MaterialBlend.Multiply;     // the entity's blend wins when set
        var vertexAlpha = Cube(w, "vertexAlpha", 10);
        vertexAlpha.Effects = MaterialEffects.VertexAlpha;      // effects are or-ed
        var alphaBlendOpaque = Cube(w, "alphaBlendOpaque", 10);
        alphaBlendOpaque.Blend = MaterialBlend.Alpha;      // blend 1 without anything transparent stays opaque
        var both = Cube(w, "both", 10);
        both.Surfaces[0].Paint(new Brush { Alpha = 0.8f });
        both.Alpha = 0.5f;                               // alphas multiply: still transparent

        // textures: a single alpha texture makes a surface transparent; an entity texture with a picture replaces the
        // surface's in its layer; a surface texture in another layer is kept (two layers: blend 0 no longer looks)
        var alphaTexture = WorldTexture.Create(4, 4, WorldTexture.FlagColor | WorldTexture.FlagAlpha);
        var plainTexture = WorldTexture.Create(4, 4, WorldTexture.FlagColor);
        var surfTexture = Cube(w, "surfTexture", 10);
        var b1 = new Brush(); b1.SetTexture(alphaTexture); surfTexture.Surfaces[0].Paint(b1);
        var entityTexture = Cube(w, "entityTexture", 10);
        entityTexture.Surfaces[0].Paint(b1);
        entityTexture.SetTexture(plainTexture);
        var twoLayers = Cube(w, "twoLayers", 10);
        twoLayers.Surfaces[0].Paint(b1);
        twoLayers.SetTexture(plainTexture, 0, 1);
        var twoLayersAlpha = Cube(w, "twoLayersAlpha", 10);
        twoLayersAlpha.Surfaces[0].Paint(b1);
        twoLayersAlpha.SetTexture(plainTexture, 0, 1);
        twoLayersAlpha.Blend = MaterialBlend.Alpha;           // blend 1 looks at every layer

        var items = Assert.Single(w.BuildRenderList(1, 320, 240).Cameras).Items.ToDictionary(i => i.Model.Name);
        Assert.True(items["surfTexture"].Transparent);
        Assert.False(items["entityTexture"].Transparent);
        Assert.False(items["twoLayers"].Transparent);
        Assert.True(items["twoLayersAlpha"].Transparent);
        Assert.Equal((true, MaterialBlend.Alpha), (items["surfAlpha"].Transparent, items["surfAlpha"].Blend));
        Assert.Equal((true, MaterialBlend.Add), (items["surfAdd"].Transparent, items["surfAdd"].Blend));
        Assert.Equal((true, MaterialBlend.Multiply), (items["entityMultiply"].Transparent, items["entityMultiply"].Blend));
        Assert.Equal((true, MaterialBlend.Alpha), (items["vertexAlpha"].Transparent, items["vertexAlpha"].Blend));
        Assert.Equal((false, MaterialBlend.Replace), (items["alphaBlendOpaque"].Transparent, items["alphaBlendOpaque"].Blend));
        Assert.Equal((true, 0.5f), (items["both"].Transparent, items["both"].Alpha));   // Alpha = the entity's
    }

    [Fact]
    public void Auto_fade_scales_alpha_between_near_and_far()
    {
        var (w, _) = Scene();
        var half = Cube(w, "half", 10); half.AutoFade(5, 15);          // t = 1 - (10-5)/(15-5) = 0.5
        var inside = Cube(w, "inside", 10); inside.AutoFade(20, 30);    // nearer than near: untouched
        var gone = Cube(w, "gone", 10); gone.AutoFade(5, 10);           // at far: not drawn
        var faint = Cube(w, "faint", 10); faint.AutoFade(0, 10.0001f); faint.Alpha = 0.5f;
        _ = gone;
        var items = Assert.Single(w.BuildRenderList(1, 320, 240).Cameras).Items.ToDictionary(i => i.Model.Name);
        Assert.Equal((true, 0.5f), (items["half"].Transparent, items["half"].Alpha));
        Assert.Equal((false, 1f), (items["inside"].Transparent, items["inside"].Alpha));
        Assert.False(items.ContainsKey("gone"));
        Assert.True(items["faint"].Alpha > 0 && items["faint"].Alpha < 0.0001f);
    }

    [Fact]
    public void Frustum_culling_and_empty_meshes_draw_nothing()
    {
        var (w, _) = Scene();
        Cube(w, "behind", -10);
        Cube(w, "side", 10).SetPosition(30, 0, 10);
        Cube(w, "beyondFar", 1010);
        var empty = w.CreateModel(); empty.Name = "empty";
        var noTris = w.CreateModel(); noTris.Name = "noTris";
        var s = noTris.CreateSurface(); s.AddVertex(0, 0, 10); s.AddVertex(1, 0, 10); s.AddVertex(0, 1, 10);
        var emptySurface = Cube(w, "emptySurface", 10); emptySurface.CreateSurface();
        var culledBox = Cube(w, "cullBox", -10);
        MeshOps.SetCullBox(culledBox, -1, -1, 18, 2, 2, 2);   // the cull box, not the mesh, decides
        var pass = Assert.Single(w.BuildRenderList(1, 320, 240).Cameras);
        Assert.Equal(["emptySurface/0/TestAndWrite/O", "cullBox/0/TestAndWrite/O"], Describe(pass));
    }

    [Fact]
    public void Cameras_by_order_highest_first_then_creation_order()
    {
        var w = new Bolt.World.World();
        w.SetDefaultViewport(0, 0, 320, 240);
        var c1 = w.CreateCamera(); c1.Name = "c1";
        var c2 = w.CreateCamera(); c2.Name = "c2"; c2.Order = 5;
        var parent = w.CreatePivot();
        var c3 = w.CreateCamera(parent); c3.Name = "c3";
        var c4 = w.CreateCamera(); c4.Name = "c4"; c4.Order = -1;
        var c5 = w.CreateCamera(); c5.Name = "c5"; c5.Hidden = true;
        var c6 = w.CreateCamera(); c6.Name = "c6"; c6.ProjectionMode = CameraProjection.None;
        var c7 = w.CreateCamera(); c7.Name = "c7"; c7.SetViewport(0, 0, 0, 240);
        var c8 = w.CreateCamera(); c8.Name = "c8"; c8.SetViewport(5, 5, 100, 0);
        var c0 = w.CreateCamera(); c0.Name = "c0";
        c1.SetParent(c0);   // tree order differs from creation order; creation order decides
        _ = (c3, c4, c5, c6, c7, c8);
        var list = w.BuildRenderList(1, 320, 240);
        Assert.Equal(["c2", "c1", "c3", "c0", "c4"], list.Cameras.Select(p => p.Camera.Name).ToArray());
    }

    [Fact]
    public void Each_camera_has_its_own_items()
    {
        var w = new Bolt.World.World();
        w.SetDefaultViewport(0, 0, 320, 240);
        var front = w.CreateCamera(); front.Name = "front";
        var back = w.CreateCamera(); back.Name = "back"; back.Turn(0, 180, 0);
        Cube(w, "ahead", 10);
        Cube(w, "astern", -10);
        var t = Cube(w, "fading", 10); t.AutoFade(5, 15);
        var list = w.BuildRenderList(1, 320, 240);
        Assert.Equal(2, list.Cameras.Count);
        Assert.Equal(["ahead/0/TestAndWrite/O", "fading/0/Test/T"], Describe(list.Cameras[0]));
        Assert.Equal(["astern/0/TestAndWrite/O"], Describe(list.Cameras[1]));
    }

    [Fact]
    public void Lights_are_the_visible_lights_in_tree_order()
    {
        var (w, _) = Scene();
        var p = w.CreatePivot();
        var l1 = w.CreateLight(LightKind.Point);
        var l2 = w.CreateLight(LightKind.Spot, p);
        var l3 = w.CreateLight(); l3.Hidden = true;
        var hiddenParent = w.CreatePivot(); hiddenParent.Hidden = true;
        w.CreateLight(LightKind.Directional, hiddenParent);
        var l4 = w.CreateLight();
        l4.SetPosition(1, 2, 3);
        l4.Turn(0, 90, 0);
        var list = w.BuildRenderList(1, 320, 240);
        Assert.Equal(new Entity[] { l2, l1, l4 }, list.Lights.Select(l => (Entity)l.Light).ToArray());
        Assert.Equal(l4.WorldMatrix, list.Lights[2].Transform);
        _ = l3;
    }

    [Fact]
    public void An_empty_world_or_a_zero_size_viewport_gives_an_empty_list()
    {
        var w = new Bolt.World.World();
        var empty = w.BuildRenderList(1, 320, 240);
        Assert.Empty(empty.Cameras);
        Assert.Empty(empty.Lights);
        Assert.True(empty.IsEmpty);

        var cam = w.CreateCamera();           // follows the target: a 0x0 target has nothing to draw into
        Cube(w, "a", 10);
        Assert.True(w.BuildRenderList(1, 0, 0).IsEmpty);
        cam.SetViewport(0, 0, 320, 240);
        Assert.False(w.BuildRenderList(0.5f, 320, 240).IsEmpty);
        cam.SetViewport(10, 10, -5, 240);
        Assert.True(w.BuildRenderList(1, 320, 240).IsEmpty);
    }

    [Fact]
    public void Tween_interpolates_between_captured_and_current_transforms()
    {
        var (w, cam) = Scene();
        var parent = w.CreatePivot();
        var m = Cube(w, "m", 10, 0, parent);
        cam.SetPosition(0, 0, -2);
        w.Capture();
        m.SetPosition(4, 0, 10);
        m.SetRotation(0, 90, 0);
        m.SetScale(3, 1, 1);
        cam.SetPosition(0, 0, -6);

        Matrix4x4 ItemAt(float tween) => Assert.Single(Assert.Single(w.BuildRenderList(tween, 320, 240).Cameras).Items).Transform;

        var t0 = ItemAt(0);
        Assert.Equal(new Vector3(0, 0, 10), t0.Translation);
        Assert.Equal(1f, t0.M11, 5);
        Assert.Equal(0f, t0.M13, 5);
        var t5 = ItemAt(0.5f);
        Assert.Equal(new Vector3(2, 0, 10), t5.Translation);
        // yaw 45 (slerp half way) and scale 2 on X: the X axis is 2 * (cos 45, 0, +-sin 45), the sign of yaw 90's
        var final = m.WorldMatrix;
        Assert.Equal(2 * MathF.Sqrt(0.5f), t5.M11, 5);
        Assert.Equal(2 * MathF.Sqrt(0.5f) * MathF.Sign(final.M13), t5.M13, 5);
        Assert.Equal(1f, t5.M22, 5);
        Assert.Equal(final, ItemAt(1));
        Assert.Equal(new Vector3(0, 0, -4), Assert.Single(w.BuildRenderList(0.5f, 320, 240).Cameras).Transform.Translation);
        Assert.Equal(cam.WorldMatrix, Assert.Single(w.BuildRenderList(1, 320, 240).Cameras).Transform);

        // the parent was captured at the origin and is now at y 10: half way it is at y 5, and the child with it
        parent.SetPosition(0, 10, 0);
        Assert.Equal(new Vector3(2, 5, 10), ItemAt(0.5f).Translation);
    }

    [Fact]
    public void Tween_composes_with_the_parents_render_transform()
    {
        var (w, _) = Scene();
        var parent = w.CreatePivot();
        var m = Cube(w, "m", 10, 0, parent);
        w.Capture();
        parent.SetPosition(0, 4, 0);
        m.SetPosition(2, 0, 10);
        var item = Assert.Single(Assert.Single(w.BuildRenderList(0.5f, 320, 240).Cameras).Items);
        Assert.Equal(new Vector3(1, 2, 10), item.Transform.Translation);
    }

    [Fact]
    public void Entities_not_captured_render_at_their_current_transform()
    {
        var (w, _) = Scene();
        var hidden = Cube(w, "h", 10);
        hidden.Hidden = true;
        w.Capture();                         // CaptureWorld only captures visible entities
        hidden.Hidden = false;
        hidden.SetPosition(4, 0, 10);
        var fresh = Cube(w, "fresh", 10);    // created after the capture
        fresh.SetPosition(-4, 0, 10);
        var copy = fresh.Copy();             // a copy is not captured either
        copy.Name = "copy";
        var items = Assert.Single(w.BuildRenderList(0.25f, 320, 240).Cameras).Items.ToDictionary(i => i.Model.Name);
        Assert.Equal(new Vector3(4, 0, 10), items["h"].Transform.Translation);
        Assert.Equal(new Vector3(-4, 0, 10), items["fresh"].Transform.Translation);
        Assert.Equal(new Vector3(-4, 0, 10), items["copy"].Transform.Translation);
    }

    [Fact]
    public void Alpha_tweens_from_the_captured_alpha()
    {
        var (w, _) = Scene();
        var m = Cube(w, "m", 10);
        m.Alpha = 0.5f;                       // never captured: the captured alpha is 1 (model.cpp)
        Assert.Equal(0.75f, Assert.Single(Assert.Single(w.BuildRenderList(0.5f, 320, 240).Cameras).Items).Alpha);
        w.Capture();
        m.Alpha = 0;
        var item = Assert.Single(Assert.Single(w.BuildRenderList(0.5f, 320, 240).Cameras).Items);
        Assert.Equal((0.25f, true), (item.Alpha, item.Transparent));
        Assert.Empty(Assert.Single(w.BuildRenderList(1, 320, 240).Cameras).Items);   // alpha 0 at tween 1: skipped
        m.Alpha = 1;
        w.Capture();
        m.Alpha = 0;
        item = Assert.Single(Assert.Single(w.BuildRenderList(0.5f, 320, 240).Cameras).Items);
        Assert.Equal((0.5f, true), (item.Alpha, item.Transparent));
    }

    [Fact]
    public void World_settings_have_Blitz3D_defaults()
    {
        var w = new Bolt.World.World();
        Assert.Equal(new Vector3(0.5f, 0.5f, 0.5f), w.Ambient);
        Assert.False(w.Wireframe);
        Assert.Equal(LightingMode.PerVertex, w.Lighting);
        Assert.Equal(32, w.MaxLights);
        w.SetAmbient(new Color(255, 51, 0));
        Assert.Equal(new Vector3(1, 51 * (1f / 255), 0), w.Ambient);
        w.Update();                           // nothing to update yet (no collisions or animation): must not throw
        w.Update(0.5f);
    }
}

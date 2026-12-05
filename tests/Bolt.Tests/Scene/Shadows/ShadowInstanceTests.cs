using System.Numerics;
using Bolt.Graphics.Gpu;
using Bolt.Scene;

namespace Bolt.Tests.Scene.Shadows;

/// <summary>
/// Shadows meet the other Milestone 5 tracks on the fake device (task H5, the merge): instances share their shadow
/// settings through their group and are drawn into a shadow map with one instanced depth draw per surface per tile;
/// the caster pass ignores the camera's clip plane and draws the surfaces that show the scene texture.
/// </summary>
[Collection("GraphicsDevice")]
public class ShadowInstanceTests
{
    const int Size = 64;
    const string AtlasSize = "4096x4096";

    /// <summary>A camera at (0, 20, -30) looking at the origin and a spot light at (0, 40, 0) shining down that casts
    /// shadows (one map).</summary>
    static (World World, CameraEntity Camera, LightEntity Light) Scene()
    {
        var w = new World();
        w.SetDefaultViewport(0, 0, Size, Size);
        var cam = w.CreateCamera();
        cam.SetPosition(0, 20, -30);
        cam.PointAt(Vector3.Zero);
        var light = w.CreateLight(LightKind.Spot);
        light.SetPosition(0, 40, 0);
        light.PointAt(new Vector3(0, 0, 0.001f));
        light.SetConeAngles(0, 120);
        light.Range = 20;
        light.Shadows = true;
        return (w, cam, light);
    }

    /// <summary>The draws into the atlas (target <see cref="AtlasSize"/>), as the fake device logged them.</summary>
    static List<string> AtlasDraws(FakeGpuDevice fake)
    {
        var result = new List<string>();
        var target = "";
        foreach (var c in fake.Calls)
        {
            if (c.StartsWith("SetTarget ", StringComparison.Ordinal)) target = c.Split(' ')[2];
            else if (target == AtlasSize && c.StartsWith("Draw ", StringComparison.Ordinal)) result.Add(c);
        }
        return result;
    }

    /// <summary>300 cubes on a 20 x 15 grid around the origin, made by <paramref name="make"/> from the first.</summary>
    static List<Model> Grid(World w, Func<Model, Model> make)
    {
        var first = w.CreateCube();
        var all = new List<Model> { first };
        for (var i = 1; i < 300; i++) all.Add(make(first));
        for (var i = 0; i < 300; i++) all[i].SetPosition(-19 + 2 * (i % 20), 1, -14 + 2 * (i / 20));
        return all;
    }

    [Fact]
    public void Three_hundred_instances_cast_with_one_instanced_depth_draw_per_surface_per_tile()
    {
        using var scope = new DeviceScope(out var fake);
        var (w, _, _) = Scene();
        var cubes = Grid(w, first => first.CopyInstance());
        Assert.Single(cubes[0].Surfaces);
        fake.Calls.Clear();
        fake.DrawCalls.Clear();
        using (var tf = new TestFrame(fake, Size, Size)) w.Render(tf.Frame);
        var draws = AtlasDraws(fake);
        Assert.Single(draws);                                 // one surface, one tile
        Assert.Contains("instances=300", draws[0]);
        var depth = Assert.Single(fake.DrawCalls, d => !d.State.ColorWrite);
        Assert.Equal(300, depth.InstanceCount);
        w.Dispose();
    }

    /// <summary>A hidden member draws nothing, its shadow included: the others still cast in one draw.</summary>
    [Fact]
    public void Three_hundred_instances_with_one_hidden_cast_two_hundred_and_ninety_nine()
    {
        using var scope = new DeviceScope(out var fake);
        var (w, _, _) = Scene();
        var cubes = Grid(w, first => first.CopyInstance());
        cubes[150].Hidden = true;
        fake.Calls.Clear();
        using (var tf = new TestFrame(fake, Size, Size)) w.Render(tf.Frame);
        Assert.Contains("instances=299", Assert.Single(AtlasDraws(fake)));
        w.Dispose();
    }

    /// <summary>A group that sways, or whose texture is masked, still casts with one instanced depth draw: the sway and
    /// the alpha test are the shader's, per copy.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_swaying_or_masked_group_casts_with_one_instanced_draw(bool masked)
    {
        using var scope = new DeviceScope(out var fake);
        var (w, _, _) = Scene();
        var cubes = Grid(w, first => first.CopyInstance());
        if (masked)
        {
            var leaf = WorldTexture.Create(2, 2, TextureFlags.Masked);
            leaf.SetPixels(0, [Color.White, Color.Transparent, Color.Transparent, Color.White]);
            cubes[0].SetTexture(leaf);
        }
        else
        {
            cubes[7].Sway = (0.2f, 1);                         // through any member: the group's brush
        }
        Assert.Equal(cubes[0].Sway, cubes[299].Sway);
        fake.DrawCalls.Clear();
        using (var tf = new TestFrame(fake, Size, Size)) w.Render(tf.Frame);
        var depth = Assert.Single(fake.DrawCalls, d => !d.State.ColorWrite);
        Assert.Equal(300, depth.InstanceCount);
        if (masked) Assert.True(depth.TextureCount > 0);       // textures bound for the alpha test (holes: GPU test)
        w.Dispose();
    }

    [Fact]
    public void Plain_copies_cast_with_one_draw_each()
    {
        using var scope = new DeviceScope(out var fake);
        var (w, _, _) = Scene();
        Grid(w, first => first.Copy());
        fake.Calls.Clear();
        using (var tf = new TestFrame(fake, Size, Size)) w.Render(tf.Frame);
        Assert.Equal(300, AtlasDraws(fake).Count);
        w.Dispose();
    }

    [Fact]
    public void Instances_share_whether_they_cast_and_receive_and_a_copy_has_its_own()
    {
        using var scope = new DeviceScope(out var fake);
        var (w, _, _) = Scene();
        var original = w.CreateCube();
        var a = original.CopyInstance();
        var b = a.CopyInstance();
        Assert.False(original.CastsShadowsSet);
        b.CastsShadows = false;
        Assert.False(original.CastsShadows);
        Assert.False(a.CastsShadows);
        Assert.True(original.CastsShadowsSet);
        original.ReceivesShadows = false;
        Assert.False(b.ReceivesShadows);
        var copy = a.Copy();                                  // an ordinary copy: its own settings, as they were
        copy.CastsShadows = true;
        copy.ReceivesShadows = true;
        Assert.False(a.CastsShadows);
        Assert.False(a.ReceivesShadows);
        // freeing the original leaves the others sharing
        original.Free();
        a.ReceivesShadows = true;
        Assert.True(b.ReceivesShadows);

        // a group that does not cast draws nothing into the map
        b.CastsShadows = false;
        fake.Calls.Clear();
        copy.Free();
        using (var tf = new TestFrame(fake, Size, Size)) w.Render(tf.Frame);
        Assert.Empty(AtlasDraws(fake));
        w.Dispose();
    }

    [Fact]
    public void An_instance_made_after_the_setting_starts_with_it()
    {
        using var scope = new DeviceScope(out _);
        var w = new World();
        var original = w.CreateCube();
        original.ReceivesShadows = false;
        original.CastsShadows = false;
        var a = original.CopyInstance();                      // the group is made here, from the original's settings
        Assert.False(a.ReceivesShadows);
        Assert.False(a.CastsShadows);
        Assert.True(a.CastsShadowsSet);
        w.Dispose();
    }

    /// <summary>A surface that shows the scene texture (<see cref="World.SceneTexture"/>) is drawn as a last group,
    /// after the pass's other items, from a copy of the picture: it receives shadows like the others, and casts.</summary>
    [Fact]
    public void A_surface_showing_the_scene_texture_receives_and_casts()
    {
        using var scope = new DeviceScope(out var fake);
        var (w, _, _) = Scene();
        var floor = w.CreateCube();
        floor.SetScale(20, 0.5f, 20);
        floor.SetPosition(0, -0.5f, 0);
        var water = w.CreateCube();
        water.SetScale(5, 0.1f, 5);
        water.SetTexture(w.SceneTexture);
        fake.Calls.Clear();
        fake.DrawCalls.Clear();
        using (var tf = new TestFrame(fake, Size, Size)) w.Render(tf.Frame);
        Assert.Single(w.BuildRenderList(1, Size, Size).Cameras[0].SceneItems);
        var colour = fake.DrawCalls.Where(d => d.State.ColorWrite && d.IndexCount > 0).ToList();
        Assert.True(colour.Count >= 2, $"{colour.Count} colour draws");
        Assert.All(colour, d => Assert.True(d.ShadowTexture.IsValid));   // the last of them is the water
        Assert.Equal(2, AtlasDraws(fake).Count);              // floor and water cast
        w.Dispose();
    }

    [Fact]
    public void Instances_receive_in_the_camera_pass_and_their_batch_says_so()
    {
        using var scope = new DeviceScope(out var fake);
        var (w, _, _) = Scene();
        var cubes = Grid(w, first => first.CopyInstance());
        fake.DrawCalls.Clear();
        using (var tf = new TestFrame(fake, Size, Size)) w.Render(tf.Frame);
        var colour = fake.DrawCalls.Where(d => d.State.ColorWrite).ToList();
        Assert.Contains(colour, d => d.InstanceCount > 1);
        Assert.All(colour, d => Assert.True(d.ShadowTexture.IsValid));
        cubes[5].ReceivesShadows = false;                     // through any member: none receives
        fake.DrawCalls.Clear();
        using (var tf = new TestFrame(fake, Size, Size)) w.Render(tf.Frame);
        Assert.All(fake.DrawCalls.Where(d => d.State.ColorWrite), d => Assert.False(d.ShadowTexture.IsValid));
        w.Dispose();
    }
}

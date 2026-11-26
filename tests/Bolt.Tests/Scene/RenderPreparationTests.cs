using System.Numerics;
using Bolt.Scene;

namespace Bolt.Tests.Scene;

/// <summary>
/// What <see cref="World.Render"/> prepares without drawing: the combined brush of a surface on an entity
/// (blitz3d/brush.cpp <c>Brush(a,b)</c>), cameras whose viewport follows the target, and nothing touching a device
/// while a world is built headless.
/// </summary>
public class RenderPreparationTests
{
    [Fact]
    public void Combine_follows_brush_cpp()
    {
        // brush.cpp:58-80, a = surface brush, b = entity (render) brush
        var w = new World();
        var surface = new Brush { Rgb = new Vector3(0.5f, 1, 0.25f), Alpha = 0.8f, Shininess = 0.25f,
            Blend = MaterialBlend.Add, Effects = MaterialEffects.FullBright };
        var entity = new Brush { Rgb = new Vector3(0.5f, 0.5f, 2), Alpha = 0.9f, Shininess = 0.5f,
            Effects = MaterialEffects.NoFog };
        var t0 = WorldTexture.Create(2, 2, TextureFlags.Color);
        var t1 = WorldTexture.Create(2, 2, TextureFlags.Color | TextureFlags.Masked, frames: 2);
        var t2 = WorldTexture.Create(2, 2, TextureFlags.Color);
        surface.SetTexture(t0, 0, 0);
        surface.SetTexture(t2, 0, 1);
        entity.SetTexture(t1, 1, 0);        // entity texture with a picture replaces the surface's layer 0
        entity.SetTexture(t2, 5, 1);        // frame 5 does not exist: no picture, the surface's layer 1 stays
        entity.SetTexture(t0, 0, 3);        // a layer beyond the surface's: max_tex grows

        var c = new CombinedBrush();
        surface.Combine(entity, 0.5f, c);   // 0.5: the entity's render alpha (tween, fade), not entity.Alpha
        Assert.Equal(new Vector3(0.25f, 0.5f, 0.5f), c.Rgb);       // colours multiply
        Assert.Equal(0.8f * 0.5f, c.Alpha);                          // alphas multiply
        Assert.Equal(0.75f, c.Shininess);                            // shininess adds
        Assert.Equal(MaterialBlend.Add, c.Blend);                    // entity blend 0: the surface's
        Assert.Equal(MaterialEffects.FullBright | MaterialEffects.NoFog | Brush.AlphaTestEffect, c.Effects);   // or-ed; masked layer 0
        Assert.Equal(4, c.LayerCount);
        Assert.Same(t1, c.Textures[0]); Assert.Equal(1, c.Frames[0]);
        Assert.Same(t2, c.Textures[1]); Assert.Equal(0, c.Frames[1]);
        Assert.Null(c.Textures[2]);
        Assert.Same(t0, c.Textures[3]); Assert.Equal(0, c.Frames[3]);

        entity.Blend = MaterialBlend.Multiply;                       // the entity's blend wins when set
        surface.Combine(entity, 1, c);
        Assert.Equal(MaterialBlend.Multiply, c.Blend);
        Assert.Equal(c.Blend, surface.CombinedBlend(entity, 1));     // the render list's queue decision is the same
        _ = w;
    }

    [Fact]
    public void Combine_blend_rules_match_getBlend()
    {
        var alphaTexture = WorldTexture.Create(2, 2, TextureFlags.Color | TextureFlags.Alpha);
        var c = new CombinedBrush();
        var surface = new Brush();
        var entity = new Brush();
        surface.Combine(entity, 1, c);
        Assert.Equal(MaterialBlend.Replace, c.Blend);
        surface.Combine(entity, 0.99f, c);                           // entity alpha below 1
        Assert.Equal(MaterialBlend.Alpha, c.Blend);
        entity.SetTexture(alphaTexture);                             // one transparent texture
        surface.Combine(entity, 1, c);
        Assert.Equal(MaterialBlend.Alpha, c.Blend);
        surface.Effects = MaterialEffects.VertexAlpha;
        entity.Free(); entity = new Brush();
        surface.Combine(entity, 1, c);                               // vertex alpha from either side
        Assert.Equal(MaterialBlend.Alpha, c.Blend);
    }

    [Fact]
    public void A_camera_whose_viewport_was_never_set_follows_the_target()
    {
        var w = new World();                              // no SetDefaultViewport
        var follows = w.CreateCamera();
        var set = w.CreateCamera();
        set.SetViewport(0, 0, 0, 0);                                 // explicitly empty: draws nothing
        Assert.True(follows.FollowsTarget);
        Assert.False(set.FollowsTarget);

        var list = w.BuildRenderList(1, 200, 100);
        var pass = Assert.Single(list.Cameras);
        Assert.Same(follows, pass.Camera);
        Assert.Equal(new Rect(0, 0, 200, 100), follows.Viewport);
        Assert.Equal(new Vector3(100, 50, 1), follows.Project(new Vector3(0, 0, 10)));

        w.SetDefaultViewport(0, 0, 0, 0);                            // set (even to nothing): new cameras use it
        Assert.False(w.CreateCamera().FollowsTarget);
        follows.SetViewport(1, 2, 3, 4);
        Assert.False(follows.FollowsTarget);
        Assert.Same(follows, Assert.Single(w.BuildRenderList(1, 200, 100).Cameras).Camera);   // the 0x0 ones draw nothing
        Assert.Equal(new Rect(1, 2, 3, 4), follows.Viewport);                               // set: no longer follows
    }

    [Fact]
    public void Building_a_world_needs_no_device()
    {
        // World layer stays headless: textures have no frames, and building the render list touches nothing.
        var w = new World();
        w.SetDefaultViewport(0, 0, 64, 64);
        w.CreateCamera();
        var cube = w.CreateCube();
        cube.SetPosition(0, 0, 5);
        cube.SetTexture(WorldTexture.Create(4, 4));
        Assert.Single(Assert.Single(w.BuildRenderList(1, 64, 64).Cameras).Items.Select(i => i.Model).Distinct());
        Assert.Null(cube.Surfaces[0].GpuMesh);
        w.ReleaseGraphics();                                         // nothing to release: no throw
    }
}

/// <summary>Uploads of world textures and the live resource count, on the fake device.</summary>
[Collection("GraphicsDevice")]
public class RenderPreparationDeviceTests
{
    [Fact]
    public void World_textures_are_mipmapped_linear_anisotropic_and_repeat_unless_clamped()
    {
        using var scope = new DeviceScope(out var fake);
        fake.MaxAnisotropy = 16;
        var t = WorldTexture.Create(4, 4, TextureFlags.Color | TextureFlags.ClampU);
        var frame = t.GetFrame()!;
        Assert.Equal(TextureFilter.Linear, frame.Filter);
        Assert.Equal((TextureWrap.Clamp, TextureWrap.Repeat), (frame.WrapU, frame.WrapV));
        Assert.Equal(8f, frame.Anisotropy);
        Assert.Contains(fake.Calls, c => c.StartsWith("GenerateMipmaps"));

        var v = WorldTexture.Create(4, 4, TextureFlags.ClampV).GetFrame()!;   // mipmaps even without the flag
        Assert.Equal((TextureWrap.Repeat, TextureWrap.Clamp), (v.WrapU, v.WrapV));

        fake.MaxAnisotropy = 1;                                      // no anisotropic filtering on this GPU
        Assert.Equal(1f, WorldTexture.Create(4, 4).GetFrame()!.Anisotropy);
    }

    [Fact]
    public void The_live_resource_count_follows_creation_and_disposal()
    {
        using var scope = new DeviceScope(out _);
        var before = Diagnostics.LiveGraphicsResources;
        var texture = Texture.Create(2, 2);
        using var mesh = Bolt.Mesh.Create([new Vertex3D(), new Vertex3D(), new Vertex3D()], [0u, 1u, 2u]);
        Assert.Equal(before + 2, Diagnostics.LiveGraphicsResources);
        texture.Dispose();
        texture.Dispose();
        Assert.Equal(before + 1, Diagnostics.LiveGraphicsResources);
        mesh.Dispose();
        Assert.Equal(before, Diagnostics.LiveGraphicsResources);
    }

    [Fact]
    public void A_surface_is_drawn_with_the_blend_it_was_queued_with()
    {
        // Requested Alpha with a transparent texture in layer 0 whose frame does not exist and an opaque one in layer 1:
        // brush.cpp's getBlend sees the transparent texture (Alpha, the transparent queue), the mesh layer alone would see
        // no transparent layer with a picture (Replace). The renderer must draw with the world layer's decision.
        using var scope = new DeviceScope(out var fake);
        using var tf = new TestFrame(fake, 64, 64);
        var w = new World();
        w.SetDefaultViewport(0, 0, 64, 64);
        w.CreateCamera();
        var model = w.CreateModel();
        model.SetPosition(0, 0, 5);
        var brush = new Brush();
        brush.SetTexture(WorldTexture.Create(2, 2, TextureFlags.Color | TextureFlags.Alpha), frame: 5, index: 0);
        brush.SetTexture(WorldTexture.Create(2, 2, TextureFlags.Color), frame: 0, index: 1);
        var s = model.CreateSurface(brush);
        s.AddVertex(-1, 1, 0); s.AddVertex(1, 1, 0); s.AddVertex(1, -1, 0);
        s.AddTriangle(0, 1, 2);
        model.Blend = MaterialBlend.Alpha;
        var item = Assert.Single(Assert.Single(w.BuildRenderList(1, 64, 64).Cameras).Items);
        Assert.Equal(DepthMode.Test, item.Depth);                       // queued transparent: no depth write
        w.Render(tf.Frame);
        var call = fake.DrawCalls[^1];
        Assert.Equal(BlendMode.Alpha, call.State.Blend);
        Assert.Equal(DepthMode.Test, call.State.Depth);
    }

    [Theory]
    [InlineData(0, 0f)]
    [InlineData(1, 1f)]
    [InlineData(2, 0f)]
    [InlineData(3, 1f)]   // gxscene.cpp:136 tests the TEX_COORDS2 bit (1): 3 selects set 1
    public void TextureCoords_selects_the_set_by_its_lowest_bit(int coords, float set)
    {
        using var scope = new DeviceScope(out var fake);
        fake.UniformArrayLengths["uLayerInfo"] = 8;
        using var tf = new TestFrame(fake, 64, 64);
        var w = new World();
        w.SetDefaultViewport(0, 0, 64, 64);
        w.CreateCamera();
        var cube = w.CreateCube();
        cube.SetPosition(0, 0, 5);
        var t = WorldTexture.Create(2, 2);
        t.CoordSet = coords;
        cube.SetTexture(t);
        w.Render(tf.Frame);
        Assert.Equal(set, fake.Uniforms.Last(kv => kv.Key.name == "uLayerInfo").Value[1]);
    }

    [Fact]
    public void Antialiasing_on_a_device_without_multisampling_renders_plainly()
    {
        using var scope = new DeviceScope(out var fake);
        fake.MaxSamples = 1;
        using var tf = new TestFrame(fake, 64, 64);
        var w = new World { Antialias = true };
        w.SetDefaultViewport(0, 0, 64, 64);
        w.CreateCamera();
        w.CreateCube().SetPosition(0, 0, 5);
        for (var i = 0; i < 2; i++)
        {
            fake.Calls.Clear();
            w.Render(tf.Frame);
            Assert.Contains(fake.Calls, c => c.StartsWith("Draw "));
            Assert.DoesNotContain(fake.Calls, c => c.StartsWith("BlitColor"));   // drawn straight into the frame's target
            if (i == 1)   // the engine's 1-sample answer is asked for once, then not again
                Assert.DoesNotContain(fake.Calls, c => c.StartsWith("CreateRenderTarget"));
        }
        w.Dispose();
    }

    [Fact]
    public void Freeing_the_last_model_on_a_mesh_disposes_its_GPU_copies()
    {
        using var scope = new DeviceScope(out _);
        var w = new World();
        var cube = w.CreateCube();
        var copy = cube.Copy();
        var surface = cube.Surfaces[0];
        var mesh = WorldRenderer.GpuMeshOf(surface);
        Assert.Same(mesh, WorldRenderer.GpuMeshOf(copy.Surfaces[0]));   // shared by copies
        Assert.Same(mesh, WorldRenderer.GpuMeshOf(surface));            // no edit: no rebuild
        cube.Free();
        Assert.False(mesh.IsDisposed);                                    // the copy still uses it
        copy.Free();
        Assert.True(mesh.IsDisposed);
        Assert.Null(surface.GpuMesh);
    }

    [Fact]
    public void An_edit_updates_the_GPU_copy_in_place()
    {
        using var scope = new DeviceScope(out var fake);
        var w = new World();
        var m = w.CreateModel();
        var s = m.CreateSurface();
        s.AddVertex(0, 0, 0); s.AddVertex(1, 0, 0); s.AddVertex(0, 1, 0);
        s.AddTriangle(0, 1, 2);
        s.AddTriangle(0, 1, 7);                                      // names a missing vertex: left out
        var mesh = WorldRenderer.GpuMeshOf(s);
        Assert.Equal((3, 1), (mesh.VertexCount, mesh.TriangleCount));
        s.SetCoords(1, 2, 0, 0);
        Assert.Same(mesh, WorldRenderer.GpuMeshOf(s));
        Assert.Equal(1, mesh.TriangleCount);
        s.AddVertex(0, 0, 1); s.AddVertex(0, 0, 2); s.AddVertex(0, 0, 3); s.AddVertex(0, 0, 4); s.AddVertex(0, 0, 5);
        Assert.Same(mesh, WorldRenderer.GpuMeshOf(s));
        Assert.Equal((8, 2), (mesh.VertexCount, mesh.TriangleCount));   // vertex 7 exists now
        w.ReleaseGraphics();
        Assert.True(mesh.IsDisposed);
        Assert.Null(s.GpuMesh);
        Assert.NotSame(mesh, WorldRenderer.GpuMeshOf(s));                // made again on the next render
        _ = fake;
    }
}

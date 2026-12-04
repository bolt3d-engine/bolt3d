using System.Numerics;
using Bolt.Scene;

namespace Bolt.Tests.Mesh;

/// <summary>
/// Texture roles (<see cref="TextureRole"/>) on the recording fake device: which program a role layer brings, what the
/// surfaces piece is sent, that role layers count for nothing in the alpha and blend decisions of the mesh and scene
/// layers, the warning for a specular map without shininess, and that colour-only materials are untouched. What the
/// pictures look like is in <c>NormalMapSmokeTests</c>.
/// </summary>
[Collection("GraphicsDevice")]
public class TextureRoleTests
{
    private static Vertex3D V(float x) => new() { Position = new Vector3(x, 0, 2), Normal = new Vector3(0, 0, -1) };

    private static readonly Vertex3D[] Three = [V(0), V(1), V(2)];
    private static readonly uint[] Triangle = [0u, 1u, 2u];

    private static void Draw(TestFrame tf, Bolt.Mesh mesh, Material material, SceneSettings? scene = null,
        ReadOnlySpan<Matrix4x4> bones = default) =>
        tf.Frame.DrawMesh(mesh, material, Matrix4x4.Identity, new Camera(), scene ?? new SceneSettings(), bones: bones);

    private static (string Vertex, string Fragment) SourcesOfLastDraw(FakeGpuDevice fake) =>
        fake.ShaderSources[fake.DrawCalls[^1].Shader.Id];

    private static TextureLayer Role(Texture texture, TextureRole role, LayerBlend blend = LayerBlend.Multiply) =>
        new() { Texture = texture, Role = role, Blend = blend };

    [Fact]
    public void The_roles_have_the_planned_values_and_a_layer_is_a_colour_layer_by_default()
    {
        Assert.Equal(0, (int)TextureRole.Color);
        Assert.Equal(1, (int)TextureRole.NormalMap);
        Assert.Equal(2, (int)TextureRole.SpecularMap);
        Assert.Equal(3, (int)TextureRole.Distortion);
        Assert.Equal(TextureRole.Color, new TextureLayer().Role);
        Assert.Throws<ArgumentOutOfRangeException>(() => new TextureLayer { Role = (TextureRole)4 });
        Assert.Throws<ArgumentOutOfRangeException>(() => new TextureLayer { Role = (TextureRole)(-1) });
    }

    [Fact]
    public void A_world_texture_keeps_its_role_for_every_handle_and_refuses_an_unknown_one()
    {
        var w = new World();
        var texture = w.Textures.Create(4, 4);
        Assert.Equal(TextureRole.Color, texture.Role);
        texture.Role = TextureRole.SpecularMap;
        var shared = texture.Share();
        Assert.Equal(TextureRole.SpecularMap, shared.Role);
        Assert.Throws<ArgumentOutOfRangeException>(() => texture.Role = (TextureRole)9);
        Assert.Equal(TextureRole.SpecularMap, texture.Role);
        w.Dispose();
    }

    [Fact]
    public void Colour_layers_alone_compile_no_new_program_and_send_nothing_new()
    {
        using var scope = new DeviceScope(out var fake);
        using var tf = new TestFrame(fake);
        using var mesh = Bolt.Mesh.Create(Three, Triangle);
        using var texture = Texture.Create(1, 1);
        var colour = new Material();
        colour.Layers[0] = Role(texture, TextureRole.Color);
        colour.Layers[1] = Role(texture, TextureRole.Color, LayerBlend.Dot3);
        Draw(tf, mesh, new Material());   // the classic shader is made, with its two plain programs
        fake.Calls.Clear();
        Draw(tf, mesh, colour);
        Draw(tf, mesh, colour, new SceneSettings { Lighting = LightingMode.PerPixel });
        Assert.DoesNotContain("CreateShader", fake.Calls);
        Assert.All(fake.ShaderSources.Values, s => Assert.DoesNotContain("surfaces", s.Fragment));
        Assert.DoesNotContain(fake.Calls, c => c.Contains("surfaces"));

        // A role layer that is not drawn (blend None) or a cube layer (always colour) does not turn the piece on either.
        using var cube = CubeTexture.Create(2);
        var notDrawn = new Material();
        notDrawn.Layers[0] = Role(texture, TextureRole.NormalMap, LayerBlend.None);
        notDrawn.Layers[1] = new TextureLayer { Cube = cube, Role = TextureRole.SpecularMap };
        Draw(tf, mesh, notDrawn);
        Assert.DoesNotContain("surfaces", SourcesOfLastDraw(fake).Fragment);
    }

    [Fact]
    public void A_normal_map_brings_the_surfaces_program_lit_per_pixel_whatever_the_scene_says()
    {
        using var scope = new DeviceScope(out var fake);
        using var tf = new TestFrame(fake);
        using var mesh = Bolt.Mesh.Create(Three, Triangle);
        using var texture = Texture.Create(1, 1);
        var m = new Material();
        m.Layers[0] = Role(texture, TextureRole.NormalMap);
        Draw(tf, mesh, m, new SceneSettings { Lighting = LightingMode.PerVertex });
        var (vertex, fragment) = SourcesOfLastDraw(fake);
        Assert.Contains("#define PER_PIXEL 1", vertex);
        Assert.Contains("#define PER_PIXEL 1", fragment);
        Assert.Contains("uniform vec4 surfacesLayer[8];", fragment);
        Assert.Contains("hookSurfaceNormal(n);", fragment);
    }

    [Fact]
    public void A_skinned_mesh_with_a_normal_map_draws_with_the_skinned_surfaces_program()
    {
        using var scope = new DeviceScope(out var fake);
        fake.UniformArrayLengths["uBones"] = 3 * Bolt.Mesh.MaxBones;
        using var tf = new TestFrame(fake);
        using var skinned = Bolt.Mesh.CreateSkinned(Three, [new BoneWeights { W0 = 1 }, new BoneWeights { W0 = 1 }, new BoneWeights { W0 = 1 }], Triangle);
        using var texture = Texture.Create(1, 1);
        var m = new Material();
        m.Layers[0] = Role(texture, TextureRole.NormalMap);
        Draw(tf, skinned, m, bones: [Matrix4x4.Identity]);
        var (vertex, fragment) = SourcesOfLastDraw(fake);
        Assert.Contains("#define SKINNED 1", vertex);
        Assert.Contains("uniform vec4 surfacesLayer[8];", fragment);
        Assert.Single(fake.DrawCalls);
    }

    [Fact]
    public void The_piece_is_sent_each_places_role_and_the_place_of_the_first_normal_map()
    {
        using var scope = new DeviceScope(out var fake);
        fake.UniformArrayLengths["surfacesLayer"] = 8;
        using var tf = new TestFrame(fake);
        using var mesh = Bolt.Mesh.Create(Three, Triangle);
        using var texture = Texture.Create(1, 1);
        using var cube = CubeTexture.Create(2);
        var m = new Material { Shininess = 0.5f };
        m.Layers[1] = Role(texture, TextureRole.Color);
        m.Layers[2] = Role(texture, TextureRole.NormalMap, LayerBlend.None);   // not drawn: no place
        m.Layers[3] = Role(texture, TextureRole.SpecularMap);
        m.Layers[4] = Role(texture, TextureRole.NormalMap);                     // the first normal map drawn: place 2
        m.Layers[5] = new TextureLayer { Cube = cube, Role = TextureRole.NormalMap };   // a cube layer is colour
        m.Layers[6] = Role(texture, TextureRole.NormalMap);                     // a second one: ignored
        m.Layers[7] = Role(texture, TextureRole.Distortion);
        Draw(tf, mesh, m);
        int shader = fake.DrawCalls[^1].Shader.Id;
        var layers = fake.Uniforms[(shader, "surfacesLayer")];
        Assert.Equal([0f, 2f, 1f, 0f, 1f, 3f, 0f, 0f], Enumerable.Range(0, 8).Select(place => layers[place * 4]));
        Assert.Equal([2f], fake.Uniforms[(shader, "surfacesNormalMap")]);

        var noNormalMap = new Material { Shininess = 0.5f };
        noNormalMap.Layers[0] = Role(texture, TextureRole.SpecularMap);
        Draw(tf, mesh, noNormalMap);
        Assert.Equal([-1f], fake.Uniforms[(fake.DrawCalls[^1].Shader.Id, "surfacesNormalMap")]);
    }

    [Fact]
    public void Role_layers_do_not_count_for_the_materials_blend_or_alpha_test()
    {
        using var scope = new DeviceScope(out var fake);
        using var tf = new TestFrame(fake);
        using var mesh = Bolt.Mesh.Create(Three, Triangle);
        using var texture = Texture.Create(1, 1);
        foreach (var role in new[] { TextureRole.NormalMap, TextureRole.SpecularMap, TextureRole.Distortion })
        {
            var m = new Material();
            m.Layers[0] = new TextureLayer { Texture = texture, Role = role, HasAlpha = true };
            Assert.Equal(MaterialBlend.Replace, m.EffectiveBlend);   // a colour layer like it: Alpha
            m.Blend = MaterialBlend.Alpha;
            Assert.Equal(MaterialBlend.Replace, m.EffectiveBlend);

            m.Layers[0] = new TextureLayer { Texture = texture, Role = role, Masked = true };
            Draw(tf, mesh, m);
            Assert.Equal([-1f], fake.Uniforms[(fake.DrawCalls[^1].Shader.Id, "uAlphaRef")]);   // no alpha test
        }

        var colour = new Material();
        colour.Layers[0] = new TextureLayer { Texture = texture, HasAlpha = true };
        Assert.Equal(MaterialBlend.Alpha, colour.EffectiveBlend);
        colour.Layers[0] = new TextureLayer { Texture = texture, Masked = true };
        Draw(tf, mesh, colour);
        Assert.Equal([128f / 255], fake.Uniforms[(fake.DrawCalls[^1].Shader.Id, "uAlphaRef")]);
    }

    [Fact]
    public void Role_textures_do_not_count_for_a_brushs_blend_or_alpha_test()
    {
        var w = new World();
        var alpha = w.Textures.Create(4, 4, TextureFlags.Color | TextureFlags.Alpha);
        var masked = w.Textures.Create(4, 4, TextureFlags.Color | TextureFlags.Masked);
        var brush = new Brush();
        brush.SetTexture(alpha);
        Assert.Equal(MaterialBlend.Alpha, brush.EffectiveBlend);
        Assert.Equal(MaterialBlend.Alpha, brush.CombinedBlend(new Brush(), 1));
        alpha.Role = TextureRole.NormalMap;
        Assert.Equal(MaterialBlend.Replace, brush.EffectiveBlend);
        Assert.Equal(MaterialBlend.Replace, brush.CombinedBlend(new Brush(), 1));
        brush.Blend = MaterialBlend.Alpha;
        Assert.Equal(MaterialBlend.Replace, brush.EffectiveBlend);

        var cut = new Brush();
        cut.SetTexture(masked);
        Assert.True((cut.EffectiveEffects & Brush.AlphaTestEffect) != 0);
        masked.Role = TextureRole.SpecularMap;
        Assert.True((cut.EffectiveEffects & Brush.AlphaTestEffect) == 0);
        var combined = new CombinedBrush();
        cut.Combine(new Brush(), 1, combined);
        Assert.True((combined.Effects & Brush.AlphaTestEffect) == 0);
        w.Dispose();
    }

    [Fact]
    public void A_role_layer_after_a_transparent_colour_layer_leaves_the_one_layer_alpha_rule_to_the_colour_layer()
    {
        using var scope = new DeviceScope(out _);
        using var texture = Texture.Create(1, 1);
        using var map = Texture.Create(1, 1);
        foreach (var role in new[] { TextureRole.NormalMap, TextureRole.SpecularMap, TextureRole.Distortion })
        {
            var m = new Material();
            m.Layers[0] = new TextureLayer { Texture = texture, HasAlpha = true };
            m.Layers[1] = new TextureLayer { Texture = map, Role = role };
            Assert.Equal(MaterialBlend.Alpha, m.EffectiveBlend);
            m.Layers[3] = new TextureLayer { Texture = map, Role = role };   // a gap and a second role layer
            Assert.Equal(MaterialBlend.Alpha, m.EffectiveBlend);
            m.Layers[2] = new TextureLayer { Texture = texture };   // a second colour slot: Blitz3D's rule says Replace
            Assert.Equal(MaterialBlend.Replace, m.EffectiveBlend);
        }

        // Materials without role layers: the old rule, a second slot in use (even an empty-looking one) gives Replace.
        var plain = new Material();
        plain.Layers[0] = new TextureLayer { Texture = texture, HasAlpha = true };
        plain.Layers[1] = new TextureLayer { Texture = map };
        Assert.Equal(MaterialBlend.Replace, plain.EffectiveBlend);
        plain.Layers[1] = new TextureLayer { Texture = map, Blend = LayerBlend.None };
        Assert.Equal(MaterialBlend.Replace, plain.EffectiveBlend);
    }

    [Fact]
    public void A_role_texture_after_a_transparent_colour_texture_leaves_the_brushs_one_layer_alpha_rule_to_the_colour_texture()
    {
        var w = new World();
        var alpha = w.Textures.Create(4, 4, TextureFlags.Color | TextureFlags.Alpha);
        var map = w.Textures.Create(4, 4, TextureFlags.Color);
        var colour = w.Textures.Create(4, 4, TextureFlags.Color);
        var brush = new Brush();
        brush.SetTexture(alpha);
        brush.SetTexture(map, index: 1);
        Assert.Equal(MaterialBlend.Replace, brush.EffectiveBlend);   // two colour textures: Blitz3D's Replace
        map.Role = TextureRole.NormalMap;
        Assert.Equal(MaterialBlend.Alpha, brush.EffectiveBlend);
        Assert.Equal(MaterialBlend.Alpha, brush.CombinedBlend(new Brush(), 1));
        var entity = new Brush();
        entity.SetTexture(map, index: 2);   // the entity adds a role texture in layer 2
        Assert.Equal(MaterialBlend.Alpha, brush.CombinedBlend(entity, 1));
        entity.SetTexture(colour, index: 3);   // and a colour one in layer 3: Replace again
        Assert.Equal(MaterialBlend.Replace, brush.CombinedBlend(entity, 1));
        w.Dispose();
    }

    [Fact]
    public void Surfaces_whose_textures_differ_only_in_role_do_not_merge()
    {
        var frames = new TextureFrames(4, 4, new Texture?[1]);
        frames.AddReference();
        var colour = new WorldTexture(new TextureData(4, 4, TextureFlags.Color, "same.png", frames));
        var normals = new WorldTexture(new TextureData(4, 4, TextureFlags.Color, "same.png", frames));
        Brush a = new(), b = new();
        a.SetTexture(colour);
        b.SetTexture(normals);
        Assert.True(a.DrawsLike(b));   // two loads of one file
        normals.Role = TextureRole.NormalMap;
        Assert.False(a.DrawsLike(b));
    }

    [Fact]
    public void The_world_gives_each_layer_its_textures_role_and_warns_once_of_a_specular_map_without_shininess()
    {
        using var scope = new DeviceScope(out var fake);
        fake.UniformArrayLengths["surfacesLayer"] = 8;
        using var tf = new TestFrame(fake, 64, 64);
        var w = new World();
        var warnings = new List<string>();
        w.Warning += (key, text) => warnings.Add(key + ": " + text);
        w.SetDefaultViewport(0, 0, 64, 64);
        w.CreateCamera();
        var box = w.CreateCube();
        box.SetPosition(0, 0, 5);
        var colour = w.Textures.Create(4, 4);
        var specular = w.Textures.Create(4, 4);
        specular.Role = TextureRole.SpecularMap;
        box.SetTexture(colour, 0, 0);
        box.SetTexture(specular, 0, 1);

        w.Render(tf.Frame);
        var shader = fake.DrawCalls[^1].Shader.Id;
        Assert.Contains("surfacesLayer", fake.ShaderSources[shader].Fragment);
        Assert.Equal([0f, 2f], new[] { fake.Uniforms[(shader, "surfacesLayer")][0], fake.Uniforms[(shader, "surfacesLayer")][4] });
        w.Render(tf.Frame);
        Assert.Equal([ClassicShader.SpecularMapWithoutShininessKey + ": " + ClassicShader.SpecularMapWithoutShininessText], warnings);
        Assert.Contains("shininess", ClassicShader.SpecularMapWithoutShininessText);

        // With shininess, no warning (a world of its own: a world warns once per key).
        var lit = new World();
        var litWarnings = new List<string>();
        lit.Warning += (key, _) => litWarnings.Add(key);
        lit.SetDefaultViewport(0, 0, 64, 64);
        lit.CreateCamera();
        var shiny = lit.CreateCube();
        shiny.SetPosition(0, 0, 5);
        shiny.Shininess = 0.5f;
        var map = lit.Textures.Create(4, 4);
        map.Role = TextureRole.SpecularMap;
        shiny.SetTexture(map);
        lit.Render(tf.Frame);
        Assert.Empty(litWarnings);
        w.Dispose();
        lit.Dispose();
    }

    [Fact]
    public void Preparing_a_draw_with_role_layers_allocates_nothing_once_its_program_is_warm()
    {
        using var scope = new DeviceScope(out var fake);
        using var tf = new TestFrame(fake);
        using var texture = Texture.Create(1, 1);
        var scene = new SceneSettings();
        scene.Lights.Add(new Light());
        var camera = new Camera();
        var projection = camera.GetProjection(100, 100);
        var m = new Material();
        m.Layers[0] = Role(texture, TextureRole.Color);
        m.Layers[1] = Role(texture, TextureRole.NormalMap);
        m.Layers[2] = Role(texture, TextureRole.SpecularMap);   // shininess 0: the warning, once
        var classic = ClassicShader.ForCurrentDevice();

        void Prepare()
        {
            Assert.NotNull(classic.Prepare(m, Matrix4x4.Identity, camera, projection, scene, MeshAnimation.None, default, 0,
                out _, out _, out _, targetWidth: 100, targetHeight: 100));
            classic.ForgetTextures();
        }

        for (int i = 0; i < 3; i++) Prepare();
        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 1000; i++) Prepare();
        Assert.Equal(0, GC.GetAllocatedBytesForCurrentThread() - before);
    }
}

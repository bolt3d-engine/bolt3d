using System.Numerics;

namespace Bolt.SmokeTests;

/// <summary>
/// The classic shader's hook points on the real GPU: every subset of the four engine features compiles and links with
/// every old combination (with dummy pieces that use the names <see cref="ShaderPiece"/> documents), and pieces
/// registered for spare feature bits do what their hooks say in a 64x64 target read back. Each test here uses a spare
/// bit of its own: the device's classic shader keeps a program per feature set. Opens a window on screen (the shared
/// one of the "Gpu" collection).
/// </summary>
[Collection("Gpu")]
[Trait("Category", "Gpu")]
public sealed class ShaderFeaturesSmokeTests(GpuFixture fixture)
{
    private const int Size = 64;

    private Window w => fixture.Window;

    private static void Gpu(Action test) => GpuThread.Run(test);

    /// <summary>Swaps the classic shader's piece table for a test and puts the built-in table back afterwards.</summary>
    private sealed class PieceTable : IDisposable
    {
        public PieceTable(params ShaderPiece[] pieces) => ClassicShader.Pieces = pieces;

        public void Dispose() => ClassicShader.Pieces = ClassicShader.BuiltInPieces;
    }

    /// <summary>Stand-ins for the four tracks' pieces: each uses its hooks the way the real one is planned to.</summary>
    private static readonly ShaderPiece[] Dummies =
    [
        new(ShaderFeatures.Instanced, _ => true,
            VertexDeclarations: "layout(location = 8) in mat4 aInstanceWorld;",
            VertexPosition: "worldMatrix = aInstanceWorld; normalMatrix = transpose(inverse(aInstanceWorld));"),
        new(ShaderFeatures.ClipPlane, _ => true,
            FragmentDeclarations: "uniform vec4 uDummyClip;",
            FragmentStart: "if (dot(vWorldPosition, uDummyClip.xyz) + uDummyClip.w < 0.0) dropped = true;"),
        new(ShaderFeatures.Surfaces, _ => true,
            VertexDeclarations: "uniform vec3 uDummySway;   // amount, speed, time",
            VertexPosition: """
                float height = (worldMatrix * vec4(position, 1.0)).y - worldMatrix[3].y;
                worldMatrix[3].x += uDummySway.x * height * sin(uDummySway.z * uDummySway.y + worldMatrix[3].z);
                """,
            FragmentDeclarations: """
                uniform vec4 uDummyRoles;   // places of the normal-map, specular-map and distortion layers; fresnel power
                """,
            LayerCoord: """
                if (uLayerInfo[k].y > 1.5) {
                    vec2 screen = vWorldPosition.xz + layerTexel(int(uDummyRoles.z), vTexCoord0).rg * 0.02;
                    uv = layerTransform(screen, uLayerMatrix[k], uLayerOffset[k]);
                }
                """,
            LayerStrength: """
                if (float(k) == uDummyRoles.x) strength *= 0.0;
                else strength *= pow(1.0 - max(dot(surfaceNormal, normalize(uCameraPos - vWorldPosition)), 0.0), uDummyRoles.w);
                """,
            SurfaceNormal: """
                vec3 bump = layerTexel(int(uDummyRoles.x), layerCoord(uLayerInfo[0], uLayerMatrix[0], uLayerOffset[0])).rgb * 2.0 - 1.0;
                vec3 dpdx = dFdx(vWorldPosition), dpdy = dFdy(vWorldPosition);
                N = normalize(N + bump.x * normalize(dpdx + vec3(1e-6)) + bump.y * normalize(dpdy + vec3(1e-6)));
                """,
            SpecularScale: "scale *= layerTexel(int(uDummyRoles.y), vTexCoord0).r;"),
        new(ShaderFeatures.Shadows, _ => true,
            FragmentDeclarations: """
                uniform sampler2DShadow uShadowAtlas;
                uniform mat4 uDummyShadowMatrix[4];
                float dummyVisibility(int i, float bias) {
                    vec4 s = uDummyShadowMatrix[i < 4 ? i : 0] * vec4(vWorldPosition, 1.0);   // per pixel, also when flat shaded
                    vec3 c = s.xyz / s.w * 0.5 + 0.5;
                    return vViewDepth > 500.0 || uLightPos[i].w > 2.5 ? 1.0 : texture(uShadowAtlas, vec3(c.xy, c.z - bias));
                }
                """,
            LightFactor: "factor *= dummyVisibility(i, 0.001 * (1.0 - dot(N, L)));"),
    ];

    [Fact]
    public void Every_subset_of_the_four_engine_features_compiles_and_links_with_every_old_combination() => Gpu(() =>
    {
        _ = w;
        int bones = ClassicShader.BoneCapacity(Shader.MaxVertexUniformVectors);
        var failures = new List<string>();
        var compiled = new HashSet<ShaderFeatures>();
        for (int old = 0; old < 16; old++)
        {
            var legacy = (ShaderFeatures)old;
            if ((legacy & ShaderFeatures.Skinned) != 0 && (legacy & ShaderFeatures.Morphed) != 0) continue;
            for (int subset = 0; subset < 16; subset++)
            {
                var features = ClassicShader.WithImplied(legacy | (ShaderFeatures)(subset << 4), Dummies);
                if (!compiled.Add(features)) continue;
                var on = ClassicShader.PiecesOf(features, Dummies);
                try
                {
                    using var shader = Shader.Create(ClassicShader.VertexSource(features, bones, on), ClassicShader.FragmentSource(features, on));
                }
                catch (ShaderException e)
                {
                    failures.Add($"{features}: {e.Message}");
                }
            }
        }
        Assert.True(failures.Count == 0, string.Join("\n\n", failures));
        // 12 old combinations x 16 subsets; the 6 per-vertex ones with Surfaces or Shadows (12 subsets) are their per-pixel twins.
        Assert.Equal(12 * 16 - 6 * 12, compiled.Count);
    });

    private static Vertex3D V(float x, float y, float z, float u, float v) =>
        new() { Position = new Vector3(x, y, z), Normal = new Vector3(0, 0, -1), Color = Color.White, TexCoord0 = new Vector2(u, v) };

    /// <summary>A square of half-size 2 at z = 2 facing the camera, texture coordinates 0..1 from its top-left.</summary>
    private static Mesh Quad() => Mesh.Create(
        [V(-2, 2, 2, 0, 0), V(2, 2, 2, 1, 0), V(2, -2, 2, 1, 1), V(-2, -2, 2, 0, 1)], [0u, 1u, 2u, 2u, 3u, 0u]);

    /// <summary>A camera at the origin that sees x and y from -2 to 2 at z = 2.</summary>
    private static Camera Facing() => new() { Zoom = 1, Near = 0.05f, Far = 100 };

    private Color[] Render(Mesh mesh, Material material, SceneSettings scene, Matrix4x4? world = null)
    {
        using var rt = RenderTarget.Create(Size, Size, depth: true);
        using var f = w.BeginFrame(Color.Black);
        f.SetTarget(rt);
        f.Clear(new Color(0, 0, 255));
        f.DrawMesh(mesh, material, world ?? Matrix4x4.Identity, Facing(), scene);
        var pixels = new Color[Size * Size];
        f.ReadPixels(0, 0, Size, Size, pixels);
        return pixels;
    }

    private static void Near(Color expected, Color actual, string what)
    {
        bool near = Math.Abs(expected.R - actual.R) <= 2 && Math.Abs(expected.G - actual.G) <= 2 && Math.Abs(expected.B - actual.B) <= 2;
        Assert.True(near, $"Expected {expected} but read {actual} {what}.");
    }

    private static readonly Color Background = new(0, 0, 255);

    [Fact]
    public void A_light_factor_piece_reads_the_shadow_atlas_on_its_own_unit_and_dims_the_light() => Gpu(() =>
    {
        Texture? atlas = null;
        using var pieces = new PieceTable(new ShaderPiece((ShaderFeatures)(1 << 22), c => c.Scene.MaxLights == 31,
            FragmentDeclarations: "uniform sampler2D uShadowAtlas;",
            LightFactor: "factor *= texture(uShadowAtlas, vec2(0.5)).r;",
            Send: (u, _) => u.ShadowAtlas = atlas));
        using var quad = Quad();
        using var black = Texture.Create(1, 1, [new Color(0, 0, 0)]);
        using var half = Texture.Create(1, 1, [new Color(128, 0, 0)]);
        using var layerTexture = Texture.Create(1, 1, [Color.White]);
        using var cube = CubeTexture.Create(1);
        for (int face = 0; face < 6; face++) cube.SetPixels((CubeFace)face, [Color.White]);
        var scene = new SceneSettings { Ambient = new Color(40, 40, 40), Lighting = LightingMode.PerVertex, MaxLights = 31 };
        scene.Lights.Add(new Light { Kind = LightKind.Directional, Direction = Vector3.UnitZ, Color = new Color(200, 200, 200) });
        var on = new Material();
        // Every 2D unit and seven cube units in use beside the atlas: the atlas is read from a unit of its own.
        for (int k = 0; k < 7; k++) on.Layers[k] = new TextureLayer { Cube = cube, CubeMode = CubeMode.Normal };
        on.Layers[7] = new TextureLayer { Texture = layerTexture };

        atlas = black;
        Near(new Color(40, 40, 40), Render(quad, on, scene)[32 * Size + 32], "with the light fully dimmed");
        atlas = half;
        Near(new Color(140, 140, 140), Render(quad, on, scene)[32 * Size + 32], "with the light half dimmed");
        scene.MaxLights = 32;
        Near(new Color(240, 240, 240), Render(quad, on, scene)[32 * Size + 32], "with the piece off");
    });

    [Fact]
    public void A_cube_in_the_eighth_layer_is_drawn_through_a_borrowed_cube_unit() => Gpu(() =>
    {
        using var quad = Quad();
        using var white = Texture.Create(1, 1, [Color.White]);
        using var green = CubeTexture.Create(1);
        using var red = CubeTexture.Create(1);
        for (int face = 0; face < 6; face++)
        {
            green.SetPixels((CubeFace)face, [new Color(0, 255, 0)]);
            red.SetPixels((CubeFace)face, [new Color(255, 0, 0)]);
        }
        var scene = new SceneSettings();
        int warnings = 0;
        scene.Warning += (_, _) => warnings++;

        // Seven white 2D layers, then a cube: the eighth layer multiplies by the cube's colour.
        var material = new Material { Effects = MaterialEffects.FullBright };
        for (int k = 0; k < 7; k++) material.Layers[k] = new TextureLayer { Texture = white };
        material.Layers[7] = new TextureLayer { Cube = green, CubeMode = CubeMode.Normal };
        Near(new Color(0, 255, 0), Render(quad, material, scene)[32 * Size + 32], "with a cube in the eighth layer");

        // Cubes in the first and the eighth layer: each is read through its own unit (red times white, added to green).
        material.Layers[0] = new TextureLayer { Cube = red, CubeMode = CubeMode.Normal };
        material.Layers[7] = new TextureLayer { Cube = green, CubeMode = CubeMode.Normal, Blend = LayerBlend.Add };
        Near(new Color(255, 255, 0), Render(quad, material, scene)[32 * Size + 32], "with cubes in the first and eighth layers");

        // Seven cubes then a 2D layer again: uCube7 is back beside uCube6, and the draw is valid.
        for (int k = 0; k < 7; k++) material.Layers[k] = new TextureLayer { Cube = red, CubeMode = CubeMode.Normal };
        material.Layers[7] = new TextureLayer { Texture = white };
        Near(new Color(255, 0, 0), Render(quad, material, scene)[32 * Size + 32], "with seven cubes");
        Assert.Equal(0, warnings);

        // Eight cubes: the first seven are drawn (red), the eighth (green, added) is not, and the scene says so once.
        material.Layers[7] = new TextureLayer { Cube = green, CubeMode = CubeMode.Normal, Blend = LayerBlend.Add };
        Near(new Color(255, 0, 0), Render(quad, material, scene)[32 * Size + 32], "with eight cubes");
        Render(quad, material, scene);
        Assert.Equal(1, warnings);
    });

    [Fact]
    public void A_depth_only_draw_writes_depth_with_the_holes_of_a_masked_texture_and_no_colour() => Gpu(() =>
    {
        using var quad = Quad();
        // Left half opaque, right half transparent: a masked layer 0 rejects the right half.
        using var mask = Texture.Create(2, 1, [new Color(255, 255, 255, 255), new Color(0, 0, 0, 0)]);
        var masked = new Material { Effects = MaterialEffects.FullBright };
        masked.Layers[0] = new TextureLayer { Texture = mask, Masked = true };
        var red = new Material { Color = new Color(255, 0, 0), Effects = MaterialEffects.FullBright };
        var scene = new SceneSettings();
        using var rt = RenderTarget.Create(Size, Size, depth: true);
        using var f = w.BeginFrame(Color.Black);
        f.SetTarget(rt);
        f.Clear(Background);
        f.DrawMesh(quad, masked, Matrix4x4.Identity, Facing(), scene, colorWrite: false);
        var pixels = new Color[Size * Size];
        f.ReadPixels(0, 0, Size, Size, pixels);
        Near(Background, pixels[32 * Size + 10], "after the depth-only draw, left");
        Near(Background, pixels[32 * Size + 54], "after the depth-only draw, right");
        // A red quad behind it shows only where the depth-only draw left a hole.
        f.DrawMesh(quad, red, Matrix4x4.CreateTranslation(0, 0, 1), new Camera { Zoom = 1.5f, Near = 0.05f, Far = 100 }, scene);
        f.ReadPixels(0, 0, Size, Size, pixels);
        Near(Background, pixels[32 * Size + 10], "behind the written depth");
        Near(new Color(255, 0, 0), pixels[32 * Size + 54], "through the mask's hole");
    });

    [Fact]
    public void A_fragment_start_piece_drops_pixels_by_world_position_under_per_vertex_lighting() => Gpu(() =>
    {
        using var pieces = new PieceTable(new ShaderPiece((ShaderFeatures)(1 << 23), c => c.Camera.ClipPlane != null,
            FragmentDeclarations: "uniform vec4 uTestPlane;",
            FragmentStart: "if (dot(vWorldPosition, uTestPlane.xyz) + uTestPlane.w < 0.0) dropped = true;",
            Send: (u, c) => u.Set("uTestPlane", new Vector4(1, 0, 0, -0.5f))));   // keeps world x >= 0.5
        using var quad = Quad();
        var scene = new SceneSettings { Lighting = LightingMode.PerVertex };
        var red = new Material { Color = new Color(255, 0, 0), Effects = MaterialEffects.FullBright };
        using var rt = RenderTarget.Create(Size, Size, depth: true);
        using var f = w.BeginFrame(Color.Black);
        f.SetTarget(rt);
        f.Clear(Background);
        // The quad is moved 1 to the right: the cut is where the world position says, not the mesh's own.
        f.DrawMesh(quad, red, Matrix4x4.CreateTranslation(1, 0, 0), new Camera { Zoom = 1, Near = 0.05f, Far = 100, ClipPlane = Vector4.UnitY }, scene);
        var pixels = new Color[Size * Size];
        f.ReadPixels(0, 0, Size, Size, pixels);
        // World x = -2..2 across 64 pixels: x = 0.5 is at pixel 40.
        Near(Background, pixels[32 * Size + 20], "left of the plane");
        Near(Background, pixels[32 * Size + 38], "just left of the plane");
        Near(new Color(255, 0, 0), pixels[32 * Size + 42], "just right of the plane");
        Near(new Color(255, 0, 0), pixels[32 * Size + 60], "right of the plane");
    });

    [Fact]
    public void A_vertex_position_piece_moves_the_mesh_through_the_world_matrix() => Gpu(() =>
    {
        using var pieces = new PieceTable(new ShaderPiece((ShaderFeatures)(1 << 24), c => c.Material.Sway.X != 0,
            VertexDeclarations: "uniform float uTestShift;",
            VertexPosition: "worldMatrix[3].x += uTestShift * position.y;",
            Send: (u, c) => u.Set("uTestShift", c.Material.Sway.X * c.Scene.Time)));
        using var quad = Quad();
        var scene = new SceneSettings { Time = 2 };
        var red = new Material { Color = new Color(255, 0, 0), Effects = MaterialEffects.FullBright, Sway = new Vector2(0.5f, 0) };
        // Shift = 0.5 * 2 * y: the top edge (y = 2) moves 2 to the right, the bottom edge 2 to the left.
        var pixels = Render(quad, red, scene);
        Near(Background, pixels[2 * Size + 10], "top left, vacated");
        Near(new Color(255, 0, 0), pixels[2 * Size + 50], "top right");
        Near(new Color(255, 0, 0), pixels[61 * Size + 10], "bottom left");
        Near(Background, pixels[61 * Size + 50], "bottom right, vacated");
    });

    [Fact]
    public void Layer_pieces_replace_a_layers_coordinate_and_scale_a_layers_strength() => Gpu(() =>
    {
        using var pieces = new PieceTable(new ShaderPiece((ShaderFeatures)(1 << 25), c => c.Material.Shininess == 0.75f,
            LayerCoord: "if (k == 1) uv = layerTransform(vec2(0.25, 0.25), uLayerMatrix[k], uLayerOffset[k]);",
            LayerStrength: "if (k == 0) strength *= 0.0; else strength *= surfaceNormal.z < -0.5 ? 1.0 : 0.0;"));
        using var quad = Quad();
        using var blue = Texture.Create(1, 1, [new Color(0, 0, 255)]);
        using var corners = Texture.Create(2, 2, [new Color(255, 0, 0), new Color(0, 255, 0), new Color(0, 255, 0), new Color(0, 255, 0)]);
        var material = new Material { Effects = MaterialEffects.FullBright };
        material.Layers[0] = new TextureLayer { Texture = blue };      // strength 0 with the piece: leaves the white alone
        material.Layers[1] = new TextureLayer { Texture = corners };   // read at its top-left texel everywhere with the piece
        var scene = new SceneSettings();

        var without = Render(quad, material, scene);
        Near(new Color(0, 0, 0), without[50 * Size + 50], "without the piece (blue times green)");
        material.Shininess = 0.75f;
        var with = Render(quad, material, scene);
        Near(new Color(255, 0, 0), with[50 * Size + 50], "with the piece, bottom right");
        Near(new Color(255, 0, 0), with[10 * Size + 10], "with the piece, top left");
    });
}

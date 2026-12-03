using System.Numerics;

namespace Bolt.Tests.Graphics;

/// <summary>
/// The source text of every shader program the engine makes, as the recording fake device receives it: the 2D sprite
/// program and the twelve classic mesh programs (plain, skinned or morphed; per-vertex or per-pixel lighting; with or
/// without cube layers). Each is drawn with in a fixed scene, so the text is what a real draw compiles.
/// Call from a test in the <c>GraphicsDevice</c> collection: it installs a fake device of its own.
/// </summary>
internal static class EngineShaderSources
{
    /// <summary>Name to source text, 26 entries: <c>"sprite vertex"</c>, <c>"sprite fragment"</c> and for each classic
    /// combination <c>"classic {plain|skinned|morphed} {per-vertex|per-pixel}[ cube] {vertex|fragment}"</c>.</summary>
    public static IReadOnlyDictionary<string, string> Collect()
    {
        var sources = new SortedDictionary<string, string>(StringComparer.Ordinal);
        using var scope = new DeviceScope(out var fake);
        using var tf = new TestFrame(fake);
        var sprite = Assert.Single(fake.ShaderSources).Value;   // the 2D batcher's, the only program so far
        sources["sprite vertex"] = sprite.Vertex;
        sources["sprite fragment"] = sprite.Fragment;

        Vertex3D[] v = [new() { Position = new Vector3(0, 0, 2) }, new() { Position = new Vector3(1, 0, 2) }, new() { Position = new Vector3(0, -1, 2) }];
        using var plain = Bolt.Mesh.Create(v, [0u, 1u, 2u]);
        using var skinned = Bolt.Mesh.CreateSkinned(v, new BoneWeights[3], [0u, 1u, 2u]);
        using var morphed = Bolt.Mesh.CreateMorphed(v, new MorphTarget[3], [0u, 1u, 2u]);
        using var cube = CubeTexture.Create(2);
        var flat = new Material();
        var cubed = new Material();
        cubed.Layers[0] = new TextureLayer { Cube = cube };

        foreach (var (kind, mesh) in new[] { ("plain", plain), ("skinned", skinned), ("morphed", morphed) })
        foreach (var lighting in new[] { LightingMode.PerVertex, LightingMode.PerPixel })
        foreach (bool withCube in new[] { false, true })
        {
            tf.Frame.DrawMesh(mesh, withCube ? cubed : flat, Matrix4x4.Identity, new Camera(), new SceneSettings { Lighting = lighting });
            var (vertex, fragment) = fake.ShaderSources[fake.DrawCalls[^1].Shader.Id];
            string name = $"classic {kind} {(lighting == LightingMode.PerPixel ? "per-pixel" : "per-vertex")}{(withCube ? " cube" : "")}";
            sources[name + " vertex"] = vertex;
            sources[name + " fragment"] = fragment;
        }
        return sources;
    }
}

using System.Security.Cryptography;
using System.Text;

namespace Bolt.Tests.Graphics;

/// <summary>The GLSL prelude every engine shader starts with, and the proof that the engine's shader text is unchanged.</summary>
[Collection("GraphicsDevice")]
public class ShaderPreludeTests
{
    /// <summary>SHA-256 (UTF-8) of each engine shader's source, recorded before Milestone 5 touched the shaders.
    /// A program that uses none of the new features must compile exactly these. The six cube fragment sources were
    /// recorded again in Milestone 5 (task F6), when the eighth cube sampler gave its texture unit to the shadow atlas;
    /// <see cref="The_cube_fragment_shaders_differ_from_the_first_recording_only_by_the_eighth_cube_sampler"/> ties
    /// them to the first recording.</summary>
    private static readonly Dictionary<string, string> Recorded = new()
    {
        ["classic morphed per-pixel cube fragment"] = "664c401c833683caf231e9099704b75cb880b425f71c70433adf10d56042faf1",
        ["classic morphed per-pixel cube vertex"] = "96dfc800634204e20d457fa090d4635c07edc570cb9a039c1120fd2e07049324",
        ["classic morphed per-pixel fragment"] = "fabac915f59f9ea794d36b3da483572271c667216f3da99c60aa49dfead0c8e6",
        ["classic morphed per-pixel vertex"] = "8723fc1199d2237b09fc8574be0c5a203507d847e5854d343fb0700ab63f136f",
        ["classic morphed per-vertex cube fragment"] = "5be758bcdc19708871f277dc9c3a99efe1d54a8d7270e4678de6cefa851bc595",
        ["classic morphed per-vertex cube vertex"] = "349ced1d8ce6cad7cb7731516a93de6ede186671d575a54ee67e538b87e48bc4",
        ["classic morphed per-vertex fragment"] = "d1a6a1017fab564edf2e9fb74d70768709f1b517768780b33f5159661d3340df",
        ["classic morphed per-vertex vertex"] = "49b0e6a494fbfba2c8a511c753a29d508f0a8233738207f66c54a11e51c86ecc",
        ["classic plain per-pixel cube fragment"] = "664c401c833683caf231e9099704b75cb880b425f71c70433adf10d56042faf1",
        ["classic plain per-pixel cube vertex"] = "9e1653b52121daba4754ff117b4e4fc46b38a51c35eacab389b32cafd515e3eb",
        ["classic plain per-pixel fragment"] = "fabac915f59f9ea794d36b3da483572271c667216f3da99c60aa49dfead0c8e6",
        ["classic plain per-pixel vertex"] = "2844e617b6de25cb076e1a5f9d1e420e354adc17ea542dede8dedbc2f3a2a36e",
        ["classic plain per-vertex cube fragment"] = "5be758bcdc19708871f277dc9c3a99efe1d54a8d7270e4678de6cefa851bc595",
        ["classic plain per-vertex cube vertex"] = "c94f6ffacaf668ad5818b77ef2e6f0def5f5d8b5c5778a4ef48b520b4c219d9e",
        ["classic plain per-vertex fragment"] = "d1a6a1017fab564edf2e9fb74d70768709f1b517768780b33f5159661d3340df",
        ["classic plain per-vertex vertex"] = "e8452d5e9a9a54f70ddbfe1bdb0a5ba18d5fac75952512741bc2a828f9a75ba1",
        ["classic skinned per-pixel cube fragment"] = "664c401c833683caf231e9099704b75cb880b425f71c70433adf10d56042faf1",
        ["classic skinned per-pixel cube vertex"] = "867c18048c05917e61c1519f44f3516c84250253845ae7ab7c2fe775dfa75fd1",
        ["classic skinned per-pixel fragment"] = "fabac915f59f9ea794d36b3da483572271c667216f3da99c60aa49dfead0c8e6",
        ["classic skinned per-pixel vertex"] = "c5dd12861f5188ed6a1cbef35264e0d59afbfff95278f863bffd7ea413e040c9",
        ["classic skinned per-vertex cube fragment"] = "5be758bcdc19708871f277dc9c3a99efe1d54a8d7270e4678de6cefa851bc595",
        ["classic skinned per-vertex cube vertex"] = "c87b63fa91f77efdfe02159092cd930a777e73ae92c9401f35abeb816d1ab94d",
        ["classic skinned per-vertex fragment"] = "d1a6a1017fab564edf2e9fb74d70768709f1b517768780b33f5159661d3340df",
        ["classic skinned per-vertex vertex"] = "4a89b749ee74b84f7a8cbca183e27d99b75ece64d77a38e084f34e21c95cda42",
        ["sprite fragment"] = "5e1e580dcb72215ca75f75f7894a312580e892bafa3841cbd6a7a105c25c8bbd",
        ["sprite vertex"] = "7fe4f5205bb18e8b13baff9e5a6e9196306342d7380410666a47c8d9f8dbf4f5",
    };

    private static string Sha256(string text) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text)));

    [Fact]
    public void Every_engine_shader_is_byte_for_byte_what_it_was()
    {
        var sources = EngineShaderSources.Collect();
        Assert.Equal(26, sources.Count);
        var differing = sources.Where(s => !Recorded.TryGetValue(s.Key, out var hash) || hash != Sha256(s.Value)).Select(s => s.Key).ToList();
        differing.AddRange(Recorded.Keys.Where(k => !sources.ContainsKey(k)).Select(k => k + " (no longer made)"));
        Assert.True(differing.Count == 0,
            "These shader sources differ from the recorded ones: " + string.Join(", ", differing) + "\nNow:\n" +
            string.Join("\n", sources.Select(s => $"        [\"{s.Key}\"] = \"{Sha256(s.Value)}\",")));
    }

    /// <summary>The cube fragment sources as first recorded (before Milestone 5 touched the shaders).</summary>
    private const string FirstPerPixelCubeFragment = "612b69e3277b24382a8243a03ad2af1b33392ee5e7572d1a114602ec3b0910e9", FirstPerVertexCubeFragment = "af694f035e5cc7a632d560b65351570b6b6ebabb21d3c78021fbfd54e7f56702";

    [Fact]
    public void The_cube_fragment_shaders_differ_from_the_first_recording_only_by_the_eighth_cube_sampler()
    {
        const string plainLayer = "    if (uLayerCount > 7) current = applyLayer(current, texture(uTexture7, layerCoord(uLayerInfo[7], uLayerMatrix[7], uLayerOffset[7])), uLayerInfo[7]);\n";
        const string cubeLayer = "    if (uLayerCount > 7) current = applyLayer(current, uLayerInfo[7].w > 1.5 ? sampleCube(uCube7, cubeDirection(uLayerInfo[7].w)) : " +
            "texture(uTexture7, layerCoord(uLayerInfo[7], uLayerMatrix[7], uLayerOffset[7])), uLayerInfo[7]);\n";
        var sources = EngineShaderSources.Collect();
        foreach (var (name, first) in new[] { ("classic plain per-pixel cube fragment", FirstPerPixelCubeFragment),
                     ("classic plain per-vertex cube fragment", FirstPerVertexCubeFragment) })
        {
            string now = sources[name];
            Assert.DoesNotContain("uCube7", now);
            // Put the sampler's declaration and its use in layer 7 back: the text is then the first recording.
            string restored = now.Replace("uniform sampler2D uTexture7;\n", "uniform sampler2D uTexture7;\nuniform samplerCube uCube7;\n")
                .Replace(plainLayer, cubeLayer);
            Assert.Equal(first, Sha256(restored));
        }
    }

    [Fact]
    public void The_prelude_is_the_GLSL_330_core_version_line()
    {
        Assert.Equal("#version 330 core\n", ShaderPrelude.Vertex);
        Assert.Equal("#version 330 core\n", ShaderPrelude.Fragment);
    }

    [Fact]
    public void Every_engine_shader_starts_with_the_prelude_and_has_no_other_version_line()
    {
        foreach (var (name, source) in EngineShaderSources.Collect())
        {
            string prelude = name.EndsWith(" vertex", StringComparison.Ordinal) ? ShaderPrelude.Vertex : ShaderPrelude.Fragment;
            Assert.True(source.StartsWith(prelude, StringComparison.Ordinal), $"{name} does not start with the prelude");
            Assert.True(source.IndexOf("#version", prelude.Length, StringComparison.Ordinal) < 0, $"{name} has a second #version line");
        }
    }
}

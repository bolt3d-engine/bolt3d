using System.Text.RegularExpressions;

namespace Bolt.Tests.Mesh;

/// <summary>
/// The fragment shader's sampler budget: OpenGL 3.3 and GL ES 3.0 guarantee 16 texture units to a fragment shader, and
/// a driver may refuse to link a program that declares more sampler variables than that (whether or not two of them
/// read the same unit). Every feature set the mesh layer can build, with the engine's pieces, stays within 16.
/// </summary>
public partial class FragmentSamplerBudgetTests
{
    const int GuaranteedUnits = 16;

    [GeneratedRegex(@"^\s*uniform\s+(?:(?:lowp|mediump|highp)\s+)?sampler\w*\s+\w+", RegexOptions.Multiline)]
    private static partial Regex Sampler();

    internal static int Samplers(string source) => Sampler().Count(source);

    [Fact]
    public void Every_feature_set_declares_at_most_16_sampler_variables()
    {
        var table = ClassicShader.BuiltInPieces;
        var over = new List<string>();
        var seen = new HashSet<ShaderFeatures>();
        for (int bits = 0; bits < 256; bits++)
        {
            var features = (ShaderFeatures)bits;
            if ((features & ShaderFeatures.Skinned) != 0 && (features & ShaderFeatures.Morphed) != 0) continue;
            features = ClassicShader.WithImplied(features, table);
            if (!seen.Add(features)) continue;
            int count = Samplers(ClassicShader.FragmentSource(features, ClassicShader.PiecesOf(features, table)));
            if (count > GuaranteedUnits) over.Add($"{features}: {count}");
        }
        Assert.True(over.Count == 0, "feature sets over 16 samplers: " + string.Join("; ", over));
    }

    [Fact]
    public void The_counter_counts_every_sampler_kind() =>
        Assert.Equal(3, Samplers("""
            uniform sampler2D a;
            uniform samplerCube b;
            uniform highp sampler2DShadow c;
            uniform vec4 d;
            """));
}

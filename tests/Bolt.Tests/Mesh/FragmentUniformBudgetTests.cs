using System.Text.RegularExpressions;

namespace Bolt.Tests.Mesh;

/// <summary>
/// The fragment shader's uniform budget: OpenGL ES 3.0 guarantees 224 fragment uniform vectors. The declared uniforms
/// of the fragment source are counted as the GLSL ES packing rules do for the default block, one vector per
/// <c>float</c>, <c>int</c>, <c>bool</c>, <c>vec2..4</c>, three per <c>mat3</c>, four per <c>mat4</c>, times an array's
/// length; samplers take none. The counts are pinned so a piece that adds uniforms shows up here.
/// </summary>
public partial class FragmentUniformBudgetTests
{
    const int GlEs3Guaranteed = 224;

    [GeneratedRegex(@"^\s*uniform\s+(?:(?:lowp|mediump|highp)\s+)?(\w+)\s+(\w+)\s*(?:\[\s*(\d+)\s*\])?\s*;", RegexOptions.Multiline)]
    private static partial Regex Uniform();

    /// <summary>The uniform vectors the declarations of <paramref name="source"/> take.</summary>
    internal static int Vectors(string source)
    {
        var total = 0;
        var declared = source.Split('\n').Count(l => l.TrimStart().StartsWith("uniform ", StringComparison.Ordinal));
        if (declared != Uniform().Count(source))
            throw new InvalidOperationException("a uniform declaration the counter does not read");
        foreach (Match m in Uniform().Matches(source))
        {
            var type = m.Groups[1].Value;
            var count = m.Groups[3].Success ? int.Parse(m.Groups[3].Value) : 1;
            int each = type switch
            {
                "float" or "int" or "uint" or "bool" or "vec2" or "vec3" or "vec4" or "ivec2" or "ivec3" or "ivec4"
                    or "bvec2" or "bvec3" or "bvec4" => 1,
                "mat2" => 2,
                "mat3" => 3,
                "mat4" => 4,
                _ when type.StartsWith("sampler", StringComparison.Ordinal) => 0,
                _ => throw new InvalidOperationException($"uniform type {type} not counted"),
            };
            total += each * count;
        }
        return total;
    }

    [Fact]
    public void The_counter_counts_arrays_matrices_and_no_samplers() =>
        Assert.Equal(1 + 8 + 4 + 2 * 3 + 0, Vectors("""
            uniform float a;
            uniform vec4 b[8];
            uniform mat4 c;
            uniform mat3 d[2];
            uniform sampler2D e;
            """));

    [Fact]
    public void The_fragment_program_with_every_real_piece_stays_within_what_GL_ES_3_guarantees()
    {
        var basePerPixel = Vectors(ClassicShader.FragmentSource(ShaderFeatures.PerPixel, []));
        Assert.True(basePerPixel == 163, $"the base per-pixel program declares {basePerPixel} fragment uniform vectors");

        var three = ShaderFeatures.PerPixel | ShaderFeatures.Cube | ShaderFeatures.Instanced | ShaderFeatures.ClipPlane | ShaderFeatures.Surfaces;
        var withThree = Vectors(ClassicShader.FragmentSource(three, ClassicShader.PiecesOf(three, ClassicShader.BuiltInPieces)));
        Assert.True(withThree == 184, $"with Instanced, ClipPlane and Surfaces the fragment program declares {withThree} " +
            "uniform vectors");

        var all = three | ShaderFeatures.Shadows;
        var pieces = ClassicShader.PiecesOf(all, ClassicShader.BuiltInPieces);
        Assert.Equal([ClassicShader.InstancedPiece, ClassicShader.ClipPlanePiece, ClassicShader.SurfacesPiece,
            ClassicShader.ShadowsPiece], pieces);
        var withPieces = Vectors(ClassicShader.FragmentSource(all, pieces));
        Assert.True(withPieces == 222, $"with all four pieces (Instanced, ClipPlane, Surfaces, Shadows) the fragment program " +
            $"declares {withPieces} uniform vectors (base per-pixel {basePerPixel}; GL ES 3.0 guarantees {GlEs3Guaranteed})");
        Assert.True(withPieces <= GlEs3Guaranteed, $"{withPieces} fragment uniform vectors exceed {GlEs3Guaranteed}");
    }
}

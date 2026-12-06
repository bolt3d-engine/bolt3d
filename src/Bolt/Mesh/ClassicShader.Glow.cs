namespace Bolt;

/// <summary>
/// Vertex glow (<see cref="ShaderFeatures.VertexGlow"/>, <see cref="MaterialEffects.VertexGlow"/>): the vertex colour
/// is added to the lit colour before the clamp, <c>clamp(base * (ambient + diffuse) + vertex rgb, 0, 1)</c>, as
/// Direct3D 7 adds an emissive colour taken from the vertices (gxscene.cpp, FX_EMISSIVE). It is no
/// <see cref="ShaderPiece"/>: with lighting per vertex the lit colour is made in the vertex stage, where no hook
/// reaches it. Its text is compiled in only for programs with the bit, so every other program is byte for byte what it
/// was.
/// </summary>
internal sealed partial class ClassicShader
{
    /// <summary>The line of <see cref="LightingFormula"/> that makes the lit colour.</summary>
    private const string LitColourLine = "return clamp(base * (uAmbient + diffuse), 0.0, 1.0);";

    /// <summary><see cref="LitColourLine"/> with the glow added before the clamp.</summary>
    private const string GlowingLitColourLine = "return clamp(base * (uAmbient + diffuse) + classicGlow, 0.0, 1.0);";

    /// <summary>The global the lit colour adds: set before each call of <c>classicLight</c>.</summary>
    private const string GlowDeclaration = "vec3 classicGlow;               // VertexGlow: added to the lit colour, before the clamp\n";

    /// <summary>The vertex stage's varyings for the glow, with lighting per pixel.</summary>
    private const string GlowVertexDeclarations = "\n// VertexGlow: the vertex colour, added to the lit colour.\n" +
        "#if PER_PIXEL\nout vec3 vGlow; flat out vec3 vGlowFlat;\n#endif";

    /// <summary>In the vertex stage's <c>main</c>, once <c>base</c> is known: the glow for the lighting there, or for the
    /// fragment stage's.</summary>
    private const string GlowVertexStart = "\n#if PER_PIXEL\n    vGlow = vGlowFlat = aColor.rgb;\n#else\n    classicGlow = aColor.rgb;\n#endif";

    /// <summary>The fragment stage's varyings for the glow (lighting per pixel only).</summary>
    private const string GlowFragmentDeclarations = "\nin vec3 vGlow; flat in vec3 vGlowFlat;   // VertexGlow";

    /// <summary>In the fragment stage's <c>main</c>, before <c>classicLight</c> (lighting per pixel only).</summary>
    private const string GlowFragmentStart = "\n    classicGlow = flatShaded ? vGlowFlat : vGlow;";

    /// <summary><paramref name="lighting"/> (<see cref="LightingFormula"/> or its hooked form) with the glow added to
    /// the lit colour.</summary>
    private static string WithGlow(string lighting) =>
        lighting.Contains(LitColourLine, StringComparison.Ordinal)
            ? GlowDeclaration + lighting.Replace(LitColourLine, GlowingLitColourLine, StringComparison.Ordinal)
            : throw new InvalidOperationException($"The lighting formula no longer has the line '{LitColourLine}' vertex glow is added at.");

    /// <summary>Whether a draw of <paramref name="material"/> adds its vertex colours: <see cref="MaterialEffects.VertexGlow"/>
    /// without <see cref="MaterialEffects.VertexColor"/> (which wins).</summary>
    private static bool Glows(Material material) =>
        (material.Effects & (MaterialEffects.VertexGlow | MaterialEffects.VertexColor)) == MaterialEffects.VertexGlow;
}

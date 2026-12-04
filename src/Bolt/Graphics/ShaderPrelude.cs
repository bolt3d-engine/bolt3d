namespace Bolt;

/// <summary>
/// The first lines of every GLSL shader the engine compiles: the <c>#version</c> line, kept in one place so that a
/// port to another GLSL dialect (OpenGL ES) changes it here only.
/// </summary>
/// <remarks>
/// Port note for GLSL ES 3.00: the fragment prelude needs default precisions besides <c>#version 300 es</c>:
/// <c>precision highp float; precision highp int; precision highp sampler2DShadow;</c> (ES gives a fragment shader no
/// default precision for <c>float</c> or <c>sampler2DShadow</c>, and only mediump for <c>int</c>; the shadow piece's
/// depth comparisons and the shaders' index arithmetic want highp).
/// </remarks>
public static class ShaderPrelude
{
    /// <summary>The text every vertex shader starts with, ending in a newline.</summary>
    public const string Vertex = "#version 330 core\n";

    /// <summary>The text every fragment shader starts with, ending in a newline.</summary>
    public const string Fragment = "#version 330 core\n";

    /// <summary>
    /// A complete vertex shader for <see cref="Frame.DrawFullScreen"/> (it starts with <see cref="Vertex"/>; pair it with a
    /// fragment shader that starts with <see cref="Fragment"/>). It gives the fragment shader two inputs:
    /// <list type="bullet">
    /// <item><c>in vec2 vUv</c>: where to sample <c>uTexture0</c>. <c>texture(uTexture0, vUv)</c> is the pixel of
    /// <c>uTexture0</c> at the same place of the picture as the pixel being written, whether <c>uTexture0</c> is stored
    /// top-down (uploaded or loaded) or bottom-up (a render target's texture; see <see cref="Texture.IsBottomUp"/>) and
    /// whether the pass draws into the window or a render target. For a top-down <c>uTexture0</c> it equals
    /// <c>vPicture</c>; for a bottom-up one it is <c>vec2(vPicture.x, 1.0 - vPicture.y)</c>.</item>
    /// <item><c>in vec2 vPicture</c>: the place in the picture, (0,0) at its top-left corner and (1,1) at its
    /// bottom-right, whatever any texture's row order. Use it for positions given in the picture (a point on screen, a
    /// distance from the centre), and to sample a texture whose row order differs from <c>uTexture0</c>'s: a top-down
    /// texture at <c>vPicture</c>, a bottom-up one at <c>vec2(vPicture.x, 1.0 - vPicture.y)</c>.</item>
    /// </list>
    /// The row order of <c>uTexture0</c> arrives as <c>uniform float uTexture0BottomUp</c> (1 bottom-up, 0 top-down),
    /// set by <see cref="Frame.DrawFullScreen"/> before every pass; the fragment shader may declare it too.
    /// </summary>
    public const string FullScreenVertex = Vertex + """
        layout(location = 0) in vec2 aPosition;
        uniform float uTexture0BottomUp;
        out vec2 vUv;
        out vec2 vPicture;
        void main()
        {
            gl_Position = vec4(aPosition, 0.0, 1.0);
            vPicture = vec2(aPosition.x * 0.5 + 0.5, 0.5 - aPosition.y * 0.5);
            vUv = vec2(vPicture.x, mix(vPicture.y, 1.0 - vPicture.y, uTexture0BottomUp));
        }

        """;
}

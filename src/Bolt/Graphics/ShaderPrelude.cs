namespace Bolt;

/// <summary>
/// The first lines of every GLSL shader the engine compiles: the <c>#version</c> line, kept in one place so that a
/// port to another GLSL dialect (OpenGL ES) changes it here only.
/// </summary>
public static class ShaderPrelude
{
    /// <summary>The text every vertex shader starts with, ending in a newline.</summary>
    public const string Vertex = "#version 330 core\n";

    /// <summary>The text every fragment shader starts with, ending in a newline.</summary>
    public const string Fragment = "#version 330 core\n";
}

namespace Bolt;

internal static class BuiltInShaders
{
    public const string Sprite2DVertex = """
        #version 330 core
        layout(location = 0) in vec3 aPosition;
        layout(location = 1) in vec2 aTexCoord;
        layout(location = 2) in vec4 aColor;
        uniform mat4 uProjection;
        out vec2 vTexCoord; out vec4 vColor;
        void main() { vTexCoord = aTexCoord; vColor = aColor; gl_Position = uProjection * vec4(aPosition, 1.0); }
        """;

    public const string Sprite2DFragment = """
        #version 330 core
        in vec2 vTexCoord; in vec4 vColor;
        uniform sampler2D uTexture0;
        out vec4 fragColor;
        void main() { fragColor = texture(uTexture0, vTexCoord) * vColor; }
        """;
}

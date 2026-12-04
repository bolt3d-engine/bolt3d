using System.Runtime.CompilerServices;

namespace Bolt.Graphics.Gpu;

internal readonly record struct GpuHandle(int Id)
{
    public bool IsValid => Id != 0;
}

internal readonly record struct TextureDesc(int Width, int Height, TextureFilter Filter, TextureWrap Wrap,
    TextureFormat Format = TextureFormat.Rgba8);

internal enum BufferKind { Vertex, Index }

internal enum UniformKind { Int1, Float1, Float2, Float3, Float4, Matrix4 }

[InlineArray(8)]
internal struct TextureSlots
{
    private GpuHandle _e0;
}

internal struct DrawCall
{
    public GpuHandle VertexBuffer, IndexBuffer, Shader;
    public VertexLayout Layout;
    public GpuHandle ExtraVertexBuffer;     // a second vertex stream, or default for none
    public VertexLayout? ExtraLayout;
    public RenderState State;
    public int IndexStart, IndexCount;
    public TextureSlots Textures;
    public int TextureCount;
    public TextureSlots CubeTextures;       // bound to units CubeUnitBase + i, read by samplerCube uCube0..6
    public int CubeTextureCount;            // at most 7
    public GpuHandle ShadowTexture;         // bound to the shadow unit (15), read by uShadowAtlas; default for none
    public GpuHandle InstanceBuffer;        // per-instance attributes (divisor 1), or default for none
    public VertexLayout? InstanceLayout;
    public int InstanceCount;               // copies drawn; 0 = not instanced (one plain draw)
}

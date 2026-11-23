using System.Numerics;
using System.Runtime.InteropServices;

namespace Bolt;

/// <summary>The vertex the 2D batcher emits: position, texture coordinate, colour. 24 bytes, no padding.</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct Vertex2D
{
    public Vector3 Position;
    public Vector2 TexCoord;
    public Color Color;

    public static readonly VertexLayout Layout = new(
        new VertexElement("aPosition", VertexFormat.Float3),
        new VertexElement("aTexCoord", VertexFormat.Float2),
        new VertexElement("aColor", VertexFormat.Byte4Normalized));
}

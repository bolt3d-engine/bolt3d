using System.Numerics;
using System.Runtime.InteropServices;

namespace Bolt;

/// <summary>A vertex of a <see cref="Mesh"/>: position, normal, colour and two texture coordinate sets. 44 bytes, no padding.</summary>
[StructLayout(LayoutKind.Sequential)]
public struct Vertex3D
{
    public Vector3 Position;
    public Vector3 Normal;
    public Color Color;
    public Vector2 TexCoord0;
    public Vector2 TexCoord1;

    internal static readonly VertexLayout Layout = new(
        new VertexElement("aPosition", VertexFormat.Float3),
        new VertexElement("aNormal", VertexFormat.Float3),
        new VertexElement("aColor", VertexFormat.Byte4Normalized),
        new VertexElement("aTexCoord0", VertexFormat.Float2),
        new VertexElement("aTexCoord1", VertexFormat.Float2));
}

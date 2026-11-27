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

    /// <summary>
    /// The attribute location where a mesh's extra stream (<see cref="BoneWeights"/> or <see cref="MorphTarget"/>)
    /// starts: after the vertex's five attributes and the barycentric coordinate of the wireframe copy (location 5).
    /// </summary>
    internal const int ExtraLocation = 6;
}

/// <summary>
/// The bones a vertex of a skinned <see cref="Mesh"/> follows: up to four bone indices (each less than
/// <see cref="Mesh.MaxBones"/>) and their weights. Used as given: the skinned position is the weighted sum of the
/// vertex moved by each bone, so weights normally add up to 1. A slot with weight 0 is ignored (its bone needs no
/// matrix in the draw); a vertex whose weights add up to 0 follows no bone (it stays as given). 20 bytes, no padding.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public struct BoneWeights
{
    public byte B0, B1, B2, B3;
    public float W0, W1, W2, W3;

    internal static readonly VertexLayout Layout = new(
        new VertexElement("aBones", VertexFormat.Byte4),
        new VertexElement("aWeights", VertexFormat.Float4)) { FirstLocation = Vertex3D.ExtraLocation };
}

/// <summary>
/// A vertex of the second frame of a morphed <see cref="Mesh"/>: its position and normal there. A draw blends from the
/// vertex (the first frame) to this by the morph factor. 24 bytes, no padding.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
public struct MorphTarget
{
    public Vector3 Position;
    public Vector3 Normal;

    internal static readonly VertexLayout Layout = new(
        new VertexElement("aPosition2", VertexFormat.Float3),
        new VertexElement("aNormal2", VertexFormat.Float3)) { FirstLocation = Vertex3D.ExtraLocation };
}

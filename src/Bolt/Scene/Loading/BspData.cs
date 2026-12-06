using System.Numerics;
using Bolt.Scene.Geom;

namespace Bolt.Scene.Loading;

/// <summary>One drawn vertex of a Quake 3 level, in Bolt coordinates: the file's position and normal through
/// <c>(x, y, z) -> (-y, z, x)</c>, the colour's red, green and blue bytes (alpha is always 255), the file's lightmap uv
/// (Blitz3D's first uv set) and texture uv (its second).</summary>
internal readonly record struct BspVertex(Vector3 Position, Vector3 Normal, byte R, byte G, byte B,
    Vector2 LightmapUv, Vector2 TextureUv);

/// <summary>The drawn faces of one (texture, lightmap) pair: q3bsprep.cpp's <c>Surf</c>. Vertices are shared within
/// one face only; <see cref="Triangles"/> are three indices into <see cref="Vertices"/> each, in the file's
/// winding.</summary>
internal sealed class BspSurface
{
    /// <summary>Index into <see cref="BspData.Textures"/>; -1: untextured.</summary>
    public int Texture;

    /// <summary>Index into <see cref="BspData.Lightmaps"/>; -1: none (also for an index past the file's
    /// lightmaps).</summary>
    public int Lightmap;

    public List<BspVertex> Vertices = [];
    public List<int> Triangles = [];
}

/// <summary>A Quake 3 level read into plain data by <see cref="BspFile"/>, already in Bolt coordinates.</summary>
internal sealed class BspData
{
    /// <summary>The texture names in file order, without extension, as the file writes them.</summary>
    public string[] Textures = [];

    /// <summary>Each <see cref="BspFile.LightmapSize"/> squared texels of RGBA, alpha 255, gamma applied.</summary>
    public byte[][] Lightmaps = [];

    /// <summary>One per (texture, lightmap) pair of the drawn faces, in the order each pair is first met.</summary>
    public List<BspSurface> Surfaces = [];

    /// <summary>The vertices the collision triangles use, in order of first use.</summary>
    public List<BVector> CollisionVertices = [];

    /// <summary>Three indices into <see cref="CollisionVertices"/> per triangle, in the file's winding.</summary>
    public List<int> CollisionTriangles = [];

    /// <summary>The box around every drawn vertex; empty (<c>new BBox()</c>) when nothing is drawn.</summary>
    public BBox DrawBox = new();

    /// <summary>The box around <see cref="CollisionVertices"/>; empty when there are none.</summary>
    public BBox CollisionBox = new();
}

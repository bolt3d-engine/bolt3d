using System.Buffers.Binary;
using System.Numerics;

namespace Bolt.Scene.Loading;

/// <summary>
/// A Quake 2 <c>.md2</c> model read into plain data: Blitz3D's <c>MD2Rep</c> (md2rep.cpp) without its graphics mesh.
/// No entity kind and no drawing here; a later task builds a morphing mesh from it and interpolates frames
/// <c>(b - a) * t + a</c> as <c>MD2Rep::render</c> does.
/// </summary>
/// <remarks>
/// <para><b>Render vertices.</b> The file's triangles name a vertex and a texture coordinate separately. As md2rep.cpp,
/// every distinct (vertex index, st index) pair becomes one render vertex, numbered in order of first use while the
/// triangles are walked in file order, corner 0 to 2. <see cref="Triangles"/> index them and swap each triangle's
/// second and third corner (<c>setTriangle( k, v0, v2, v1 )</c>).</para>
/// <para><b>Axes.</b> Quake (x, y, z) becomes Blitz3D (y, z, x), no sign change, for positions (md2rep.cpp swaps the
/// vertex bytes, the frame scale and the translate) and for the normals table (<see cref="Md2Normals"/>). A position is
/// <c>byte * scale + translate</c> in single precision.</para>
/// <para><b>Storage.</b> Blitz3D expands every frame to one 4-byte entry per render vertex. This keeps each frame's raw
/// vertex bytes as the file has them (x, y, z in Quake order, then the normal index) plus one table mapping each render
/// vertex to its raw vertex, and decodes on request: <see cref="Position"/>, <see cref="Normal"/>,
/// <see cref="DecodeFrame"/>. Memory and the work of reading are then proportional to the file, whatever a hostile file
/// makes of its render vertices (one raw vertex with 65,536 st indices over many tiny frames).</para>
/// <para><b>What Blitz3D ignores, and so does this:</b> the skin names, the GL command list, the frame names, the
/// header fields numSkins, numGlCommands and the end offset. It has no limit on frames or vertices beyond its 16-bit
/// triangle indices. It checks only the magic and version 8, and reads frames one after another assuming
/// <c>frameSize == 40 + 4 * numVertices</c>; this class steps by the header's <c>frameSize</c> (the same for every real
/// file) and refuses a smaller one.</para>
/// <para><b>Refused (null) where Blitz3D would read outside its buffers or past a short file:</b> bad magic or version,
/// negative counts or offsets, tables or frames that do not fit in the file, a triangle naming a vertex or st index
/// outside its table, a render vertex whose normal index is 162 or more, more than 65536 render vertices (Blitz3D's
/// 16-bit triangle indices would wrap). A normal index on a vertex no triangle uses is not looked at.</para>
/// </remarks>
internal sealed class Md2Data
{
    const int HeaderSize = 68;
    const int FrameHeaderSize = 40;
    const int MagicIdp2 = 0x32504449; // "IDP2" as little-endian bytes

    readonly Frame[] frames;
    readonly int[] triangles;
    readonly Vector2[] texCoords;
    readonly int[] rawOf;

    Md2Data(Frame[] frames, int[] triangles, Vector2[] texCoords, int[] rawOf, Vector3 boundsMin, Vector3 boundsMax)
    {
        this.frames = frames;
        this.triangles = triangles;
        this.texCoords = texCoords;
        this.rawOf = rawOf;
        BoundsMin = boundsMin;
        BoundsMax = boundsMax;
    }

    /// <summary>Blitz3D's <c>numFrames()</c> (<c>MD2AnimLength</c>); 0 is a file Blitz3D calls invalid.</summary>
    public int FrameCount => frames.Length;

    /// <summary>Render vertices (see remarks): the length of every frame's vertex arrays.</summary>
    public int VertexCount => texCoords.Length;

    public int TriangleCount => triangles.Length / 3;

    /// <summary>Three render-vertex indices per triangle, in Blitz3D's winding.</summary>
    public ReadOnlySpan<int> Triangles => triangles;

    /// <summary>u and v per render vertex: st divided by the skin width and height, v not flipped.</summary>
    public ReadOnlySpan<Vector2> TexCoords => texCoords;

    /// <summary>The box over every vertex of every frame (md2rep.cpp <c>getBox</c>); zero when there are none.</summary>
    public Vector3 BoundsMin { get; }

    /// <summary>See <see cref="BoundsMin"/>.</summary>
    public Vector3 BoundsMax { get; }

    /// <summary>Render vertex <paramref name="vertex"/> of frame <paramref name="frame"/>, in Blitz3D axes.</summary>
    public Vector3 Position(int frame, int vertex) => Decode(FrameAt(frame), RawAt(vertex) * 4);

    /// <summary>The unit normal of that vertex, from the table, in Blitz3D axes.</summary>
    public Vector3 Normal(int frame, int vertex) => Md2Normals.Get(FrameAt(frame).Verts[RawAt(vertex) * 4 + 3]);

    /// <summary>Fills <paramref name="positions"/> and <paramref name="normals"/> (each at least <see cref="VertexCount"/> long).</summary>
    public void DecodeFrame(int frame, Span<Vector3> positions, Span<Vector3> normals)
    {
        var f = FrameAt(frame);
        var count = VertexCount;
        if (positions.Length < count || normals.Length < count)
            throw new ArgumentException("spans shorter than VertexCount");
        for (var v = 0; v < count; v++)
        {
            var at = rawOf[v] * 4;
            positions[v] = Decode(f, at);
            normals[v] = Md2Normals.Get(f.Verts[at + 3]);
        }
    }

    Frame FrameAt(int frame)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(frame);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(frame, frames.Length);
        return frames[frame];
    }

    int RawAt(int vertex)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(vertex);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(vertex, rawOf.Length);
        return rawOf[vertex];
    }

    // raw bytes are Quake (x, y, z); Blitz3D (x, y, z) = Quake (y, z, x), as md2rep.cpp's v->x=mv.y, v->y=mv.z, v->z=mv.x
    static Vector3 Decode(Frame f, int at) => new(
        f.Verts[at + 1] * f.Scale.X + f.Trans.X,
        f.Verts[at + 2] * f.Scale.Y + f.Trans.Y,
        f.Verts[at] * f.Scale.Z + f.Trans.Z);

    /// <summary>Reads <paramref name="path"/>; null when it cannot be read or is not a usable MD2 file.</summary>
    public static Md2Data? Load(string path)
    {
        byte[] bytes;
        try { bytes = File.ReadAllBytes(path); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException
                                      or OutOfMemoryException)
        {
            return null;
        }
        return Parse(bytes);
    }

    /// <summary>Reads a file's bytes; null when they are not a usable MD2 file (see remarks).</summary>
    public static Md2Data? Parse(ReadOnlySpan<byte> data)
    {
        if (data.Length < HeaderSize)
            return null;
        if (Int(data, 0) != MagicIdp2 || Int(data, 1) != 8)
            return null;
        int skinWidth = Int(data, 2), skinHeight = Int(data, 3), frameSize = Int(data, 4);
        int numVertices = Int(data, 6), numTexCoords = Int(data, 7), numTriangles = Int(data, 8), numFrames = Int(data, 10);
        int offTex = Int(data, 12), offTris = Int(data, 13), offFrames = Int(data, 14);
        if (numVertices < 0 || numTexCoords < 0 || numTriangles < 0 || numFrames < 0)
            return null;

        long length = data.Length;
        if (!Fits(offTex, numTexCoords, 4, length) || !Fits(offTris, numTriangles, 12, length))
            return null;
        var neededFrame = FrameHeaderSize + 4L * numVertices;
        if (numFrames > 0)
        {
            if (frameSize < neededFrame || offFrames < 0)
                return null;
            if (offFrames + (numFrames - 1L) * frameSize + neededFrame > length)
                return null;
        }

        // render vertices: distinct (vertex, st) pairs in order of first use (md2rep.cpp t_map)
        var pairs = new List<(int vertex, int st)>();
        var map = new Dictionary<uint, int>();
        var tris = new int[numTriangles * 3];
        for (var k = 0; k < numTriangles; k++)
        {
            var t = data[(offTris + k * 12)..];
            int c0 = 0, c1 = 0, c2 = 0;
            for (var j = 0; j < 3; j++)
            {
                int vi = BinaryPrimitives.ReadUInt16LittleEndian(t[(j * 2)..]);
                int si = BinaryPrimitives.ReadUInt16LittleEndian(t[(6 + j * 2)..]);
                if (vi >= numVertices || si >= numTexCoords)
                    return null;
                var key = (uint)vi | (uint)si << 16;
                if (!map.TryGetValue(key, out var index))
                {
                    index = pairs.Count;
                    if (index > ushort.MaxValue)
                        return null;
                    map.Add(key, index);
                    pairs.Add((vi, si));
                }
                if (j == 0) c0 = index; else if (j == 1) c1 = index; else c2 = index;
            }
            tris[k * 3] = c0;
            tris[k * 3 + 1] = c2;
            tris[k * 3 + 2] = c1;
        }

        var vertexCount = pairs.Count;
        var uvs = new Vector2[vertexCount];
        var rawOf = new int[vertexCount];
        // the raw vertices the render vertices use, each once, in order of first use
        var used = new List<int>();
        var seen = new HashSet<int>();
        for (var i = 0; i < vertexCount; i++)
        {
            rawOf[i] = pairs[i].vertex;
            if (seen.Add(pairs[i].vertex))
                used.Add(pairs[i].vertex);
            var st = data[(offTex + pairs[i].st * 4)..];
            uvs[i] = new Vector2(
                BinaryPrimitives.ReadInt16LittleEndian(st) / (float)skinWidth,
                BinaryPrimitives.ReadInt16LittleEndian(st[2..]) / (float)skinHeight);
        }

        var frames = new Frame[numFrames];
        var min = new Vector3(float.PositiveInfinity);
        var max = new Vector3(float.NegativeInfinity);
        for (var k = 0; k < numFrames; k++)
        {
            var f = data[(int)(offFrames + (long)k * frameSize)..];
            // Quake (x, y, z) -> Blitz3D (y, z, x), also for scale and translate
            var scale = new Vector3(Float(f, 1), Float(f, 2), Float(f, 0));
            var trans = new Vector3(Float(f, 4), Float(f, 5), Float(f, 3));
            // frames are stepped by frameSize >= 40 + 4 * numVertices: together these copies are no longer than the file
            var verts = f.Slice(FrameHeaderSize, 4 * numVertices).ToArray();
            var frame = new Frame(scale, trans, verts);
            // the box and the normal check over the raw vertices in use: the same positions as all render vertices
            foreach (var r in used)
            {
                if (verts[r * 4 + 3] >= Md2Normals.Count)
                    return null;
                var p = Decode(frame, r * 4);
                min = Vector3.Min(min, p);
                max = Vector3.Max(max, p);
            }
            frames[k] = frame;
        }
        if (vertexCount == 0 || numFrames == 0)
            min = max = Vector3.Zero;
        return new Md2Data(frames, tris, uvs, rawOf, min, max);
    }

    static int Int(ReadOnlySpan<byte> data, int index) => BinaryPrimitives.ReadInt32LittleEndian(data[(index * 4)..]);

    static float Float(ReadOnlySpan<byte> data, int index) => BinaryPrimitives.ReadSingleLittleEndian(data[(index * 4)..]);

    static bool Fits(int offset, int count, int size, long length) =>
        count == 0 || (offset >= 0 && offset + (long)count * size <= length);

    sealed record Frame(Vector3 Scale, Vector3 Trans, byte[] Verts);
}

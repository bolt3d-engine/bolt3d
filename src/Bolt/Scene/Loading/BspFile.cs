using System.Buffers.Binary;
using System.Numerics;
using System.Text;
using Bolt.Scene.Geom;

namespace Bolt.Scene.Loading;

/// <summary>
/// Reads a Quake 3 <c>.bsp</c> level into <see cref="BspData"/> as Blitz3D's <c>Q3BSPRep</c> (q3bsprep.cpp) builds it,
/// without graphics: a pure function from bytes to data.
/// </summary>
/// <remarks>
/// <para><b>Which faces.</b> The tree is walked from node 0, front child before back child, depth first; in each leaf
/// its leaf faces in order. A face is judged the first time a leaf names it (<c>createLeaf</c>): polygon and mesh faces
/// with no mesh vertices or a count not a multiple of 3 are skipped, as are billboards; a face whose texture is not
/// solid (contents bit 1) is skipped entirely; one whose texture has the sky or no-draw flag is solid but not drawn; a
/// face with a negative texture index is drawn untextured and solid. A face is drawn when at least one leaf with a
/// cluster of 0 or more names it (Blitz3D never draws a leaf of cluster -1); every kept face is solid. Faces no
/// reachable leaf names are neither.</para>
/// <para><b>Surfaces.</b> Drawn faces are grouped by (texture, lightmap) in the order each pair is first met; a
/// lightmap index outside the file's lightmaps is "none" (-1). A face's triangles are its mesh vertices plus its first
/// vertex; vertices are shared within one face only (<c>meshFace</c>).</para>
/// <para><b>Collisions.</b> The triangles of every kept face, added once in the order faces are first met (Blitz3D
/// adds those of an undrawn solid face again at each later mention; nothing can tell). Only the vertices they use are
/// kept.</para>
/// <para><b>Coordinates.</b> Quake (x, y, z) is Bolt (-y, z, x) for positions and normals (<c>tf</c>); no scaling;
/// winding as in the file.</para>
/// <para><b>Refused.</b> Where Blitz3D would read outside its buffers (a lump outside the file, an index out of range,
/// a tree that reaches a node twice, no nodes at all) the result is null with a problem text; a file that is not a
/// level (unreadable, short, wrong magic or version) is null with no problem, as Blitz3D returns 0 silently. Patch
/// faces (type 2) are not read yet.</para>
/// </remarks>
internal static class BspFile
{
    /// <summary>The side of a lightmap in texels.</summary>
    public const int LightmapSize = 128;

    const uint Magic = 0x50534249; // "IBSP" as little-endian bytes
    const int Version = 46;
    const int LumpCount = 17;
    const int HeaderSize = 8 + LumpCount * 8;

    const int TextureSize = 72, TextureNameSize = 64, NodeSize = 36, LeafSize = 48, IndexSize = 4, VertexSize = 44,
        FaceSize = 104;
    const int LightmapBytes = LightmapSize * LightmapSize * 3;

    /// <summary><c>q3_tex.contents</c>: the face is kept (and solid) only with this bit.</summary>
    const int ContentsSolid = 1;

    /// <summary><c>q3_tex.flags</c> bits of faces that are solid but not drawn: sky (0x4) and no-draw (0x80).</summary>
    const int FlagsNotDrawn = 0x4 | 0x80;

    /// <summary>The directory entries (lumps) of the format.</summary>
    enum Lump
    {
        Entities, Textures, Planes, Nodes, Leaves, LeafFaces, LeafBrushes, Models, Brushes, BrushSides, Vertices,
        MeshVertices, Effects, Faces, Lightmaps, LightVolumes, Visibility,
    }

    /// <summary>The lumps this reader reads; the others are not looked at (Blitz3D reads planes and the visibility
    /// data for drawing only some leaves, which Bolt does not do).</summary>
    static readonly Lump[] LumpsRead =
        [Lump.Textures, Lump.Nodes, Lump.Leaves, Lump.LeafFaces, Lump.Vertices, Lump.MeshVertices, Lump.Faces, Lump.Lightmaps];

    /// <summary><c>q3_face.type</c>.</summary>
    enum FaceType { Polygon = 1, Patch = 2, Mesh = 3, Billboard = 4 }

    /// <summary>Reads <paramref name="path"/> through <see cref="ModelLoader.ReadFile"/>; null with no problem when it
    /// cannot be read, otherwise as <see cref="Parse"/>.</summary>
    public static BspData? Load(string path, float gamma, out string? problem)
    {
        problem = null;
        return ModelLoader.ReadFile(path) is { } bytes ? Parse(bytes, gamma, out problem) : null;
    }

    /// <summary>Reads a file's bytes (see remarks). Null with <paramref name="problem"/> null: not a level; null with a
    /// problem: a malformed level, the problem naming why.</summary>
    /// <param name="gamma">Blitz3D's <c>gamma_adj</c> for the lightmaps.</param>
    public static BspData? Parse(ReadOnlySpan<byte> data, float gamma, out string? problem)
    {
        problem = null;
        if (data.Length < 8 || BinaryPrimitives.ReadUInt32LittleEndian(data) != Magic || Int(data, 4) != Version)
            return null;
        if (data.Length < HeaderSize)
        {
            problem = "the header is cut short";
            return null;
        }

        var reader = new Reader();
        foreach (var lump in LumpsRead)
        {
            var at = 8 + (int)lump * 8;
            int offset = Int(data, at), length = Int(data, at + 4);
            if (offset == 0 || length == 0)
                continue; // absent, as Blitz3D reads it
            if (offset < 0 || length < 0 || (long)offset + length > data.Length)
            {
                problem = $"lump {(int)lump} lies outside the file";
                return null;
            }
            reader.Set(lump, data.Slice(offset, length));
        }
        problem = reader.Read();
        return problem == null ? reader.Result : null;
    }

    static int Int(ReadOnlySpan<byte> data, int at) => BinaryPrimitives.ReadInt32LittleEndian(data[at..]);

    static float Float(ReadOnlySpan<byte> data, int at) => BinaryPrimitives.ReadSingleLittleEndian(data[at..]);

    /// <summary>Quake (x, y, z) to Bolt (-y, z, x): q3bsprep.cpp's <c>tf</c>.</summary>
    static Vector3 ToBolt(float x, float y, float z) => new(-y, z, x);

    /// <summary>What is known of a face once a leaf has named it.</summary>
    [Flags]
    enum FaceState : byte
    {
        Seen = 1,
        /// <summary>Kept and drawable (its texture allows it); drawn when also <see cref="Visible"/>.</summary>
        Drawable = 2,
        /// <summary>Named by a leaf with a cluster of 0 or more.</summary>
        Visible = 4,
    }

    ref struct Reader
    {
        ReadOnlySpan<byte> textures, nodes, leaves, leafFaces, vertices, meshVertices, faces;
        int lightmapCount;
        FaceState[] state;
        List<int> drawable;
        int[] collisionIndex; // per file vertex: its collision vertex + 1, 0 when not yet used

        public BspData Result;

        public Reader()
        {
            state = [];
            drawable = [];
            collisionIndex = [];
            Result = new BspData();
        }

        public void Set(Lump lump, ReadOnlySpan<byte> bytes)
        {
            switch (lump)
            {
                case Lump.Textures: textures = bytes; break;
                case Lump.Nodes: nodes = bytes; break;
                case Lump.Leaves: leaves = bytes; break;
                case Lump.LeafFaces: leafFaces = bytes; break;
                case Lump.Vertices: vertices = bytes; break;
                case Lump.MeshVertices: meshVertices = bytes; break;
                case Lump.Faces: faces = bytes; break;
                case Lump.Lightmaps: lightmapCount = bytes.Length / LightmapBytes; break;
            }
        }

        readonly int TextureCount => textures.Length / TextureSize;
        readonly int NodeCount => nodes.Length / NodeSize;
        readonly int LeafCount => leaves.Length / LeafSize;
        readonly int LeafFaceCount => leafFaces.Length / IndexSize;
        readonly int VertexCount => vertices.Length / VertexSize;
        readonly int MeshVertexCount => meshVertices.Length / IndexSize;
        readonly int FaceCount => faces.Length / FaceSize;

        public string? Read()
        {
            var names = new string[TextureCount];
            for (var k = 0; k < names.Length; k++)
            {
                var name = textures.Slice(k * TextureSize, TextureNameSize);
                var end = name.IndexOf((byte)0);
                names[k] = Encoding.Latin1.GetString(end < 0 ? name : name[..end]);
            }
            Result.Textures = names;

            state = new FaceState[FaceCount];
            collisionIndex = new int[VertexCount];
            if (Walk() is { } problem)
                return problem;
            BuildSurfaces();
            return null;
        }

        /// <summary>Node 0 down, front child first, with an explicit stack; a child is a node index, or a leaf as
        /// <c>-(leaf + 1)</c>.</summary>
        string? Walk()
        {
            if (NodeCount == 0)
                return "the level has no nodes";
            var visited = new bool[NodeCount];
            var stack = new Stack<int>();
            stack.Push(0);
            while (stack.TryPop(out var child))
            {
                if (child >= 0)
                {
                    if (child >= NodeCount)
                        return $"node {child} is out of range";
                    if (visited[child])
                        return $"node {child} is reached twice";
                    visited[child] = true;
                    var node = nodes.Slice(child * NodeSize, NodeSize);
                    stack.Push(Int(node, 8)); // back
                    stack.Push(Int(node, 4)); // front, taken first
                }
                else
                {
                    var leaf = ~child; // -child - 1, without overflow
                    if (leaf >= LeafCount)
                        return $"leaf {leaf} is out of range";
                    if (VisitLeaf(leaf) is { } problem)
                        return problem;
                }
            }
            return null;
        }

        string? VisitLeaf(int leaf)
        {
            var record = leaves.Slice(leaf * LeafSize, LeafSize);
            int cluster = Int(record, 0), first = Int(record, 32), count = Int(record, 36);
            if (first < 0 || count < 0 || (long)first + count > LeafFaceCount)
                return $"leaf {leaf} lists faces outside the leaf face lump";
            for (var k = 0; k < count; k++)
            {
                var face = Int(leafFaces, (first + k) * IndexSize);
                if ((uint)face >= (uint)FaceCount)
                    return $"face {face} is out of range";
                if ((state[face] & FaceState.Seen) == 0)
                {
                    state[face] |= FaceState.Seen;
                    if (FirstMention(face) is { } problem)
                        return problem;
                }
                if (cluster >= 0 && (state[face] & FaceState.Drawable) != 0)
                    state[face] |= FaceState.Visible;
            }
            return null;
        }

        /// <summary>Judges a face (<c>createLeaf</c>), checks its indices and adds its collision triangles.</summary>
        string? FirstMention(int face)
        {
            var record = faces.Slice(face * FaceSize, FaceSize);
            var type = (FaceType)Int(record, 8);
            var meshCount = Int(record, 24);
            if (type is FaceType.Polygon or FaceType.Mesh)
            {
                if (meshCount == 0 || meshCount % 3 != 0)
                    return null;
            }
            else
            {
                return null; // billboards and unknown types; patches are not read yet
            }

            var draw = true;
            var texture = Int(record, 0);
            if (texture >= 0)
            {
                if (texture >= TextureCount)
                    return $"face {face} has texture {texture} out of range";
                var tex = textures.Slice(texture * TextureSize, TextureSize);
                if ((Int(tex, TextureNameSize + 4) & ContentsSolid) == 0)
                    return null;
                if ((Int(tex, TextureNameSize) & FlagsNotDrawn) != 0)
                    draw = false;
            }

            int firstVertex = Int(record, 12), firstMesh = Int(record, 20);
            if (firstMesh < 0 || meshCount < 0 || (long)firstMesh + meshCount > MeshVertexCount)
                return $"face {face} uses mesh vertices outside the mesh vertex lump";
            for (var k = 0; k < meshCount; k++)
            {
                var v = (long)firstVertex + Int(meshVertices, (firstMesh + k) * IndexSize);
                if (v < 0 || v >= VertexCount)
                    return $"face {face} uses vertices outside the vertex lump";
            }

            for (var k = 0; k < meshCount; k++)
                Result.CollisionTriangles.Add(CollisionVertex(firstVertex + Int(meshVertices, (firstMesh + k) * IndexSize)));
            if (draw)
            {
                state[face] |= FaceState.Drawable;
                drawable.Add(face);
            }
            return null;
        }

        int CollisionVertex(int vertex)
        {
            if (collisionIndex[vertex] == 0)
            {
                var at = vertex * VertexSize;
                var p = BVector.FromNumerics(ToBolt(Float(vertices, at), Float(vertices, at + 4), Float(vertices, at + 8)));
                Result.CollisionVertices.Add(p);
                Result.CollisionBox.Update(p);
                collisionIndex[vertex] = Result.CollisionVertices.Count;
            }
            return collisionIndex[vertex] - 1;
        }

        /// <summary>The drawn faces, in the order first met, into surfaces by (texture, lightmap).</summary>
        readonly void BuildSurfaces()
        {
            var surfaces = new Dictionary<(int texture, int lightmap), BspSurface>();
            var shared = new Dictionary<int, int>();
            foreach (var face in drawable)
            {
                if ((state[face] & FaceState.Visible) == 0)
                    continue;
                var record = faces.Slice(face * FaceSize, FaceSize);
                var texture = Math.Max(Int(record, 0), -1);
                var lightmap = Int(record, 28);
                if (lightmap < 0 || lightmap >= lightmapCount)
                    lightmap = -1;
                if (!surfaces.TryGetValue((texture, lightmap), out var surface))
                {
                    surface = new BspSurface { Texture = texture, Lightmap = lightmap };
                    surfaces.Add((texture, lightmap), surface);
                    Result.Surfaces.Add(surface);
                }

                int firstVertex = Int(record, 12), firstMesh = Int(record, 20), meshCount = Int(record, 24);
                shared.Clear();
                for (var k = 0; k < meshCount; k++)
                {
                    var v = firstVertex + Int(meshVertices, (firstMesh + k) * IndexSize);
                    if (!shared.TryGetValue(v, out var index))
                    {
                        index = surface.Vertices.Count;
                        shared.Add(v, index);
                        var vertex = ReadVertex(v);
                        surface.Vertices.Add(vertex);
                        Result.DrawBox.Update(BVector.FromNumerics(vertex.Position));
                    }
                    surface.Triangles.Add(index);
                }
            }
        }

        /// <summary>A <c>q3_vertex</c>: position, texture uv, lightmap uv, normal, colour bytes.</summary>
        readonly BspVertex ReadVertex(int vertex)
        {
            var v = vertices.Slice(vertex * VertexSize, VertexSize);
            return new BspVertex(
                ToBolt(Float(v, 0), Float(v, 4), Float(v, 8)),
                ToBolt(Float(v, 28), Float(v, 32), Float(v, 36)),
                v[40], v[41], v[42],
                new Vector2(Float(v, 20), Float(v, 24)),
                new Vector2(Float(v, 12), Float(v, 16)));
        }
    }
}

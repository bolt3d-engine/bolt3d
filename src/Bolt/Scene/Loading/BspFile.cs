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
/// <para><b>Patches.</b> A patch face (type 2) is drawn as its control grid refined at level 1 and collides as the
/// grid refined at level 0 (<see cref="BspPatch"/>, <c>patchFace</c>); refinement is done in Quake coordinates, then
/// converted. Its drawn vertices join its face's surface; its collision vertices are its own, appended when the face
/// is first met.</para>
/// <para><b>Lightmaps.</b> Each 128x128 RGB lightmap of the lump (its length over 49152, rounded down) becomes RGBA
/// with alpha 255, each colour byte through <see cref="GammaTable"/> (<c>createLightMaps</c>).</para>
/// <para><b>Coordinates.</b> Quake (x, y, z) is Bolt (-y, z, x) for positions and normals (<c>tf</c>); no scaling;
/// winding as in the file.</para>
/// <para><b>Refused.</b> Where Blitz3D would read outside its buffers (a lump outside the file, an index out of range,
/// a patch whose size is not odd and at least 3 or whose control points run past the vertex lump, a tree that reaches
/// a node twice, no nodes at all), where a kept face uses a vertex whose position or normal is not a finite number or
/// a patch refines to one that is not, and where a hostile file would make the work outgrow it (the leaves list the
/// leaf face lump's entries more than <see cref="MaxLeafFaceSharing"/> times over, or the kept faces describe more
/// than <see cref="MaxGeometryPerFileByte"/> geometry units per byte of the file), the result is null with a problem
/// text; a file that is not a level (unreadable, short, wrong magic or version) is null with no problem, as Blitz3D
/// returns 0 silently.</para>
/// </remarks>
internal static class BspFile
{
    /// <summary>The side of a lightmap in texels.</summary>
    public const int LightmapSize = 128;

    const uint Magic = 0x50534249; // "IBSP" as little-endian bytes
    const int Version = 46;
    const int LumpCount = 17;

    /// <summary>The header: the magic at 0, the version, then the directory of lumps, each an offset and a
    /// length.</summary>
    const int HeaderVersionAt = 4, HeaderLumpsAt = 8, LumpEntrySize = 8, LumpEntryLengthAt = 4;
    const int HeaderSize = HeaderLumpsAt + LumpCount * LumpEntrySize;

    const int TextureSize = 72, TextureNameSize = 64, NodeSize = 36, LeafSize = 48, IndexSize = 4, VertexSize = 44,
        FaceSize = 104;
    const int LightmapBytes = LightmapSize * LightmapSize * 3;

    /// <summary>The size of a float (or int) field; a vector's components follow each other at this step.</summary>
    const int FieldSize = 4;

    /// <summary><c>q3_tex</c> fields: the name at 0 (<see cref="TextureNameSize"/> bytes), the flags, the
    /// contents.</summary>
    const int TextureFlagsAt = TextureNameSize, TextureContentsAt = TextureNameSize + FieldSize;

    /// <summary><c>q3_node</c> fields: the plane at 0, the front child, the back child.</summary>
    const int NodeFrontAt = 4, NodeBackAt = 8;

    /// <summary><c>q3_leaf</c> fields: the cluster, the first leaf face and the number of leaf faces.</summary>
    const int LeafClusterAt = 0, LeafFirstFaceAt = 32, LeafFaceCountAt = 36;

    /// <summary><c>q3_face</c> fields: texture, type, first vertex, first mesh vertex, number of mesh vertices,
    /// lightmap, patch width and height.</summary>
    const int FaceTextureAt = 0, FaceTypeAt = 8, FaceFirstVertexAt = 12, FaceFirstMeshVertexAt = 20,
        FaceMeshVertexCountAt = 24, FaceLightmapAt = 28, FacePatchWidthAt = 96, FacePatchHeightAt = 100;

    /// <summary><c>q3_vertex</c> fields: position, texture uv, lightmap uv, normal (floats) and colour bytes (red,
    /// green, blue, alpha).</summary>
    const int VertexPositionAt = 0, VertexTextureUvAt = 12, VertexLightmapUvAt = 20, VertexNormalAt = 28,
        VertexColourAt = 40;

    /// <summary>The smallest patch side in control points; sides are odd (pairs of spans).</summary>
    const int PatchSideMin = 3;

    /// <summary>Patches are drawn refined once more than they collide (<c>patchFace(..., 1)</c>).</summary>
    const int PatchDrawLevel = 1, PatchCollisionLevel = 0;

    /// <summary>How many times over, at most, the leaves may list the leaf face lump's entries in all. A real level
    /// gives each leaf its own range (about once over); a file far beyond that is refused rather than walked, so the
    /// walk's work is bounded by the file's size.</summary>
    const int MaxLeafFaceSharing = 8;

    /// <summary>How many geometry units (a kept polygon or mesh face's mesh vertices, a kept patch's drawn grid
    /// vertices) a file may describe per byte of its length. Faces may share mesh vertex ranges legitimately, so
    /// the output is bounded against the file's size instead; the units are counted when a face is first met,
    /// before any geometry is built. A real level describes about a quarter of a unit per byte at most (each mesh
    /// vertex costs 4 bytes, each vertex 44), so one unit per byte leaves it room while a hostile file of 1 MB
    /// builds no more than about a million units.</summary>
    const int MaxGeometryPerFileByte = 1;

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
        if (data.Length < HeaderLumpsAt || BinaryPrimitives.ReadUInt32LittleEndian(data) != Magic
            || Int(data, HeaderVersionAt) != Version)
            return null;
        if (data.Length < HeaderSize)
        {
            problem = "the header is cut short";
            return null;
        }

        var reader = new Reader(data.Length);
        foreach (var lump in LumpsRead)
        {
            var at = HeaderLumpsAt + (int)lump * LumpEntrySize;
            int offset = Int(data, at), length = Int(data, at + LumpEntryLengthAt);
            if (offset == 0 || length == 0)
                continue; // absent, as Blitz3D reads it
            if (offset < 0 || length < 0 || (long)offset + length > data.Length)
            {
                problem = $"lump {(int)lump} lies outside the file";
                return null;
            }
            reader.Set(lump, data.Slice(offset, length));
        }
        problem = reader.Read(gamma);
        return problem == null ? reader.Result : null;
    }

    /// <summary>Blitz3D's lightmap colour table for <c>LoadBSP</c>'s gamma: entry k is
    /// <c>(k / 255) ^ (1 - gamma) * 255</c>, truncated, clamped to 0..255 (infinity is 255, NaN is 0); an exponent of
    /// exactly 1 gives k itself, so float rounding cannot turn 200 into 199.</summary>
    public static byte[] GammaTable(float gamma)
    {
        var table = new byte[256];
        var exponent = 1 - gamma;
        for (var k = 0; k < table.Length; k++)
        {
            if (exponent == 1)
            {
                table[k] = (byte)k;
                continue;
            }
            var v = MathF.Pow(k / 255f, exponent) * 255f;
            table[k] = float.IsNaN(v) ? (byte)0 : (byte)Math.Clamp(v, 0f, 255f);
        }
        return table;
    }

    static int Int(ReadOnlySpan<byte> data, int at) => BinaryPrimitives.ReadInt32LittleEndian(data[at..]);

    static float Float(ReadOnlySpan<byte> data, int at) => BinaryPrimitives.ReadSingleLittleEndian(data[at..]);

    /// <summary>Two floats one after the other.</summary>
    static Vector2 Vector2At(ReadOnlySpan<byte> data, int at) => new(Float(data, at), Float(data, at + FieldSize));

    /// <summary>Three floats one after the other.</summary>
    static Vector3 Vector3At(ReadOnlySpan<byte> data, int at) =>
        new(Float(data, at), Float(data, at + FieldSize), Float(data, at + 2 * FieldSize));

    /// <summary>Quake (x, y, z) to Bolt (-y, z, x): q3bsprep.cpp's <c>tf</c>.</summary>
    static Vector3 ToBolt(float x, float y, float z) => new(-y, z, x);

    static Vector3 ToBolt(Vector3 quake) => ToBolt(quake.X, quake.Y, quake.Z);

    /// <summary>A vertex's position and normal from Quake to Bolt coordinates.</summary>
    static BspVertex ToBolt(in BspVertex quake) =>
        quake with { Position = ToBolt(quake.Position), Normal = ToBolt(quake.Normal) };

    /// <summary>Whether a vertex's position and normal are finite, so they can enter the boxes.</summary>
    static bool IsFinite(in BspVertex v) =>
        float.IsFinite(v.Position.X) && float.IsFinite(v.Position.Y) && float.IsFinite(v.Position.Z)
        && float.IsFinite(v.Normal.X) && float.IsFinite(v.Normal.Y) && float.IsFinite(v.Normal.Z);

    static string NotFinite(long vertex) => $"vertex {vertex} is not a finite number";

    /// <summary>Whether every refined patch point is finite: averaging finite points near the float range's ends can
    /// overflow.</summary>
    static bool AllFinite(ReadOnlySpan<BspVertex> grid)
    {
        foreach (ref readonly var v in grid)
            if (!IsFinite(v))
                return false;
        return true;
    }

    static string PatchOutOfRange(int face) => $"face {face} has a patch that leaves the number range";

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
        ReadOnlySpan<byte> textures, nodes, leaves, leafFaces, vertices, meshVertices, faces, lightmaps;
        FaceState[] state;
        List<int> kept, drawable; // faces in the order first met: kept (solid), and of those the drawable ones
        int[] collisionIndex; // per file vertex: its collision vertex + 1, 0 when not yet used
        long leafFaceMentions; // leaf face entries the walk has gone through, over all leaves
        long geometry; // geometry units of the kept faces: mesh vertices, and drawn patch grid vertices
        readonly long geometryBudget;

        public BspData Result;

        public Reader(int fileLength)
        {
            state = [];
            kept = [];
            drawable = [];
            collisionIndex = [];
            geometryBudget = (long)MaxGeometryPerFileByte * fileLength;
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
                case Lump.Lightmaps: lightmaps = bytes; break;
            }
        }

        readonly int LightmapCount => lightmaps.Length / LightmapBytes;

        readonly int TextureCount => textures.Length / TextureSize;
        readonly int NodeCount => nodes.Length / NodeSize;
        readonly int LeafCount => leaves.Length / LeafSize;
        readonly int LeafFaceCount => leafFaces.Length / IndexSize;
        readonly int VertexCount => vertices.Length / VertexSize;
        readonly int MeshVertexCount => meshVertices.Length / IndexSize;
        readonly int FaceCount => faces.Length / FaceSize;

        public string? Read(float gamma)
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
            if (BuildCollisions() is { } overflow)
                return overflow;
            if (BuildSurfaces() is { } refused)
                return refused;
            ReadLightmaps(gamma);
            return null;
        }

        /// <summary>Each lightmap's RGB texels to RGBA, alpha 255, through the gamma table.</summary>
        readonly void ReadLightmaps(float gamma)
        {
            var table = GammaTable(gamma);
            var result = new byte[LightmapCount][];
            for (var k = 0; k < result.Length; k++)
            {
                var rgb = lightmaps.Slice(k * LightmapBytes, LightmapBytes);
                var rgba = new byte[LightmapSize * LightmapSize * 4];
                for (int from = 0, to = 0; from < rgb.Length; from += 3, to += 4)
                {
                    rgba[to] = table[rgb[from]];
                    rgba[to + 1] = table[rgb[from + 1]];
                    rgba[to + 2] = table[rgb[from + 2]];
                    rgba[to + 3] = byte.MaxValue;
                }
                result[k] = rgba;
            }
            Result.Lightmaps = result;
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
                    stack.Push(Int(node, NodeBackAt));
                    stack.Push(Int(node, NodeFrontAt)); // taken first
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
            int cluster = Int(record, LeafClusterAt), first = Int(record, LeafFirstFaceAt),
                count = Int(record, LeafFaceCountAt);
            if (first < 0 || count < 0 || (long)first + count > LeafFaceCount)
                return $"leaf {leaf} lists faces outside the leaf face lump";
            leafFaceMentions += count;
            if (leafFaceMentions > (long)MaxLeafFaceSharing * LeafFaceCount)
                return "the leaves list more faces than the leaf face lump can hold";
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

        /// <summary>Judges a face (<c>createLeaf</c>), checks its indices and vertices and spends its geometry; a kept
        /// face's collisions are built after the walk.</summary>
        string? FirstMention(int face)
        {
            var record = faces.Slice(face * FaceSize, FaceSize);
            var type = (FaceType)Int(record, FaceTypeAt);
            var meshCount = Int(record, FaceMeshVertexCountAt);
            if (type is FaceType.Polygon or FaceType.Mesh)
            {
                if (meshCount == 0 || meshCount % 3 != 0)
                    return null;
            }
            else if (type != FaceType.Patch)
            {
                return null; // billboards and unknown types
            }

            var draw = true;
            var texture = Int(record, FaceTextureAt);
            if (texture >= 0)
            {
                if (texture >= TextureCount)
                    return $"face {face} has texture {texture} out of range";
                var tex = textures.Slice(texture * TextureSize, TextureSize);
                if ((Int(tex, TextureContentsAt) & ContentsSolid) == 0)
                    return null;
                if ((Int(tex, TextureFlagsAt) & FlagsNotDrawn) != 0)
                    draw = false;
            }

            var problem = type == FaceType.Patch ? CheckPatch(face, record) : CheckMesh(face, record);
            if (problem != null)
                return problem;
            kept.Add(face);
            if (draw)
            {
                state[face] |= FaceState.Drawable;
                drawable.Add(face);
            }
            return null;
        }

        /// <summary>Counts <paramref name="units"/> of a kept face's geometry against the budget, before any work or
        /// allocation for them.</summary>
        string? Spend(long units)
        {
            geometry += units;
            return geometry > geometryBudget ? "the faces describe more geometry than a file of this size can hold" : null;
        }

        /// <summary>Checks a polygon or mesh face's indices and vertices, spending its mesh vertices.</summary>
        string? CheckMesh(int face, ReadOnlySpan<byte> record)
        {
            int firstVertex = Int(record, FaceFirstVertexAt), firstMesh = Int(record, FaceFirstMeshVertexAt),
                meshCount = Int(record, FaceMeshVertexCountAt);
            if (firstMesh < 0 || meshCount < 0 || (long)firstMesh + meshCount > MeshVertexCount)
                return $"face {face} uses mesh vertices outside the mesh vertex lump";
            if (Spend(meshCount) is { } problem)
                return problem;
            for (var k = 0; k < meshCount; k++)
            {
                var v = (long)firstVertex + Int(meshVertices, (firstMesh + k) * IndexSize);
                if (v < 0 || v >= VertexCount)
                    return $"face {face} uses vertices outside the vertex lump";
                if (!IsFinite(ReadQuakeVertex((int)v)))
                    return NotFinite(v);
            }
            return null;
        }

        /// <summary>Checks a patch face's size and control points, spending its drawn grid's vertices.</summary>
        string? CheckPatch(int face, ReadOnlySpan<byte> record)
        {
            if (!PatchSize(record, out var width, out var height))
                return $"face {face} has a patch size that is not valid";
            var step = 1 << PatchDrawLevel;
            if (Spend(((long)(width - 1) * step + 1) * ((long)(height - 1) * step + 1)) is { } problem)
                return problem;
            var firstVertex = Int(record, FaceFirstVertexAt);
            for (var k = 0; k < width * height; k++)
                if (!IsFinite(ReadQuakeVertex(firstVertex + k)))
                    return NotFinite(firstVertex + k);
            return null;
        }

        /// <summary>The kept faces' collision triangles, in the order first met; a problem when a patch's refined
        /// grid leaves the number range.</summary>
        string? BuildCollisions()
        {
            foreach (var face in kept)
            {
                var record = faces.Slice(face * FaceSize, FaceSize);
                if ((FaceType)Int(record, FaceTypeAt) == FaceType.Patch)
                {
                    if (PatchCollision(face, record) is { } problem)
                        return problem;
                    continue;
                }
                int firstVertex = Int(record, FaceFirstVertexAt), firstMesh = Int(record, FaceFirstMeshVertexAt),
                    meshCount = Int(record, FaceMeshVertexCountAt);
                for (var k = 0; k < meshCount; k++)
                    Result.CollisionTriangles.Add(
                        CollisionVertex(firstVertex + Int(meshVertices, (firstMesh + k) * IndexSize)));
            }
            return null;
        }

        /// <summary>Adds a checked patch face's grid refined at level 0 to the collisions: its own vertices, after
        /// those already there.</summary>
        string? PatchCollision(int face, ReadOnlySpan<byte> record)
        {
            var control = PatchControl(record, out var width, out var height)!; // checked when first met
            var grid = BspPatch.Refine(control, width, height, PatchCollisionLevel, out width, out height);
            if (!AllFinite(grid))
                return PatchOutOfRange(face);
            var first = Result.CollisionVertices.Count;
            foreach (var v in grid)
                Result.CollisionVertices.Add(BVector.FromNumerics(ToBolt(v.Position)));
            BspPatch.AddTriangles(Result.CollisionTriangles, first, width, height);
            return null;
        }

        /// <summary>A patch face's control points, still in Quake coordinates; null when its size is not odd and at
        /// least <see cref="PatchSideMin"/> on both sides or its points run outside the vertex lump.</summary>
        readonly BspVertex[]? PatchControl(ReadOnlySpan<byte> record, out int width, out int height)
        {
            if (!PatchSize(record, out width, out height))
                return null;
            var firstVertex = Int(record, FaceFirstVertexAt);
            var control = new BspVertex[width * height];
            for (var k = 0; k < control.Length; k++)
                control[k] = ReadQuakeVertex(firstVertex + k);
            return control;
        }

        /// <summary>A patch face's size; false when it is not odd and at least <see cref="PatchSideMin"/> on both
        /// sides or its control points run outside the vertex lump.</summary>
        readonly bool PatchSize(ReadOnlySpan<byte> record, out int width, out int height)
        {
            int firstVertex = Int(record, FaceFirstVertexAt);
            width = Int(record, FacePatchWidthAt);
            height = Int(record, FacePatchHeightAt);
            return width >= PatchSideMin && height >= PatchSideMin && width % 2 != 0 && height % 2 != 0
                && firstVertex >= 0 && firstVertex + (long)width * height <= VertexCount;
        }

        int CollisionVertex(int vertex)
        {
            if (collisionIndex[vertex] == 0)
            {
                var position = Vector3At(vertices, vertex * VertexSize + VertexPositionAt);
                Result.CollisionVertices.Add(BVector.FromNumerics(ToBolt(position)));
                collisionIndex[vertex] = Result.CollisionVertices.Count;
            }
            return collisionIndex[vertex] - 1;
        }

        /// <summary>The drawn faces, in the order first met, into surfaces by (texture, lightmap); a problem when a
        /// drawn patch's refined grid leaves the number range.</summary>
        readonly string? BuildSurfaces()
        {
            var surfaces = new Dictionary<(int texture, int lightmap), BspSurface>();
            var shared = new Dictionary<int, int>();
            foreach (var face in drawable)
            {
                if ((state[face] & FaceState.Visible) == 0)
                    continue;
                var record = faces.Slice(face * FaceSize, FaceSize);
                var texture = Math.Max(Int(record, FaceTextureAt), -1);
                var lightmap = Int(record, FaceLightmapAt);
                if (lightmap < 0 || lightmap >= LightmapCount)
                    lightmap = -1;
                if (!surfaces.TryGetValue((texture, lightmap), out var surface))
                {
                    surface = new BspSurface { Texture = texture, Lightmap = lightmap };
                    surfaces.Add((texture, lightmap), surface);
                    Result.Surfaces.Add(surface);
                }

                if ((FaceType)Int(record, FaceTypeAt) == FaceType.Patch)
                {
                    var control = PatchControl(record, out var width, out var height)!; // checked when first met
                    var grid = BspPatch.Refine(control, width, height, PatchDrawLevel, out width, out height);
                    if (!AllFinite(grid))
                        return PatchOutOfRange(face);
                    var first = surface.Vertices.Count;
                    foreach (var v in grid)
                    {
                        var vertex = ToBolt(v);
                        surface.Vertices.Add(vertex);
                        Result.DrawBox.Update(BVector.FromNumerics(vertex.Position));
                    }
                    BspPatch.AddTriangles(surface.Triangles, first, width, height);
                    continue;
                }

                int firstVertex = Int(record, FaceFirstVertexAt), firstMesh = Int(record, FaceFirstMeshVertexAt),
                    meshCount = Int(record, FaceMeshVertexCountAt);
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
            return null;
        }

        /// <summary>A <c>q3_vertex</c> in Bolt coordinates.</summary>
        readonly BspVertex ReadVertex(int vertex) => ToBolt(ReadQuakeVertex(vertex));

        /// <summary>A <c>q3_vertex</c> as the file has it: position, texture uv, lightmap uv, normal, colour
        /// bytes.</summary>
        readonly BspVertex ReadQuakeVertex(int vertex)
        {
            var v = vertices.Slice(vertex * VertexSize, VertexSize);
            return new BspVertex(
                Vector3At(v, VertexPositionAt),
                Vector3At(v, VertexNormalAt),
                v[VertexColourAt], v[VertexColourAt + 1], v[VertexColourAt + 2],
                Vector2At(v, VertexLightmapUvAt),
                Vector2At(v, VertexTextureUvAt));
        }
    }
}

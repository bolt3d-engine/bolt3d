using System.Buffers.Binary;
using System.Text;
using Bolt.Scene.Geom;

namespace Bolt.Scene.Loading;

/// <summary>
/// Blitz3D's <c>.3ds</c> loader (blitz3d/loader_3ds.cpp), ported chunk by chunk in the same order with the same
/// arithmetic.
/// </summary>
/// <remarks>
/// <para>Chunks: a 2-byte id and a 4-byte length counting the header. Like the C++, a chunk's children are read until
/// the next chunk would start exactly at the parent's end, and the next chunk is looked for at the end the header gave.
/// A list (vertices, mapping coordinates, face-material entries, keys) that does not fit its chunk breaks the file:
/// the C++ reads on into what follows, so every small chunk of a hostile file could add 65,535 vertices or keys. Only the chunks loader_3ds.cpp knows are read: the scene's objects (triangle meshes; lights
/// and cameras make nothing) and materials, and the keyframer's header and object nodes.</para>
/// <para>Meshes (<c>parseTriMesh</c>): one model per triangle mesh, named as its object, under the unnamed root. Its
/// vertices are white, the vertex list's coordinates through the loader matrix; texture coordinates from the mapping
/// list as (u, 1 - v) in both sets; faces as their three corners (the fourth value, the face flags, and the smoothing
/// groups are ignored), each with the brush of the last face-material list naming it, else a default brush. The local
/// matrix chunk (<c>C * M * C^-1</c> with the loader matrix) becomes the model's transform and the vertices are moved
/// by its inverse; then smooth normals (<c>updateNormals</c>).</para>
/// <para>Materials (<c>parseMaterial</c>): the diffuse colour (a float or a byte colour sub-chunk; none: black), and a
/// texture map's file name, loaded with flags 0 (<see cref="ModelReadContext.LoadTexture"/>), which makes the colour
/// white. A face-material list naming no material gives the default (white) brush.</para>
/// <para>Keyframer (<c>parseKeyFramer</c>, <c>parseMeshInfo</c>): the header's length is the animation's length
/// (keys after it are dropped). Each object node is placed under the node whose id is its parent id, or under the
/// root for 65535; when that id has not been seen yet (a node naming itself or a later node) the node is ignored: its
/// mesh stays where it was and its keys are lost. A <c>$$$DUMMY</c> node makes a new empty model named by its
/// instance name; any other node takes the mesh of its name (each mesh once: a second node of the name is ignored),
/// moves the mesh's vertices by minus its pivot, and moves it under its parent keeping its world transform. Keys
/// (without <see cref="LoadHints.Collapse"/>): spline settings skipped by their flags; positions through the loader
/// matrix, scales through its 3x3 part (signs kept), rotations as axis and angle, each key turning the previous key's
/// rotation further (<c>q = q(angle, axis) * q</c>, normalized; an axis of length 0 keeps the previous rotation), the
/// angle negated when the loader matrix mirrors. The animation is attached at the end of the keyframer chunk.</para>
/// <para>Loader matrix (<see cref="World.GetLoaderMatrix"/>, by default Y and Z swapped): when it mirrors, every
/// triangle is reversed.</para>
/// <para>A hierarchy deeper than <see cref="MaxDepth"/> levels gives null (Blitz3D has no limit; entity operations
/// recurse per level). Broken files give null (where loader_3ds.cpp would read past the file, loop for ever or index out of range):
/// a chunk length below 6 or past its parent, a read past the end of the file (an unterminated name included), a
/// face naming a vertex that does not exist, a face-material entry naming a face that does not exist, a mapping list
/// longer than the vertex list; and a list running past its chunk (above), which loader_3ds.cpp reads.</para>
/// <para>Not ported: loader_3ds.cpp keeps the header's length in a static between loads, so a file with a keyframer
/// but no keyframer header gets the previous file's length; here such a file has length 0.</para>
/// </remarks>
internal sealed class Loader3ds : IModelFormat
{
    const ushort ChunkRgbF = 0x0010, ChunkRgbB = 0x0011, ChunkMain = 0x4D4D, ChunkScene = 0x3D3D, ChunkObject = 0x4000,
        ChunkTriMesh = 0x4100, ChunkVertList = 0x4110, ChunkFaceList = 0x4120, ChunkFaceMat = 0x4130, ChunkMapList = 0x4140,
        ChunkTrMatrix = 0x4160, ChunkMaterial = 0xAFFF, ChunkMatName = 0xA000, ChunkAmbient = 0xA010, ChunkDiffuse = 0xA020,
        ChunkSpecular = 0xA030, ChunkTexture = 0xA200, ChunkMapFile = 0xA300, ChunkKeyFramer = 0xB000, ChunkMeshInfo = 0xB002,
        ChunkCurrTime = 0xB009, ChunkKfHdr = 0xB00A, ChunkNodeHdr = 0xB010, ChunkInstance = 0xB011, ChunkPivot = 0xB013,
        ChunkBoundBox = 0xB014, ChunkPosTrack = 0xB020, ChunkRotTrack = 0xB021, ChunkSclTrack = 0xB022, ChunkNodeId = 0xB030;

    const ushort NoId = 65535;

    /// <summary>The deepest hierarchy read (levels below the root), as the <c>.x</c> parser's nesting limit: entity
    /// operations and <see cref="MeshCollapse"/> recurse once per level, so a deeper file is refused (null).</summary>
    public const int MaxDepth = 256;

    public Model? Read(ModelReadContext context)
    {
        var reading = new Reading(context);
        try
        {
            return reading.File();
        }
        catch (BrokenFile)
        {
            return null;
        }
        finally
        {
            reading.FreeBrushes();
        }
    }

    /// <summary>Thrown by the reading's own checks (never escapes <see cref="Read"/>).</summary>
    sealed class BrokenFile : Exception;

    struct Face
    {
        public int V0, V1, V2;
        public Brush Brush;
    }

    /// <summary>One load (loader_3ds.cpp's statics: <c>chunk_end</c>, <c>parent_end</c>, <c>anim_len</c>, the maps...).</summary>
    sealed class Reading
    {
        readonly ModelReadContext _context;
        readonly byte[] _data;
        readonly bool _conv, _flipTris, _collapse, _animOnly;
        readonly BTransform _convTform;
        readonly List<long> _parentEnd = [];
        readonly List<Face> _faces = [];
        readonly Dictionary<string, Brush> _materials = new(StringComparer.Ordinal);
        readonly Dictionary<string, Model> _names = new(StringComparer.Ordinal);
        readonly Dictionary<int, Model> _ids = [];
        readonly Dictionary<Entity, LoadedNodeKeys.Builder> _keys = [];
        readonly Dictionary<Entity, int> _depth = [];   // levels below the root of nodes the keyframer placed
        readonly List<Brush> _brushes = [];
        readonly Brush _defaultBrush = new();
        long _pos, _chunkEnd;
        int _animLen;

        public Reading(ModelReadContext context)
        {
            _context = context;
            _data = context.Data;
            _convTform = context.Conversion;
            // Loader_3DS::load: conv when the transform is not the identity (geom.h operator!=: within epsilon)
            if (!_convTform.EpsilonEquals(new BTransform()))
            {
                _conv = true;
                var m = _convTform.M;
                _flipTris = m.I.Cross(m.J).Dot(m.K) < 0;
            }
            _collapse = (context.Hints & LoadHints.Collapse) != 0;
            _animOnly = (context.Hints & LoadHints.AnimationOnly) != 0;
            _brushes.Add(_defaultBrush);
        }

        public void FreeBrushes()
        {
            foreach (var b in _brushes) b.Free();
            _brushes.Clear();
        }

        // ------------------------------------------------------------ reading (filebuf)

        void Need(int n)
        {
            if (_pos < 0 || _pos + n > _data.Length) throw new BrokenFile();
        }

        ushort U16()
        {
            Need(2);
            var v = BinaryPrimitives.ReadUInt16LittleEndian(_data.AsSpan((int)_pos));
            _pos += 2;
            return v;
        }

        int I32()
        {
            Need(4);
            var v = BinaryPrimitives.ReadInt32LittleEndian(_data.AsSpan((int)_pos));
            _pos += 4;
            return v;
        }

        float F32()
        {
            Need(4);
            var v = BinaryPrimitives.ReadSingleLittleEndian(_data.AsSpan((int)_pos));
            _pos += 4;
            return v;
        }

        BVector Vector() => new(F32(), F32(), F32());

        /// <summary>Breaks the file when <paramref name="bytes"/> more do not fit the current chunk (a leaf list
        /// longer than its chunk: see the class remarks).</summary>
        void NeedInChunk(long bytes)
        {
            if (_pos + bytes > _chunkEnd) throw new BrokenFile();
        }

        /// <summary><c>pubseekoff(n, cur)</c>: may go past the end; the next read then fails.</summary>
        void Skip(int n) => _pos += n;

        /// <summary><c>parseString</c>: bytes up to a zero (the C++ loops for ever when the file ends first).</summary>
        string String()
        {
            if (_pos < 0 || _pos >= _data.Length) throw new BrokenFile();
            var end = Array.IndexOf(_data, (byte)0, (int)_pos);
            if (end < 0) throw new BrokenFile();
            var s = Encoding.Latin1.GetString(_data, (int)_pos, end - (int)_pos);
            _pos = end + 1;
            return s;
        }

        /// <summary><c>nextChunk</c>: 0 at the parent's end, else the next chunk's id with its end remembered. A length
        /// below the header's 6 bytes (the C++ goes back or stands still) or reaching past the parent (the C++ never
        /// meets the parent's end again and reads past the file) breaks the file.</summary>
        ushort NextChunk()
        {
            _pos = _chunkEnd;
            if (_chunkEnd == _parentEnd[^1]) return 0;
            var id = U16();
            var len = I32();
            if (len < 6) throw new BrokenFile();
            _chunkEnd = _pos + len - 6;
            if (_chunkEnd > _parentEnd[^1]) throw new BrokenFile();
            return id;
        }

        void EnterChunk()
        {
            _parentEnd.Add(_chunkEnd);
            _chunkEnd = _pos;
        }

        void LeaveChunk()
        {
            _chunkEnd = _parentEnd[^1];
            _parentEnd.RemoveAt(_parentEnd.Count - 1);
        }

        // ------------------------------------------------------------ chunks

        /// <summary><c>parseFile</c>.</summary>
        public Model? File()
        {
            if (U16() != ChunkMain)
                return null;
            var len = I32();
            _chunkEnd = _pos + len - 6;
            if (_chunkEnd < _pos) throw new BrokenFile();   // the C++ would read its children backwards
            EnterChunk();
            var root = _context.CreateModel();
            while (NextChunk() is var id and not 0)
            {
                switch (id)
                {
                    case ChunkScene:
                        Scene(root);
                        break;
                    case ChunkKeyFramer:
                        KeyFramer(root);
                        break;
                }
            }
            LeaveChunk();
            return root;
        }

        /// <summary><c>parseColor</c>.</summary>
        BVector Color()
        {
            var v = new BVector();
            EnterChunk();
            while (NextChunk() is var id and not 0)
            {
                switch (id)
                {
                    case ChunkRgbF:
                        v = Vector();
                        break;
                    case ChunkRgbB:
                        Need(3);
                        byte r = _data[_pos], g = _data[_pos + 1], b = _data[_pos + 2];
                        _pos += 3;
                        v = new BVector(r / 255.0f, g / 255.0f, b / 255.0f);
                        break;
                }
            }
            LeaveChunk();
            return v;
        }

        /// <summary><c>parseVertList</c>.</summary>
        void VertList(MeshBuilder builder)
        {
            int cnt = U16();
            NeedInChunk(12L * cnt);
            Need(12 * cnt);   // all of them in the file, before any is added
            while (cnt-- > 0)
            {
                var coords = Vector();
                if (_conv) coords = _convTform * coords;
                builder.AddVertex(MeshBuilder.NewVertex(coords));
            }
        }

        /// <summary><c>parseFaceMat</c>.</summary>
        void FaceMat()
        {
            var name = String();
            // materials_map[name]: a name not found makes (and keeps) a default brush
            if (!_materials.TryGetValue(name, out var mat))
            {
                mat = new Brush();
                _brushes.Add(mat);
                _materials[name] = mat;
            }
            int cnt = U16();
            NeedInChunk(2L * cnt);
            while (cnt-- > 0)
            {
                int face = U16();
                if (face >= _faces.Count) throw new BrokenFile();   // faces[face] out of range
                var f = _faces[face];
                f.Brush = mat;
                _faces[face] = f;
            }
        }

        /// <summary><c>parseFaceList</c>.</summary>
        void FaceList()
        {
            int cnt = U16();
            Need(8 * cnt);
            while (cnt-- > 0)
            {
                int v0 = U16(), v1 = U16(), v2 = U16();
                U16();   // face flags
                var face = new Face { V0 = v0, V1 = v1, V2 = v2, Brush = _defaultBrush };
                if (_flipTris) (face.V1, face.V2) = (face.V2, face.V1);
                _faces.Add(face);
            }
            EnterChunk();
            while (NextChunk() is var id and not 0)
            {
                if (id == ChunkFaceMat)
                    FaceMat();
            }
            LeaveChunk();
        }

        /// <summary><c>parseMapList</c>.</summary>
        void MapList(MeshBuilder builder)
        {
            int cnt = U16();
            NeedInChunk(8L * cnt);
            for (var k = 0; k < cnt; ++k)
            {
                float u = F32(), v = F32();
                if (!builder.HasVertex(k)) throw new BrokenFile();   // refVertex( k ) out of range
                ref var vertex = ref builder.Vertex(k);
                vertex.U0 = vertex.U1 = u;
                vertex.V0 = vertex.V1 = 1 - v;
            }
        }

        /// <summary><c>parseTriMesh</c>.</summary>
        void TriMesh(Model mesh)
        {
            EnterChunk();
            var tform = new BTransform();
            _faces.Clear();
            var builder = new MeshBuilder();   // beginMesh
            while (NextChunk() is var id and not 0)
            {
                switch (id)
                {
                    case ChunkVertList:
                        if (!_animOnly) VertList(builder);
                        break;
                    case ChunkMapList:
                        if (!_animOnly) MapList(builder);
                        break;
                    case ChunkFaceList:
                        if (!_animOnly) FaceList();
                        break;
                    case ChunkTrMatrix:
                        Need(48);
                        tform = new BTransform(new BMatrix(Vector(), Vector(), Vector()), Vector());
                        if (_conv) tform = _convTform * tform * _convTform.Inverse();
                        break;
                }
            }
            LeaveChunk();

            SetWorldTform(mesh, tform);

            if (_animOnly)
                return;   // endMesh( 0 )

            var inv = tform.Inverse();
            for (var k = 0; k < builder.VertexCount; ++k)
            {
                ref var v = ref builder.Vertex(k);
                v.Coords = inv * v.Coords;
            }

            foreach (var f in _faces)
                if (!builder.AddTriangle(f.V0, f.V1, f.V2, f.Brush))
                    throw new BrokenFile();   // a corner beyond the vertices
            builder.End(mesh);
            MeshOps.UpdateNormals(mesh);
            _faces.Clear();
        }

        /// <summary>entity.cpp <c>setWorldTform</c> (the model always has a parent here: the root or a node).</summary>
        static void SetWorldTform(Model mesh, BTransform t) => mesh.SetLocalTform(mesh.Parent!.WorldTform.Inverse() * t);

        /// <summary><c>parseObject</c>.</summary>
        void Object(Model root)
        {
            var name = String();
            EnterChunk();
            while (NextChunk() is var id and not 0)
            {
                if (id != ChunkTriMesh) continue;
                var mesh = _context.CreateModel(root);
                mesh.Name = name;
                _names[name] = mesh;
                TriMesh(mesh);
            }
            LeaveChunk();
        }

        /// <summary><c>parseMaterial</c>.</summary>
        void Material()
        {
            var mat = new Brush();
            _brushes.Add(mat);
            string name = "", texName = "";
            EnterChunk();
            while (NextChunk() is var id and not 0)
            {
                switch (id)
                {
                    case ChunkMatName:
                        name = String();
                        break;
                    case ChunkDiffuse:
                        var c = Color();
                        mat.Rgb = new System.Numerics.Vector3(c.X, c.Y, c.Z);
                        break;
                    case ChunkAmbient:
                    case ChunkSpecular:
                        break;
                    case ChunkTexture:
                        EnterChunk();
                        while (NextChunk() is var sub and not 0)
                            if (sub == ChunkMapFile)
                                texName = String();
                        LeaveChunk();
                        break;
                }
            }
            if (texName.Length > 0)
            {
                var texture = _context.LoadTexture(texName);
                mat.SetTexture(texture);
                texture.Free();   // the brush holds it
                mat.Rgb = System.Numerics.Vector3.One;
            }
            if (name.Length > 0)
                _materials[name] = mat;
            LeaveChunk();
        }

        /// <summary><c>parseScene</c>.</summary>
        void Scene(Model root)
        {
            EnterChunk();
            while (NextChunk() is var id and not 0)
            {
                switch (id)
                {
                    case ChunkObject:
                        Object(root);
                        break;
                    case ChunkMaterial:
                        if (!_animOnly) Material();
                        break;
                }
            }
            LeaveChunk();
        }

        /// <summary><c>parseAnimKeys</c>: the track header (flags, 8 bytes, a key count of which the low 2 bytes are
        /// read, 2 more bytes), then each key: frame, flags, the spline settings its flags have, the value.</summary>
        void AnimKeys(LoadedNodeKeys.Builder anim, ushort type)
        {
            U16();   // t_flags
            Skip(8);
            int cnt = U16();
            Skip(2);
            BVector pos, axis, scale;
            var quat = new BQuat();
            for (var k = 0; k < cnt; ++k)
            {
                var time = I32();
                int flags = U16();
                for (var bit = 1; bit <= 16; bit <<= 1)
                    if ((flags & bit) != 0) F32();   // tension, continuity, bias, ease to, ease from
                switch (type)
                {
                    case ChunkPosTrack:
                        pos = Vector();
                        if (_conv) pos = _convTform * pos;
                        if (time <= _animLen) anim.SetPosition(time, pos);
                        break;
                    case ChunkRotTrack:
                        var angle = F32();
                        axis = Vector();
                        if (axis.Length() > BGeom.Epsilon)
                        {
                            if (_flipTris) angle = -angle;
                            if (_conv) axis = _convTform.M * axis;
                            quat = new BQuat(MathF.Cos(angle / 2), axis.Normalized() * MathF.Sin(angle / 2)) * quat;
                            quat.Normalize();
                        }
                        if (time <= _animLen) anim.SetRotation(time, quat);
                        break;
                    case ChunkSclTrack:
                        scale = Vector();
                        if (_conv) scale = _convTform.M * scale;
                        if (time <= _animLen) anim.SetScale(time, scale);
                        break;
                }
                NeedInChunk(0);   // the key just read lies inside the track's chunk
            }
        }

        /// <summary><c>parseMeshInfo</c>: one object node.</summary>
        void MeshInfo(Model root)
        {
            EnterChunk();
            string name = "", inst = "";
            var pivot = new BVector();
            var anim = new LoadedNodeKeys.Builder();
            int id = NoId, parent = NoId;
            while (NextChunk() is var chunk and not 0)
            {
                switch (chunk)
                {
                    case ChunkNodeId:
                        id = U16();
                        break;
                    case ChunkNodeHdr:
                        name = String();
                        U16();   // flags1
                        U16();   // flags2
                        parent = U16();
                        break;
                    case ChunkInstance:
                        inst = String();
                        break;
                    case ChunkPivot:
                        pivot = Vector();
                        if (_conv) pivot = _convTform * pivot;
                        break;
                    case ChunkBoundBox:
                        Vector();
                        Vector();   // its centre is not used
                        break;
                    case ChunkPosTrack:
                    case ChunkRotTrack:
                    case ChunkSclTrack:
                        if (!_collapse) AnimKeys(anim, chunk);
                        break;
                }
            }
            LeaveChunk();

            Model p = root;
            if (parent != NoId)
            {
                if (!_ids.TryGetValue(parent, out var found)) return;
                p = found;
            }
            // A placed mesh or a new dummy has no children from the keyframer, so its depth is its parent's plus one.
            var depth = (p == root ? 0 : _depth[p]) + 1;
            if (depth > MaxDepth) throw new BrokenFile();
            Model mesh;
            if (name == "$$$DUMMY")
            {
                mesh = _context.CreateModel(p);
                mesh.Name = inst;
            }
            else
            {
                if (!_names.Remove(name, out var named)) return;
                mesh = named;
                if (!pivot.EpsilonEquals(new BVector()))
                    MeshOps.Transform(mesh.Mesh, new BTransform(-pivot));
                var t = mesh.WorldTform;
                // A mesh is placed once, and only under a node already placed, so p is never the mesh or below it.
                mesh.AttachTo(p);
                SetWorldTform(mesh, t);
            }

            _depth[mesh] = depth;
            _keys[mesh] = anim;   // setAnimation
            if (id != NoId) _ids[id] = mesh;
        }

        /// <summary><c>parseKeyFramer</c>.</summary>
        void KeyFramer(Model root)
        {
            EnterChunk();
            while (NextChunk() is var id and not 0)
            {
                switch (id)
                {
                    case ChunkCurrTime:
                        U16();
                        break;
                    case ChunkKfHdr:
                        U16();   // revision
                        String();
                        _animLen = U16();
                        break;
                    case ChunkMeshInfo:
                        MeshInfo(root);
                        break;
                }
            }

            if (!_collapse)
            {
                // new Animator( root,anim_len ): every entity's animation taken (and cleared) as the tree is now
                var keys = _keys.Where(k => !k.Key.IsFreed).ToDictionary(k => k.Key, k => k.Value.Build(k.Key));
                LoadedAnimation.Attach(root, LoadedAnimation.Build(root, _animLen, keys));
                _keys.Clear();
            }

            LeaveChunk();
        }
    }
}

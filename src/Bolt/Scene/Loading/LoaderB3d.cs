using System.Buffers.Binary;
using System.Numerics;
using System.Text;
using Bolt.Scene.Geom;

namespace Bolt.Scene.Loading;

/// <summary>
/// Blitz3D's <c>.b3d</c> loader (blitz3d/loader_b3d.cpp), ported chunk by chunk, with meshloader.cpp's bone weights
/// (<c>addBone</c>, the normalisation in <c>endMesh</c>) and meshmodel.cpp <c>createBones</c>.
/// </summary>
/// <remarks>
/// <para><b>Chunks.</b> A four-character tag and a little-endian size; the file is one <c>BB3D</c> chunk (version 1
/// or lower) holding <c>TEXS</c>, <c>BRUS</c> and <c>NODE</c> chunks, in any order and number; unknown chunks are
/// skipped. The loader matrix is not used (loader_b3d.cpp ignores it), nor are the hints: the tree is the same for
/// <see cref="ModelLoader.Load"/> (which collapses it) as for <see cref="ModelLoader.LoadAnimated"/>, but only the
/// latter gets the animation and skin data. One thing is left out for <see cref="LoadHints.AnimationOnly"/>
/// (<see cref="Entity.LoadAnimSeq"/>, which takes the keys and frees the tree): the texture files are not looked for
/// or decoded; the <c>TEXS</c> chunk is still read and checked, each texture standing in without frames.</para>
/// <para><b>TEXS</b>: per texture the file name, flags, blend, position, scale and rotation: loaded through
/// <see cref="ModelReadContext.LoadTexture"/> with <c>flags &amp; 0xffff</c>; flag 0x10000 selects coordinate set 1;
/// the blend as given. Position, scale and rotation are Blitz3D's inner values (as <c>PositionTexture u,v</c> stores
/// <c>-u,-v</c>, <c>ScaleTexture</c> <c>1/u,1/v</c>, <c>RotateTexture</c> <c>-angle</c> in radians), so they are
/// turned back into the values a program gives those commands, which is what <see cref="WorldTexture"/> keeps.</para>
/// <para><b>BRUS</b>: a texture count n (0..8), then per brush a name (ignored), colour, alpha, shininess, blend, effects
/// and n texture ids (-1 or any negative: none).</para>
/// <para><b>NODE</b>: name, position, scale, rotation as a quaternion w, x, y, z (normalized when set, as
/// <c>setLocalRotation</c>), then chunks. The node's entity: a model for a <c>MESH</c> chunk, a pivot for a
/// <c>BONE</c> chunk (the later of the two if both), otherwise a model with no surfaces (also made when a child node
/// comes first). <c>MESH</c>: the master brush (-1 none; it becomes the entity brush), then <c>VRTS</c> (flags: 1
/// normals, 2 colours; texture-coordinate set count and size; vertices; colours clamped to 0..1 and stored as
/// <c>int(c*255)</c>; without normals the mesh's normals are computed) and <c>TRIS</c> (a brush id, any negative being
/// a default brush, then triangles), surfaces made by <see cref="MeshBuilder"/>. <c>BONE</c>: vertex and weight pairs
/// on the mesh being built (the innermost enclosing one). <c>KEYS</c>: flags (1 position, 2 scale, 4 rotation), then
/// per key a frame and the values. <c>ANIM</c>: flags, the length in frames, fps (ignored).</para>
/// <para><b>When a node ends</b> (after its children): its name, transform and keys are set; a mesh is finished; if
/// bones were read since the last skinned mesh ended, the mesh gets an animation over itself and those bones in
/// order (<see cref="LoadedAnimation"/>) and a <see cref="LoadedSkin"/>; otherwise a node with a non-zero ANIM length
/// gets an animation over its subtree. An animation takes its entities' keys, so an enclosing one finds them empty.
/// Then the entity is attached to its parent node's entity. The file's model is its (last) top-level node, which
/// must be a model; other top-level nodes, which Blitz3D leaves as unreachable entities, are freed.</para>
/// <para><b>Broken files</b> give null with nothing left, wherever loader_b3d.cpp would read or write out of bounds,
/// read past the end of the file, crash or never end: a chunk whose size is negative or runs past its parent or the
/// file; data that runs past the end of its chunk (Blitz3D would then read the following data as more of the chunk,
/// to the end of the file); a string without its zero byte; more than 8 or fewer than 0 texture slots; a texture,
/// brush or vertex id beyond its list (or a master brush below -1); a texture coordinate size above 4 or below 0;
/// bone weights with no mesh being built; a root that is a bone. One leniency is measured: a <c>BB3D</c> chunk claiming
/// more than the file holds loads (real Blitz3D reads chunks until fewer than 8 bytes are left). Nodes nested deeper
/// than <see cref="MaxDepth"/> are refused: Blitz3D recurses and has some stack limit (it still loads 1024 levels:
/// confirmed on Blitz3D 1.98), and Bolt's entity tree operations recurse several calls per level
/// (<see cref="Entity.Free"/> the most), so the limit is the other formats' 256.</para>
/// </remarks>
internal sealed class LoaderB3d : IModelFormat
{
    /// <summary>The deepest nesting of nodes read, as <see cref="Loader3ds.MaxDepth"/> and the <c>.x</c> parser's
    /// limit (real Blitz3D loads deeper files: see the class remarks).</summary>
    public const int MaxDepth = 256;

    static int Tag(string s) => s[0] << 24 | s[1] << 16 | s[2] << 8 | s[3];

    static readonly int Bb3d = Tag("BB3D"), Texs = Tag("TEXS"), Brus = Tag("BRUS"), Node = Tag("NODE"), MeshTag = Tag("MESH"),
        Vrts = Tag("VRTS"), Tris = Tag("TRIS"), BoneTag = Tag("BONE"), Keys = Tag("KEYS"), Anim = Tag("ANIM");

    public Model? Read(ModelReadContext context) => new Reading(context).File();

    /// <summary>Where loader_b3d.cpp would go wrong (see remarks).</summary>
    sealed class BrokenFile : Exception
    {
    }

    static BrokenFile Broken() => new();

    /// <summary>meshloader.cpp <c>MLMesh</c>: a mesh being built, with its vertices' bones beside the builder's
    /// vertices (four numbers and four weights each) and its triangles kept until <c>endMesh</c>.</summary>
    sealed class PendingMesh
    {
        public readonly MeshBuilder Builder = new();
        public readonly List<byte> BoneIds = [];
        public readonly List<float> Weights = [];
        public readonly List<(int A, int B, int C, Brush Brush)> Triangles = [];

        public void AddVertex(in Surface.Vertex v)
        {
            Builder.AddVertex(v);
            for (var k = 0; k < 4; k++)
            {
                BoneIds.Add(LoadedVertexBones.None);
                Weights.Add(0);
            }
        }
    }

    /// <summary>One load (loader_b3d.cpp's statics and meshloader.cpp's mesh stack).</summary>
    sealed class Reading(ModelReadContext context)
    {
        readonly byte[] _data = context.Data;
        readonly World _world = context.World;
        readonly bool _collapse = (context.Hints & LoadHints.Collapse) != 0;
        readonly bool _animOnly = (context.Hints & LoadHints.AnimationOnly) != 0;
        int _pos;
        readonly List<long> _ends = [];
        readonly List<WorldTexture> _textures = [];
        readonly List<Brush> _brushes = [];
        readonly Brush _defaultBrush = new();
        readonly List<Entity> _bones = [];
        PendingMesh? _current;
        readonly Stack<PendingMesh?> _meshStack = new();
        readonly List<Entity> _created = [];
        readonly Dictionary<Entity, LoadedNodeKeys.Builder> _keys = [];   // each object's getAnimation()

        /// <summary><c>Loader_B3D::load</c>.</summary>
        public Model? File()
        {
            Model? result = null;
            try
            {
                result = Body();
                if (result is not null)
                {
                    foreach (var e in _created)
                        if (!e.IsFreed && e != result && e.Parent is null)
                            e.Free();
                }
            }
            catch (BrokenFile)
            {
                result = null;
            }
            finally
            {
                if (result is null)
                    foreach (var e in _created)
                        if (!e.IsFreed)
                            e.Free();
                foreach (var b in _brushes) b.Free();
                _defaultBrush.Free();
                foreach (var t in _textures) t.Free();   // the brushes and surfaces hold what they use
            }
            return result;
        }

        Model? Body()
        {
            if (_data.Length < 8 || BinaryPrimitives.ReadInt32BigEndian(_data) != Bb3d)
                return null;
            var size = BinaryPrimitives.ReadInt32LittleEndian(_data.AsSpan(4));
            _pos = 8;
            if (size < 0)
                return null;
            _ends.Add(_pos + (long)size);   // may run past the file: see remarks
            if (ReadInt() > 1)
                return null;
            Entity? obj = null;
            while (More())
            {
                if (_pos + 8 > _data.Length)
                    break;   // readChunk fails at the end of the file; real Blitz3D then ends the load normally
                var tag = ReadChunk();
                if (tag == Texs) ReadTextures();
                else if (tag == Brus) ReadBrushes();
                else if (tag == Node) obj = ReadObject(null, 1);
                ExitChunk();
            }
            // obj->getModel()->getMeshModel(): a bone (pivot) at the root has no model, and Blitz3D crashes
            return obj as Model;
        }

        // ------------------------------------------------------------ chunks and values

        int ReadChunk()
        {
            if (_pos + 8 > _data.Length) throw Broken();
            var tag = BinaryPrimitives.ReadInt32BigEndian(_data.AsSpan(_pos));
            var size = BinaryPrimitives.ReadInt32LittleEndian(_data.AsSpan(_pos + 4));
            _pos += 8;
            var end = _pos + (long)size;
            if (size < 0 || end > _ends[^1] || end > _data.Length) throw Broken();
            _ends.Add(end);
            return tag;
        }

        void ExitChunk()
        {
            _pos = (int)Math.Min(_ends[^1], int.MaxValue);
            _ends.RemoveAt(_ends.Count - 1);
        }

        long ChunkSize() => _ends[^1] - _pos;

        /// <summary><c>while( chunkSize() )</c>: true while data is left; data read past the chunk's end fails.</summary>
        bool More()
        {
            var left = ChunkSize();
            if (left < 0) throw Broken();
            return left > 0;
        }

        int ReadInt()
        {
            if (_pos > _data.Length - 4) throw Broken();
            var v = BinaryPrimitives.ReadInt32LittleEndian(_data.AsSpan(_pos));
            _pos += 4;
            return v;
        }

        float ReadFloat()
        {
            if (_pos > _data.Length - 4) throw Broken();
            var v = BinaryPrimitives.ReadSingleLittleEndian(_data.AsSpan(_pos));
            _pos += 4;
            return v;
        }

        BVector ReadVector() => new(ReadFloat(), ReadFloat(), ReadFloat());

        string ReadString()
        {
            var zero = Array.IndexOf(_data, (byte)0, _pos);
            if (zero < 0) throw Broken();   // fread at the end of the file leaves the char as it was: endless
            var s = Encoding.Latin1.GetString(_data, _pos, zero - _pos);
            _pos = zero + 1;
            return s;
        }

        /// <summary><c>readColor</c>: each channel clamped to 0..1 (NaN passes), then
        /// <c>(int(a*255)&lt;&lt;24)|(int(r*255)&lt;&lt;16)|(int(g*255)&lt;&lt;8)|int(b*255)</c>.</summary>
        uint ReadColor()
        {
            static float Clamp(float c) => c < 0 ? 0 : c > 1 ? 1 : c;
            float r = Clamp(ReadFloat()), g = Clamp(ReadFloat()), b = Clamp(ReadFloat()), a = Clamp(ReadFloat());
            return unchecked((uint)(Channel(a) << 24 | Channel(r) << 16 | Channel(g) << 8 | Channel(b)));
        }

        /// <summary><c>int(c*255)</c> as the x87 forms it: the exact product, truncated; NaN gives the integer
        /// indefinite 0x80000000.</summary>
        static int Channel(float c)
        {
            var v = c * 255.0;
            return v is > -2147483649.0 and < 2147483648.0 ? (int)v : int.MinValue;
        }

        // ------------------------------------------------------------ TEXS, BRUS

        void ReadTextures()
        {
            while (More())
            {
                var name = ReadString();
                var flags = ReadInt();
                var blend = ReadInt();
                float px = ReadFloat(), py = ReadFloat(), sx = ReadFloat(), sy = ReadFloat(), rot = ReadFloat();
                var tex = _animOnly
                    ? context.UnloadedTexture(name, (TextureFlags)(flags & 0xffff))
                    : context.LoadTexture(name, (TextureFlags)(flags & 0xffff));
                _textures.Add(tex);
                tex.Blend = (LayerBlend)blend;
                if ((flags & 0x10000) != 0) tex.CoordSet = 1;   // setFlags( TEX_COORDS2 )
                // inner values back to the command values (see remarks)
                if (px != 0 || py != 0) tex.Position = new Vector2(-px, -py);
                if (sx != 1 || sy != 1) tex.Scale = new Vector2(1 / sx, 1 / sy);
                if (rot != 0) tex.RotationDegrees = -rot * BGeom.RadToDeg;
            }
        }

        void ReadBrushes()
        {
            var count = ReadInt();
            // readIntArray( tex_id, n_texs ) into int tex_id[8]: more would write past it, a negative count reads
            // a huge size
            if (count is < 0 or > 8) throw Broken();
            Span<int> ids = [-1, -1, -1, -1, -1, -1, -1, -1];
            while (More())
            {
                ReadString();
                float r = ReadFloat(), g = ReadFloat(), b = ReadFloat(), a = ReadFloat();
                var shininess = ReadFloat();
                var blend = ReadInt();
                var fx = ReadInt();
                for (var k = 0; k < count; k++) ids[k] = ReadInt();
                var brush = new Brush();
                _brushes.Add(brush);
                brush.Rgb = new Vector3(r, g, b);
                brush.Alpha = a;
                brush.Shininess = shininess;
                brush.Blend = (MaterialBlend)blend;
                brush.Effects = (MaterialEffects)fx;
                for (var k = 0; k < 8; k++)
                {
                    if (ids[k] < 0) continue;
                    if (ids[k] >= _textures.Count) throw Broken();
                    brush.SetTexture(_textures[ids[k]], 0, k);
                }
            }
        }

        // ------------------------------------------------------------ MESH, VRTS, TRIS, BONE, KEYS

        int ReadVertices(PendingMesh mesh)
        {
            var flags = ReadInt();
            var sets = ReadInt();
            var size = ReadInt();
            if (sets > 0 && (size < 0 || size > 4))
                throw Broken();   // readFloatArray( tc, tc_size ) into float tc[4]
            var setBytes = sets > 0 ? (long)sets * size * 4 : 0;
            Span<float> tc = stackalloc float[4];
            tc.Clear();
            // loader_b3d.cpp reuses one vertex: what a vertex does not set is the previous one's
            var t = new Surface.Vertex { Argb = 0xffffffff };
            while (More())
            {
                if (setBytes > ChunkSize()) throw Broken();
                t.Coords = ReadVector();
                if ((flags & 1) != 0) t.Normal = ReadVector();
                if ((flags & 2) != 0) t.Argb = ReadColor();
                if (size == 0)
                {
                    // nothing is read per set: only the copies of tc into the first two sets
                    for (var k = 0; k < Math.Min(sets, 2); k++) CopyCoords(ref t, k, tc);
                }
                else
                {
                    for (var k = 0; k < sets; k++)
                    {
                        for (var i = 0; i < size; i++) tc[i] = ReadFloat();
                        if (k < 2) CopyCoords(ref t, k, tc);
                    }
                }
                mesh.AddVertex(t);
            }
            return flags;
        }

        static void CopyCoords(ref Surface.Vertex t, int set, ReadOnlySpan<float> tc)
        {
            if (set == 0) { t.U0 = tc[0]; t.V0 = tc[1]; }
            else { t.U1 = tc[0]; t.V1 = tc[1]; }
        }

        Brush BrushOf(int id) => id < 0 ? _defaultBrush : id < _brushes.Count ? _brushes[id] : throw Broken();

        void ReadTriangles(PendingMesh mesh)
        {
            var brush = BrushOf(ReadInt());
            while (More())
                mesh.Triangles.Add((ReadInt(), ReadInt(), ReadInt(), brush));
        }

        int ReadMesh(PendingMesh mesh)
        {
            var flags = 0;
            while (More())
            {
                var tag = ReadChunk();
                if (tag == Vrts) flags = ReadVertices(mesh);
                else if (tag == Tris) ReadTriangles(mesh);
                ExitChunk();
            }
            return flags;
        }

        Pivot ReadBone()
        {
            var bone = _world.CreatePivot();
            _created.Add(bone);
            _bones.Add(bone);
            while (More())
            {
                var vertex = ReadInt();
                var weight = ReadFloat();
                AddBone(vertex, weight, _bones.Count);
            }
            return bone;
        }

        /// <summary>meshloader.cpp <c>addBone</c>: kept largest weight first, at most four.</summary>
        void AddBone(int vertex, float weight, int bone)
        {
            // ml_mesh->verts[n]: no mesh being built, or a vertex it does not have, is out of bounds
            if (_current is not { } mesh || vertex < 0 || vertex >= mesh.Builder.VertexCount) throw Broken();
            var at = vertex * 4;
            var ids = System.Runtime.InteropServices.CollectionsMarshal.AsSpan(mesh.BoneIds).Slice(at, 4);
            var weights = System.Runtime.InteropServices.CollectionsMarshal.AsSpan(mesh.Weights).Slice(at, 4);
            int i;
            for (i = 0; i < 4; ++i)
                if (ids[i] == LoadedVertexBones.None || weight > weights[i]) break;
            if (i == 4) return;
            for (var k = 3; k > i; --k)
            {
                ids[k] = ids[k - 1];
                weights[k] = weights[k - 1];
            }
            ids[i] = unchecked((byte)bone);   // unsigned char
            weights[i] = weight;
        }

        void ReadKeys(LoadedNodeKeys.Builder keys)
        {
            var flags = ReadInt();
            while (More())
            {
                var frame = ReadInt();
                if ((flags & 1) != 0) keys.SetPosition(frame, ReadVector());
                if ((flags & 2) != 0) keys.SetScale(frame, ReadVector());
                if ((flags & 4) != 0)
                {
                    var w = ReadFloat();
                    keys.SetRotation(frame, new BQuat(w, ReadVector()));
                }
            }
        }

        // ------------------------------------------------------------ meshes being built (meshloader.cpp)

        void BeginMesh()
        {
            _meshStack.Push(_current);
            _current = new PendingMesh();
        }

        /// <summary><c>endMesh</c>: the weights normalised, the triangles and vertices into the model's surfaces;
        /// returns the per-surface bones of what was placed.</summary>
        LoadedVertexBones[][] EndMesh(Model model)
        {
            var mesh = _current ?? throw Broken();
            var ids = mesh.BoneIds;
            var weights = mesh.Weights;
            for (var k = 0; k < mesh.Builder.VertexCount; k++)
            {
                var at = k * 4;
                if (ids[at] == LoadedVertexBones.None) continue;
                float t = 0;
                for (var j = 0; j < 4; ++j)
                {
                    if (ids[at + j] == LoadedVertexBones.None) break;
                    t += weights[at + j];
                }
                t = 1.0f / t;
                for (var j = 0; j < 4; ++j) weights[at + j] *= t;
            }
            foreach (var (a, b, c, brush) in mesh.Triangles)
                if (!mesh.Builder.AddTriangle(a, b, c, brush))
                    throw Broken();   // verts[n] beyond the vertices
            var placed = new List<(Surface Surface, int Source)>();
            mesh.Builder.End(model, placed);
            var surfaces = model.Surfaces;
            var result = new LoadedVertexBones[surfaces.Count][];
            var index = new Dictionary<Surface, int>();
            for (var s = 0; s < surfaces.Count; s++)
            {
                result[s] = new LoadedVertexBones[surfaces[s].VertexCount];
                Array.Fill(result[s], LoadedVertexBones.Empty);
                index.Add(surfaces[s], s);
            }
            var next = new int[surfaces.Count];
            foreach (var (surface, source) in placed)
            {
                var s = index[surface];
                var at = source * 4;
                result[s][next[s]++] = new LoadedVertexBones(ids[at], ids[at + 1], ids[at + 2], ids[at + 3],
                    weights[at], weights[at + 1], weights[at + 2], weights[at + 3]);
            }
            _current = _meshStack.Pop();
            return result;
        }

        // ------------------------------------------------------------ NODE

        Model NewModel()
        {
            var m = _world.CreateModel();
            _created.Add(m);
            return m;
        }

        /// <summary>The keys of <paramref name="e"/>, taken (animator.cpp <c>addSeq</c> clears them).</summary>
        LoadedNodeKeys TakeKeys(Entity e) =>
            _keys.Remove(e, out var b) ? b.Build(e) : new LoadedNodeKeys(e);

        Entity ReadObject(Entity? parent, int depth)
        {
            if (depth > MaxDepth) throw Broken();
            Entity? obj = null;
            var name = ReadString();
            var pos = ReadVector();
            var scale = ReadVector();
            var w = ReadFloat();
            var rot = new BQuat(w, ReadVector());

            var keys = new LoadedNodeKeys.Builder();
            var animLength = 0;
            Model? mesh = null;
            int meshFlags = 0, meshBrush = 0;

            while (More())
            {
                var tag = ReadChunk();
                if (tag == MeshTag)
                {
                    BeginMesh();
                    obj = mesh = NewModel();
                    meshBrush = ReadInt();
                    meshFlags = ReadMesh(_current!);
                }
                else if (tag == BoneTag)
                {
                    obj = ReadBone();
                }
                else if (tag == Keys)
                {
                    ReadKeys(keys);
                }
                else if (tag == Anim)
                {
                    ReadInt();
                    animLength = ReadInt();
                    ReadFloat();
                }
                else if (tag == Node)
                {
                    obj ??= NewModel();
                    ReadObject(obj, depth + 1);
                }
                ExitChunk();
            }

            obj ??= NewModel();
            obj.Name = name;
            obj.SetPosition(pos.X, pos.Y, pos.Z);
            obj.SetScale(scale.X, scale.Y, scale.Z);
            obj.SetLocalRotation(rot);
            _keys[obj] = keys;   // setAnimation

            LoadedVertexBones[][]? skin = null;
            if (mesh is not null)
            {
                skin = EndMesh(mesh);
                if ((meshFlags & 1) == 0) MeshOps.UpdateNormals(mesh);
                if (meshBrush != -1)
                {
                    if (meshBrush < 0 || meshBrush >= _brushes.Count) throw Broken();
                    mesh.Paint(_brushes[meshBrush]);
                }
            }

            if (mesh is not null && _bones.Count > 0)
            {
                // bones.insert( bones.begin(), mesh ); Animator( bones, anim_len ); createBones()
                var objects = new List<Entity>(_bones.Count + 1) { mesh };
                objects.AddRange(_bones);
                var nodes = objects.Select(TakeKeys).ToList();
                if (!_collapse)
                {
                    LoadedAnimation.Attach(mesh, new LoadedAnimation(animLength, nodes));
                    var inverseBind = objects.Select(o => o.WorldTform.Inverse()).ToList();
                    LoadedSkin.Attach(mesh, new LoadedSkin(objects, inverseBind, skin!));
                }
                _bones.Clear();
            }
            else if (animLength != 0)
            {
                // Animator( obj, anim_len ): obj's subtree in addObjs order
                var nodes = new List<LoadedNodeKeys>();
                var stack = new Stack<Entity>();
                stack.Push(obj);
                while (stack.Count > 0)
                {
                    var e = stack.Pop();
                    nodes.Add(TakeKeys(e));
                    var children = e.Children;
                    for (var i = children.Count - 1; i >= 0; i--) stack.Push(children[i]);
                }
                if (!_collapse) LoadedAnimation.Attach(obj, new LoadedAnimation(animLength, nodes));
            }

            if (parent is not null) obj.Parent = parent;   // setParent keeps the local transform
            return obj;
        }
    }
}

using Bolt.Scene.Geom;

namespace Bolt.Scene.Loading;

/// <summary>
/// Blitz3D's <c>.x</c> loader (blitz3d/loader_x.cpp) over our parser (<see cref="XFile"/>): objects are recognised by
/// their template's GUID as loader_x.cpp compared them, members read by name.
/// </summary>
/// <remarks>
/// <para>Tree: an unnamed root model gets the top-level meshes; every Frame becomes a model under its parent frame
/// (or the root), named as the frame, with its FrameTransformMatrix as local transform (decomposed into position,
/// scale and rotation, as entity.cpp <c>setLocalTform</c>) and its meshes. A frame name of 80 characters or more
/// fails DirectX's <c>GetName</c> into loader_x.cpp's 80-byte buffer: the frame is kept unnamed and empty (confirmed
/// on Blitz3D 1.98). References inside frames (<c>{ name }</c>) are not data objects and are skipped, as are objects
/// of unknown templates.</para>
/// <para>Meshes (<c>parseMesh</c>): vertices white; faces of three or more corners as fans (a face of fewer is
/// skipped); a MeshMaterialList gives each face (for as many as it lists; the others keep material 0) an index into
/// the materials of all the mesh's lists, inline or by reference; without any material a default brush. Texture
/// coordinates, vertex colours and normals are used only when their count equals the vertex count; normals
/// normalized after the loader matrix's cofactor; colours as <c>0xff000000 | int(r*255) &lt;&lt; 16 | ...</c>
/// (alpha ignored). Without normals the frame's whole mesh gets smooth normals (Blitz3D's <c>updateNormals</c> on the
/// model, so a second mesh without normals recomputes the first's, and the normals given by any mesh before it).
/// loader_x.cpp does that after every mesh without normals; here it is done once per model, after its last such
/// mesh, which gives the same normals without the work growing with the square of the number of meshes.</para>
/// <para>Materials (<c>parseMaterial</c>): the face colour as the brush colour, its alpha when not 0; a
/// TextureFilename loads that texture with flags 0 (see <see cref="ModelReadContext.LoadTexture"/>) into layer 0 and
/// makes the colour white. Power, specular and emissive colours are ignored.</para>
/// <para>Animation (<c>parseAnimSet</c>, not for <see cref="LoadHints.Collapse"/>): top-level AnimationSets only;
/// in each Animation, the frame is named by a reference resolving to a Frame (DirectX resolved a name to the first
/// object of that name in the file, whatever its template: a Material named like the frame and written first leaves
/// it unanimated, confirmed on Blitz3D 1.98), found by name among the frames read (the last frame of a name);
/// AnimationKeys after it give rotation (type 0, four values w x y z), scale (type 1, three, made positive) and
/// position (type 2, three) keys; a key of another size or type is skipped, but every key's frame counts towards the
/// length.</para>
/// <para>Loader matrix (<see cref="World.GetLoaderMatrix"/>): when not the identity, vertices and positions go
/// through it, frame matrices become <c>C * M * C^-1</c>, scale keys go through its 3x3 part, rotation keys are
/// turned into the converted axis; a matrix that mirrors (negative determinant) also reverses every triangle.</para>
/// <para>Broken data fails the load (null): a face naming a vertex that does not exist, a material index beyond the
/// materials, a material list with more indexes than faces, a vertex colour for a vertex that does not exist
/// (where loader_x.cpp would read or write out of bounds).</para>
/// </remarks>
internal sealed class XLoader : IModelFormat
{
    static readonly Guid FrameGuid = XTemplate.BuiltIn["Frame"].Guid;
    static readonly Guid FrameTransformMatrixGuid = XTemplate.BuiltIn["FrameTransformMatrix"].Guid;
    static readonly Guid MeshGuid = XTemplate.BuiltIn["Mesh"].Guid;
    static readonly Guid MeshMaterialListGuid = XTemplate.BuiltIn["MeshMaterialList"].Guid;
    static readonly Guid MeshTextureCoordsGuid = XTemplate.BuiltIn["MeshTextureCoords"].Guid;
    static readonly Guid MeshVertexColorsGuid = XTemplate.BuiltIn["MeshVertexColors"].Guid;
    static readonly Guid MeshNormalsGuid = XTemplate.BuiltIn["MeshNormals"].Guid;
    static readonly Guid MaterialGuid = XTemplate.BuiltIn["Material"].Guid;
    static readonly Guid TextureFilenameGuid = XTemplate.BuiltIn["TextureFilename"].Guid;
    static readonly Guid AnimationSetGuid = XTemplate.BuiltIn["AnimationSet"].Guid;
    static readonly Guid AnimationGuid = XTemplate.BuiltIn["Animation"].Guid;
    static readonly Guid AnimationKeyGuid = XTemplate.BuiltIn["AnimationKey"].Guid;

    /// <summary>DirectX's <c>GetName</c> into an 80-byte buffer: names of 80 characters or more fail.</summary>
    const int NameBuffer = 80;

    public Model? Read(ModelReadContext context) =>
        XFile.Parse(context.Data, out _) is { } file ? new Reading(context).File(file) : null;

    /// <summary>One load (loader_x.cpp's statics: <c>frames_map</c>, <c>anim_len</c>, <c>conv</c>...).</summary>
    sealed class Reading
    {
        readonly ModelReadContext _context;
        readonly bool _conv, _flipTris, _collapse, _animOnly;
        readonly BTransform _convTform;
        readonly Dictionary<string, Model> _frames = new(StringComparer.Ordinal);
        readonly Dictionary<Entity, LoadedNodeKeys.Builder> _keys = [];
        readonly MeshBuilder _builder = new();
        int _animLen;

        public Reading(ModelReadContext context)
        {
            _context = context;
            _convTform = context.Conversion;
            // Loader_X::load: conv when the transform is not the identity (geom.h operator!=: within epsilon)
            if (!_convTform.EpsilonEquals(new BTransform()))
            {
                _conv = true;
                var m = _convTform.M;
                _flipTris = m.I.Cross(m.J).Dot(m.K) < 0;
            }
            _collapse = (context.Hints & LoadHints.Collapse) != 0;
            _animOnly = (context.Hints & LoadHints.AnimationOnly) != 0;
        }

        /// <summary><c>parseFile</c>.</summary>
        public Model? File(XFile file)
        {
            var root = _context.CreateModel();
            var lastWithoutNormals = _animOnly ? null : LastWithoutNormals(file.Objects);
            foreach (var o in file.Objects)
            {
                if (o.TemplateGuid == MeshGuid)
                {
                    if (!_animOnly && !Mesh(o, root, ReferenceEquals(o, lastWithoutNormals))) return null;
                }
                else if (o.TemplateGuid == FrameGuid)
                {
                    if (!Frame(o, root)) return null;
                }
                else if (o.TemplateGuid == AnimationSetGuid)
                {
                    if (!_collapse) AnimationSet(o);
                }
            }
            if (!_collapse)
            {
                var keys = _keys.ToDictionary(k => k.Key, k => k.Value.Build(k.Key));
                LoadedAnimation.Attach(root, LoadedAnimation.Build(root, _animLen, keys));
            }
            return root;
        }

        static IEnumerable<XObject> DataChildren(XObject o) => o.Children.Where(c => !c.IsReference);

        /// <summary>Whether a Mesh has normals <see cref="Mesh"/> uses: a MeshNormals with one normal per vertex.</summary>
        static bool HasNormals(XObject mesh)
        {
            var numVerts = mesh["vertices"].Items.Count;
            foreach (var c in DataChildren(mesh))
                if (c.TemplateGuid == MeshNormalsGuid && c["normals"].Items.Count == numVerts)
                    return true;
            return false;
        }

        /// <summary>The last Mesh among <paramref name="objects"/> (the meshes of one model) without normals: the one
        /// after which the model's normals are computed (see the class remarks). Null when every mesh has normals.</summary>
        static XObject? LastWithoutNormals(IEnumerable<XObject> objects)
        {
            XObject? last = null;
            foreach (var o in objects)
                if (o.TemplateGuid == MeshGuid && !HasNormals(o))
                    last = o;
            return last;
        }

        /// <summary><c>parseFrame</c>: false when a mesh in it is broken.</summary>
        bool Frame(XObject o, Model parent)
        {
            var e = _context.CreateModel(parent);
            if (o.Name.Length >= NameBuffer)
                return true;   // GetName failed: unnamed, nothing read
            e.Name = o.Name;
            _frames[o.Name] = e;
            var lastWithoutNormals = _animOnly ? null : LastWithoutNormals(DataChildren(o));
            foreach (var c in DataChildren(o))
            {
                if (c.TemplateGuid == FrameTransformMatrixGuid)
                {
                    var d = c["frameMatrix"]["matrix"].Items;
                    if (d.Count < 16) continue;   // the template guarantees 16
                    float At(int i) => d[i].AsFloat();
                    var tform = new BTransform(
                        new BMatrix(new BVector(At(0), At(1), At(2)), new BVector(At(4), At(5), At(6)), new BVector(At(8), At(9), At(10))),
                        new BVector(At(12), At(13), At(14)));
                    if (_conv) tform = _convTform * tform * _convTform.Inverse();
                    e.SetLocalTform(tform);
                }
                else if (c.TemplateGuid == MeshGuid)
                {
                    if (!_animOnly && !Mesh(c, e, ReferenceEquals(c, lastWithoutNormals))) return false;
                }
                else if (c.TemplateGuid == FrameGuid)
                {
                    if (!Frame(c, e)) return false;
                }
            }
            return true;
        }

        /// <summary><c>parseMesh</c>: false when the mesh names a vertex or material that does not exist.
        /// <paramref name="updateNormals"/>: this is the model's last mesh without normals (<see cref="LastWithoutNormals"/>).</summary>
        bool Mesh(XObject o, Model mesh, bool updateNormals)
        {
            var vertices = o["vertices"].Items;
            var numVerts = vertices.Count;
            foreach (var p in vertices)
            {
                var coords = new BVector(p["x"].AsFloat(), p["y"].AsFloat(), p["z"].AsFloat());
                if (_conv) coords = _convTform * coords;
                _builder.AddVertex(MeshBuilder.NewVertex(coords));
            }

            var faces = o["faces"].Items;
            var materialOf = new int[faces.Count];
            var materials = new List<Brush>();
            try
            {
                foreach (var c in DataChildren(o))
                {
                    if (c.TemplateGuid == MeshMaterialListGuid)
                    {
                        var indexes = c["faceIndexes"].Items;
                        if (indexes.Count > faces.Count) return false;   // faces[k] beyond the faces
                        for (var k = 0; k < indexes.Count; k++) materialOf[k] = indexes[k].AsInt();
                        MaterialList(c, materials);
                    }
                    else if (c.TemplateGuid == MeshTextureCoordsGuid)
                    {
                        var coords = c["textureCoords"].Items;
                        if (coords.Count != numVerts) continue;
                        for (var k = 0; k < coords.Count; k++)
                        {
                            ref var v = ref _builder.Vertex(k);
                            float tu = coords[k]["u"].AsFloat(), tv = coords[k]["v"].AsFloat();
                            v.U0 = v.U1 = tu;
                            v.V0 = v.V1 = tv;
                        }
                    }
                    else if (c.TemplateGuid == MeshVertexColorsGuid)
                    {
                        var colours = c["vertexColors"].Items;
                        if (colours.Count != numVerts) continue;
                        foreach (var ic in colours)
                        {
                            var index = ic["index"].AsInt();
                            if (!_builder.HasVertex(index)) return false;
                            var t = ic["indexColor"];
                            _builder.Vertex(index).Argb = unchecked((uint)(int)(0xff000000 | (uint)(Channel(t["red"].AsFloat()) << 16)
                                | (uint)(Channel(t["green"].AsFloat()) << 8) | (uint)Channel(t["blue"].AsFloat())));
                        }
                    }
                    else if (c.TemplateGuid == MeshNormalsGuid)
                    {
                        var list = c["normals"].Items;
                        if (list.Count != numVerts) continue;
                        var co = _convTform.M.Cofactor();
                        for (var k = 0; k < list.Count; k++)
                        {
                            var n = new BVector(list[k]["x"].AsFloat(), list[k]["y"].AsFloat(), list[k]["z"].AsFloat());
                            _builder.Vertex(k).Normal = (co * n).Normalized();
                        }
                    }
                }
                if (materials.Count == 0) materials.Add(new Brush());

                for (var k = 0; k < faces.Count; k++)
                {
                    var corners = faces[k]["faceVertexIndices"].Items;
                    var cnt = corners.Count;
                    if (cnt < 3) continue;
                    var m = materialOf[k];
                    if ((uint)m >= (uint)materials.Count) return false;   // mats[f.mat_index] beyond the materials
                    var flip = _flipTris ? 1 : 0;
                    var first = corners[0].AsInt();
                    for (var j = 2; j < cnt; j++)
                        if (!_builder.AddTriangle(first, corners[j - 1 + flip].AsInt(), corners[j - flip].AsInt(), materials[m]))
                            return false;
                }
                _builder.End(mesh);
            }
            finally
            {
                foreach (var b in materials) b.Free();
            }
            if (updateNormals) MeshOps.UpdateNormals(mesh);
            return true;
        }

        /// <summary>loader_x.cpp's <c>int(t*255)</c>: the product exactly (as x87 forms it), truncated; out of range
        /// gives the x87's integer indefinite 0x80000000.</summary>
        static int Channel(float t)
        {
            var v = t * 255.0;
            return v is > -2147483649.0 and < 2147483648.0 ? (int)v : int.MinValue;
        }

        /// <summary><c>parseMaterialList</c>: inline materials and references resolving to one, in order.</summary>
        void MaterialList(XObject list, List<Brush> materials)
        {
            foreach (var c in list.Children)
                if (c.Resolved is { } m && m.TemplateGuid == MaterialGuid)
                    materials.Add(Material(m));
        }

        /// <summary><c>parseMaterial</c>.</summary>
        Brush Material(XObject o)
        {
            var brush = new Brush();
            var colour = o["faceColor"];
            brush.Rgb = new System.Numerics.Vector3(colour["red"].AsFloat(), colour["green"].AsFloat(), colour["blue"].AsFloat());
            var alpha = colour["alpha"].AsFloat();
            if (alpha != 0) brush.Alpha = alpha;
            foreach (var c in DataChildren(o))
            {
                if (c.TemplateGuid != TextureFilenameGuid || c["filename"].String is not { } name)
                    continue;
                var texture = _context.LoadTexture(name);
                brush.SetTexture(texture);
                texture.Free();   // the brush holds it
                brush.Rgb = System.Numerics.Vector3.One;
            }
            return brush;
        }

        /// <summary><c>parseAnimSet</c>.</summary>
        void AnimationSet(XObject set)
        {
            foreach (var c in DataChildren(set))
                if (c.TemplateGuid == AnimationGuid)
                    Animation(c);
        }

        /// <summary><c>parseAnim</c>.</summary>
        void Animation(XObject anim)
        {
            Model? frame = null;
            foreach (var c in anim.Children)
            {
                if (c.IsReference)
                {
                    if (c.Target is { } t && t.TemplateGuid == FrameGuid && t.Name.Length < NameBuffer
                        && _frames.TryGetValue(t.Name, out var found))
                        frame = found;
                }
                else if (frame is not null && c.TemplateGuid == AnimationKeyGuid)
                {
                    AnimationKey(c, frame);
                }
            }
        }

        /// <summary><c>parseAnimKey</c>.</summary>
        void AnimationKey(XObject key, Model e)
        {
            var type = key["keyType"].AsInt();
            if (!_keys.TryGetValue(e, out var anim))
                _keys[e] = anim = new LoadedNodeKeys.Builder();
            foreach (var k in key["keys"].Items)
            {
                var time = k["time"].AsInt();
                var data = k["tfkeys"]["values"].Items;
                var n = data.Count;
                if (time > _animLen) _animLen = time;
                switch (type)
                {
                    case 0 when n == 4:
                        var rot = new BQuat(data[0].AsFloat(), new BVector(data[1].AsFloat(), data[2].AsFloat(), data[3].AsFloat()));
                        if (_conv)
                        {
                            if (MathF.Abs(rot.W) < 1 - BGeom.Epsilon)
                            {
                                rot = rot.Normalized();
                                // quat-to-axis/angle
                                var half = MathF.Acos(rot.W);
                                if (_flipTris) half = -half;
                                rot = new BQuat(MathF.Cos(half), (_convTform.M * rot.V).Normalized() * MathF.Sin(half));
                            }
                            else
                            {
                                rot = new BQuat();
                            }
                        }
                        anim.SetRotation(time, rot);
                        break;
                    case 1 when n == 3:
                        var scl = new BVector(data[0].AsFloat(), data[1].AsFloat(), data[2].AsFloat());
                        if (_conv) scl = _convTform.M * scl;
                        anim.SetScale(time, new BVector(MathF.Abs(scl.X), MathF.Abs(scl.Y), MathF.Abs(scl.Z)));
                        break;
                    case 2 when n == 3:
                        var pos = new BVector(data[0].AsFloat(), data[1].AsFloat(), data[2].AsFloat());
                        if (_conv) pos = _convTform * pos;
                        anim.SetPosition(time, pos);
                        break;
                }
            }
        }
    }
}

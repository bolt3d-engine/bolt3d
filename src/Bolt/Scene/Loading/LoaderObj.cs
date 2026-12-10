using Bolt.Scene.Geom;

namespace Bolt.Scene.Loading;

/// <summary>
/// The Wavefront <c>.obj</c> loader (a Bolt addition: Blitz3D cannot read OBJ), designed in
/// docs/superpowers/specs/2026-12-06-obj-loader-design.md.
/// </summary>
/// <remarks>
/// <para>Statements are read in file order (<see cref="ObjText"/>). <c>v</c>, <c>vt</c> and <c>vn</c> are numbered over
/// the whole file, whatever object they stand in; one that cannot be read leaves a hole in its list, so that later
/// numbers still count right, and a face naming it is skipped. Positions and normals go through the world's loader
/// matrix of <c>obj</c> (by default Z mirrored, so a model made in a right-handed tool is neither mirrored nor inside
/// out); when it mirrors, every triangle is reversed, as <see cref="Loader3ds"/> decides it. Texture coordinates become
/// (u, 1 - v) in both sets.</para>
/// <para>Objects: an unnamed root with one named child per <c>o</c> (a <c>g</c> too, in a file without any <c>o</c>
/// line so far). Faces before the first object go into an unnamed child, an object without triangles makes no child.
/// Two corners with the same position, texture coordinate and normal (given, or computed in the same way) are one
/// vertex of their object.</para>
/// <para>Faces of more than three corners are cut by <see cref="ObjPolygon"/>. A corner without a <c>vn</c> gets a normal
/// computed from the faces' facing: the face's own after <c>s off</c> or <c>s 0</c>, else the sum over the faces of its
/// smoothing group that touch the same position (a file part before the first <c>s</c> line is one smooth group).</para>
/// </remarks>
internal sealed class LoaderObj : IModelFormat
{
    const string KeywordVertex = "v", KeywordTexture = "vt", KeywordNormal = "vn", KeywordFace = "f",
        KeywordObject = "o", KeywordGroup = "g", KeywordSmoothing = "s", KeywordMaterialLibrary = "mtllib",
        KeywordUseMaterial = "usemtl";

    /// <summary>The statements whose words are a name, in which <c>#</c> is part of the name, not a comment
    /// (<see cref="ObjText.Lines"/>).</summary>
    static bool CarriesName(string keyword) =>
        keyword is KeywordObject or KeywordGroup or KeywordMaterialLibrary or KeywordUseMaterial;

    /// <summary>The <c>s</c> argument that switches smoothing off, as <c>s 0</c> does.</summary>
    const string SmoothingOff = "off";

    const char CornerSeparator = '/';

    // The reasons a line is skipped, as the warning words them (string.Format patterns where the reason names something).
    const string ReasonNumber = "the number \"{0}\" cannot be read", ReasonNumbers = "the line needs {0} numbers", ReasonOneNumber = "the line needs 1 number",
        ReasonTooLarge = "the numbers are too large",
        ReasonFaceShort = "the face has fewer than 3 corners", ReasonFaceCorner = "the corner \"{0}\" cannot be read",
        ReasonFaceIndex = "the face names position {0} of {1}",
        ReasonFaceBadPosition = "the face names position {0}, which cannot be read",
        ReasonMaterial = "the material \"{0}\" is not defined";

    /// <summary>The warning's key (followed by the command, a space and the model's full path) and its text: the command, the file name, how many
    /// lines were skipped and the first of them with its reason.</summary>
    const string WarningKeyPrefix = "obj ", WarningText = "{0} \"{1}\": {2} {3} skipped; line {4}: {5}",
        WordLine = "line", WordLines = "lines";

    /// <summary>The most characters of the file's own text a warning quotes, what follows a cut, and what stands for a
    /// control character.</summary>
    const int MaxQuoted = 64;

    const string Ellipsis = "...";

    const char ControlReplacement = '?';

    /// <summary>How many numbers a position or normal (3) and a texture coordinate (1, the second is optional) needs.</summary>
    const int PositionNumbers = 3, TextureNumbers = 1;

    /// <summary>How many parts a corner has at most: position, texture coordinate, normal.</summary>
    const int MaxCornerParts = 3;

    const int NoIndex = -1;

    // The smoothing group a corner is in: 0 is flat (the face's own normal), N > 0 is the file's group N, and the part
    // of a file before its first s line is one smooth group of its own.
    const long GroupFlat = 0, GroupDefault = -1;

    /// <summary>The face number of a corner that does not belong to one face (see <see cref="VertexKey"/>).</summary>
    const int NoFace = -1;

    public Model? Read(ModelReadContext context)
    {
        if ((context.Hints & LoadHints.AnimationOnly) != 0)
            return context.CreateModel();   // an OBJ has no animation to take keys from
        var reading = new Reading(context);
        try
        {
            return reading.File();
        }
        finally
        {
            reading.FreeBrushes();
        }
    }

    /// <summary>One face corner after its indices were resolved (0-based, or <see cref="NoIndex"/> for a part the
    /// corner does not have).</summary>
    readonly record struct Corner(int Position, int Texture, int Normal);

    /// <summary>What makes two corners one vertex: the same position, texture coordinate and given normal; when the
    /// normal is computed, also the same smoothing group (smooth) or the same face (flat), since the normal then
    /// differs. <see cref="Group"/> is 0 and <see cref="Face"/> is <see cref="NoFace"/> for a given normal.</summary>
    readonly record struct VertexKey(int Position, int Texture, int Normal, long Group, int Face);

    /// <summary>A vertex whose normal is the sum of its smoothing group's faces at its position, known when the
    /// object is complete; <see cref="Face"/> is the normal to use when that sum is zero.</summary>
    readonly record struct Smoothed(int Vertex, long Group, int Position, BVector Face);

    /// <summary>One load.</summary>
    sealed class Reading
    {
        readonly ModelReadContext _context;
        readonly bool _conv, _flipTris;
        readonly BTransform _convTform;
        readonly BMatrix _normalMatrix;
        readonly List<Brush> _brushes = [];
        readonly Brush _defaultBrush = new();   // one white brush for every face without a material
        readonly ObjMaterials _materials;
        Brush _brush;   // the brush of the faces now read
        readonly List<BVector?> _positions = [];
        readonly List<(float U, float V)?> _textures = [];
        readonly List<BVector?> _normals = [];   // unit length, or zero for a normal of no length
        Model? _root;
        bool _sawObject;
        int _skipped, _firstSkippedLine, _lastSkippedLine;
        string? _firstSkipReason;

        // the object being read
        string _name = "";
        MeshBuilder _builder = new();
        Dictionary<VertexKey, int> _vertexOf = [];
        readonly List<Smoothed> _smoothed = [];
        readonly Dictionary<(long Group, int Position), BVector> _sums = [];   // of the unit normals of the faces
        int _triangles, _faces;
        readonly List<(int A, int B, int C)> _cut = [];

        long _group = GroupDefault;   // the smoothing group of the faces now read; goes on across objects

        public Reading(ModelReadContext context)
        {
            _context = context;
            _convTform = context.Conversion;
            // as Loader_3DS::load: conv when the transform is not the identity (geom.h operator!=: within epsilon)
            if (!_convTform.EpsilonEquals(new BTransform()))
            {
                _conv = true;
                var m = _convTform.M;
                _flipTris = m.I.Cross(m.J).Dot(m.K) < 0;
                _normalMatrix = m.Inverse().Transposed();
            }
            _brushes.Add(_defaultBrush);
            _brush = _defaultBrush;
            _materials = new ObjMaterials(context);
        }

        public void FreeBrushes()
        {
            foreach (var b in _brushes) b.Free();
            _brushes.Clear();
            _materials.FreeBrushes();
        }

        /// <summary>Counts a line that was left out and keeps the first one's number and reason (the load's warning). A
        /// line counts once, however many things in it were wrong. <paramref name="reason"/> is a
        /// <see cref="string.Format(string, object?[])"/> pattern for <paramref name="a"/> and <paramref name="b"/>, put
        /// together only for the first line: a file of a million bad lines costs no text.</summary>
        void Skip(int line, string reason, object? a, object? b)
        {
            if (line == _lastSkippedLine) return;
            _lastSkippedLine = line;
            if (_skipped++ == 0)
            {
                _firstSkippedLine = line;
                _firstSkipReason = string.Format(reason, Quoted(a), Quoted(b));
            }
        }

        /// <summary>Text from the file as a warning may show it: at most <see cref="MaxQuoted"/> characters (with
        /// <see cref="Ellipsis"/> when cut) and no control characters, so a hostile file cannot fill or garble the log.</summary>
        static object? Quoted(object? value)
        {
            if (value is not string text) return value;
            var cut = text.Length > MaxQuoted;
            var chars = (cut ? text[..MaxQuoted] : text).ToCharArray();
            for (var k = 0; k < chars.Length; k++)
                if (char.IsControl(chars[k])) chars[k] = ControlReplacement;
            return cut ? new string(chars) + Ellipsis : new string(chars);
        }

        void Skip(int line, string reason, object? a) => Skip(line, reason, a, null);

        void Skip(int line, string reason) => Skip(line, reason, null, null);

        /// <summary>The one warning of a load that skipped lines: through the world, keyed by the model's full path.</summary>
        void Warn()
        {
            if (_skipped == 0) return;
            var text = string.Format(WarningText, _context.Command, System.IO.Path.GetFileName(_context.Path), _skipped,
                _skipped == 1 ? WordLine : WordLines, _firstSkippedLine, _firstSkipReason);
            _context.World.Warn(WarningKeyPrefix + _context.Command + " " + System.IO.Path.GetFullPath(_context.Path), text);
        }

        public Model? File()
        {
            _root = _context.CreateModel();
            foreach (var line in ObjText.Lines(ObjText.Decode(_context.Data), CarriesName))
            {
                switch (line.Keyword)
                {
                    case KeywordVertex:
                        Vertex(line);
                        break;
                    case KeywordTexture:
                        Texture(line);
                        break;
                    case KeywordNormal:
                        Normal(line);
                        break;
                    case KeywordFace:
                        Face(line);
                        break;
                    case KeywordObject:
                        EndObject();
                        _sawObject = true;
                        _name = string.Join(' ', line.Fields);
                        break;
                    case KeywordSmoothing:
                        Smoothing(line);
                        break;
                    case KeywordMaterialLibrary:
                        _materials.Add(line.Fields, line.Number, Skip);
                        break;
                    case KeywordUseMaterial:
                        UseMaterial(line);
                        break;
                    case KeywordGroup:
                        if (_sawObject) break;   // in a file with objects, a group is only a label
                        EndObject();
                        _name = string.Join(' ', line.Fields);
                        break;
                }
            }
            EndObject();
            Warn();   // a load that gives nothing says what it skipped too
            return _root.Children.Count == 0 ? null : _root;
        }

        /// <summary><c>usemtl name</c>: the faces that follow get that material's brush, or the white one when no
        /// <c>.mtl</c> read so far defines the name (counted for the warning).</summary>
        void UseMaterial(ObjLine line)
        {
            var name = string.Join(' ', line.Fields);
            _brush = _materials.Find(name) ?? _defaultBrush;
            if (_brush == _defaultBrush)
                Skip(line.Number, ReasonMaterial, name);
        }

        /// <summary><c>s off</c>, <c>s 0</c> or <c>s N</c>; a line that names neither leaves the group as it is.</summary>
        void Smoothing(ObjLine line)
        {
            if (line.Fields.Length == 0) return;
            if (line.Fields[0].Equals(SmoothingOff, StringComparison.OrdinalIgnoreCase))
                _group = GroupFlat;
            else if (ObjText.TryIndex(line.Fields[0], out var group))
                _group = Math.Max(group, GroupFlat);   // a negative number is no group either
        }

        /// <summary>The first of the first <paramref name="count"/> words of <paramref name="fields"/> that is not a
        /// number, or null when all are (or the line has fewer words, which the caller checks).</summary>
        static string? FirstBadNumber(string[] fields, int count)
        {
            for (var k = 0; k < count && k < fields.Length; k++)
                if (!ObjText.TryFloat(fields[k], out _)) return fields[k];
            return null;
        }

        /// <summary>Skips a <c>v</c>, <c>vt</c> or <c>vn</c> line whose numbers could not be read, with the reason.</summary>
        void SkipNumbers(ObjLine line, int count)
        {
            if (FirstBadNumber(line.Fields, count) is { } bad)
                Skip(line.Number, ReasonNumber, bad);
            else if (count == 1)
                Skip(line.Number, ReasonOneNumber);
            else
                Skip(line.Number, ReasonNumbers, count);
        }

        void Vertex(ObjLine line)
        {
            if (line.Fields.Length >= 3 && ObjText.TryFloat(line.Fields[0], out var x) && ObjText.TryFloat(line.Fields[1], out var y)
                && ObjText.TryFloat(line.Fields[2], out var z))
            {
                var p = new BVector(x, y, z);
                if (_conv) p = _convTform * p;
                if (float.IsFinite(p.X) && float.IsFinite(p.Y) && float.IsFinite(p.Z))
                {
                    _positions.Add(p);
                    return;
                }
                _positions.Add(null);
                Skip(line.Number, ReasonTooLarge);
                return;
            }
            _positions.Add(null);
            SkipNumbers(line, PositionNumbers);
        }

        void Texture(ObjLine line)
        {
            // vt u [v [w]]: v is 0 when left out, a third number is ignored
            var f = line.Fields;
            var v = 0f;
            if (f.Length >= 1 && ObjText.TryFloat(f[0], out var u) && (f.Length < 2 || ObjText.TryFloat(f[1], out v)))
            {
                _textures.Add((u, 1 - v));
                return;
            }
            _textures.Add(null);
            SkipNumbers(line, f.Length < 2 ? TextureNumbers : TextureNumbers + 1);
        }

        void Normal(ObjLine line)
        {
            if (line.Fields.Length >= 3 && ObjText.TryFloat(line.Fields[0], out var x) && ObjText.TryFloat(line.Fields[1], out var y)
                && ObjText.TryFloat(line.Fields[2], out var z))
            {
                var n = new BVector(x, y, z);
                if (_conv) n = _normalMatrix * n;
                var length = n.Length();
                if (float.IsFinite(length) && length > 0)
                {
                    var unit = n / length;
                    if (float.IsFinite(unit.X) && float.IsFinite(unit.Y) && float.IsFinite(unit.Z))
                    {
                        _normals.Add(unit);
                        return;
                    }
                }
                _normals.Add(new BVector());   // readable but of no use: the corner counts as having none
                return;
            }
            _normals.Add(null);
            SkipNumbers(line, PositionNumbers);
        }

        /// <summary>A 1-based or negative (counting back from the newest) index as a 0-based one; false when it is 0 or
        /// out of range.</summary>
        static bool Resolve(long index, int count, out int resolved)
        {
            resolved = NoIndex;
            if (index > 0 && index <= count) resolved = (int)(index - 1);
            else if (index < 0 && index >= -(long)count) resolved = (int)(count + index);
            return resolved != NoIndex;
        }

        /// <summary>One <c>v</c>, <c>v/vt</c>, <c>v//vn</c> or <c>v/vt/vn</c> corner. False when the face has to be skipped
        /// (the line is then counted, with its reason); a <c>vt</c> or <c>vn</c> that does not exist is only left out of
        /// the corner.</summary>
        bool TryCorner(string word, int line, out Corner corner)
        {
            corner = default;
            var parts = word.Split(CornerSeparator);
            if (parts.Length > MaxCornerParts || !ObjText.TryIndex(parts[0], out var v))
            {
                Skip(line, ReasonFaceCorner, word);
                return false;
            }
            var texture = NoIndex;
            var normal = NoIndex;
            if (parts.Length > 1 && parts[1].Length > 0)
            {
                if (!ObjText.TryIndex(parts[1], out var t) || (Resolve(t, _textures.Count, out texture) && _textures[texture] is null))
                {
                    Skip(line, ReasonFaceCorner, word);
                    return false;
                }
            }
            if (parts.Length > 2 && parts[2].Length > 0)
            {
                if (!ObjText.TryIndex(parts[2], out var n) || (Resolve(n, _normals.Count, out normal) && _normals[normal] is null))
                {
                    Skip(line, ReasonFaceCorner, word);
                    return false;
                }
            }
            if (!Resolve(v, _positions.Count, out var position))
            {
                Skip(line, ReasonFaceIndex, v, _positions.Count);
                return false;
            }
            if (_positions[position] is null)
            {
                Skip(line, ReasonFaceBadPosition, v);
                return false;
            }
            corner = new Corner(position, texture, normal);
            return true;
        }

        void Face(ObjLine line)
        {
            if (line.Fields.Length < 3)
            {
                Skip(line.Number, ReasonFaceShort);
                return;
            }
            var read = new Corner[line.Fields.Length];
            for (var k = 0; k < read.Length; k++)
            {
                if (!TryCorner(line.Fields[k], line.Number, out read[k]))
                    return;
            }
            // the corners as the triangles will wind them: reversed when the matrix mirrors, as Loader3ds does (the first
            // corner stays first, so that a triangle keeps its first corner)
            if (_flipTris) Array.Reverse(read, 1, read.Length - 1);
            var places = new BVector[read.Length];
            for (var k = 0; k < read.Length; k++)
                places[k] = _positions[read[k].Position]!.Value;
            _cut.Clear();
            ObjPolygon.Triangulate(places, _cut);
            if (_cut.Count == 0) return;   // no area: no triangle, and no vertex left behind

            var facing = FaceNormal(places, _cut[0]);
            var face = _faces++;
            var vertices = new int[read.Length];
            Array.Fill(vertices, NoIndex);
            foreach (var (a, b, c) in _cut)
            {
                _builder.AddTriangle(VertexAt(read, vertices, a, facing, face), VertexAt(read, vertices, b, facing, face),
                    VertexAt(read, vertices, c, facing, face), _brush);
                _triangles++;
            }
            if (_group != GroupFlat)
                foreach (var corner in read)
                {
                    ref var sum = ref System.Runtime.InteropServices.CollectionsMarshal.GetValueRefOrAddDefault(
                        _sums, (_group, corner.Position), out _);
                    sum += facing;
                }
        }

        /// <summary>The unit normal of a face, on the side the triangles face; the first triangle's when the whole outline
        /// has none (it cancels itself), and a made-up one when even that overflows.</summary>
        static BVector FaceNormal(BVector[] places, (int A, int B, int C) first)
        {
            if (TryUnit(ObjPolygon.Normal(places), out var unit)) return unit;
            var cross = (places[first.B] - places[first.A]).Cross(places[first.C] - places[first.A]);
            return TryUnit(cross, out unit) ? unit : new BVector(0, 0, 1);
        }

        static bool TryUnit(BVector v, out BVector unit)
        {
            var length = v.Length();
            unit = v / length;
            return length > 0 && float.IsFinite(unit.X) && float.IsFinite(unit.Y) && float.IsFinite(unit.Z);
        }

        /// <summary>The builder's vertex for corner <paramref name="k"/> of the face, made at its first use.</summary>
        int VertexAt(Corner[] read, int[] vertices, int k, BVector facing, int face) =>
            vertices[k] != NoIndex ? vertices[k] : vertices[k] = VertexOf(read[k], facing, face);

        /// <summary>The builder's vertex for a corner, made when no corner of this object had the same key.</summary>
        int VertexOf(Corner corner, BVector facing, int face)
        {
            var given = corner.Normal != NoIndex && _normals[corner.Normal] is { } n && n.Length() > 0;
            var key = given ? new VertexKey(corner.Position, corner.Texture, corner.Normal, GroupFlat, NoFace)
                : new VertexKey(corner.Position, corner.Texture, NoIndex, _group, _group == GroupFlat ? face : NoFace);
            if (_vertexOf.TryGetValue(key, out var index))
                return index;
            var v = MeshBuilder.NewVertex(_positions[corner.Position]!.Value);
            if (corner.Texture != NoIndex && _textures[corner.Texture] is { } uv)
            {
                v.U0 = v.U1 = uv.U;
                v.V0 = v.V1 = uv.V;
            }
            index = _builder.VertexCount;
            if (given)
                v.Normal = _normals[corner.Normal]!.Value;
            else if (_group == GroupFlat)
                v.Normal = facing;
            else
                _smoothed.Add(new Smoothed(index, _group, corner.Position, facing));   // set when the object is complete
            _builder.AddVertex(v);
            _vertexOf.Add(key, index);
            return index;
        }

        /// <summary>Closes the object being read: a child model when it has triangles, and a fresh start for the next.</summary>
        void EndObject()
        {
            if (_triangles > 0)
            {
                foreach (var (vertex, group, position, facing) in _smoothed)
                    _builder.Vertex(vertex).Normal = TryUnit(_sums[(group, position)], out var unit) ? unit : facing;
                var model = _context.CreateModel(_root);
                model.Name = _name;
                _builder.End(model);
            }
            _name = "";
            _builder = new MeshBuilder();
            _vertexOf = [];
            _smoothed.Clear();
            _sums.Clear();
            _triangles = 0;
            _faces = 0;
        }
    }
}

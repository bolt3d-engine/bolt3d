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
/// Two corners with the same position, texture coordinate and normal are one vertex of their object.</para>
/// <para>Interim, until polygons and smoothing groups are read: a face with more than three corners is cut as a fan
/// from its first corner, and an object with a corner that has no normal gets smooth normals for those corners.</para>
/// </remarks>
internal sealed class LoaderObj : IModelFormat
{
    const string KeywordVertex = "v", KeywordTexture = "vt", KeywordNormal = "vn", KeywordFace = "f",
        KeywordObject = "o", KeywordGroup = "g";

    const char CornerSeparator = '/';

    // The reasons a line is skipped, as the warning will word them.
    const string ReasonPosition = "bad position", ReasonTexture = "bad texture coordinate", ReasonNormal = "bad normal",
        ReasonFaceShort = "face with fewer than 3 corners", ReasonFaceCorner = "face with a corner that cannot be read",
        ReasonFaceIndex = "face naming a position that does not exist";

    /// <summary>How many parts a corner has at most: position, texture coordinate, normal.</summary>
    const int MaxCornerParts = 3;

    const int NoIndex = -1;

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

    /// <summary>One load.</summary>
    sealed class Reading
    {
        readonly ModelReadContext _context;
        readonly bool _conv, _flipTris;
        readonly BTransform _convTform;
        readonly BMatrix _normalMatrix;
        readonly List<Brush> _brushes = [];
        readonly Brush _defaultBrush = new();
        readonly List<BVector?> _positions = [];
        readonly List<(float U, float V)?> _textures = [];
        readonly List<BVector?> _normals = [];   // unit length, or zero for a normal of no length
        Model? _root;
        bool _sawObject;
        int _skipped, _firstSkippedLine;
        string? _firstSkipReason;

        // the object being read
        string _name = "";
        MeshBuilder _builder = new();
        Dictionary<Corner, int> _vertexOf = [];
        List<BVector?> _given = [];   // per builder vertex: its file normal, or null
        int _triangles;
        bool _missingNormals;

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
        }

        public void FreeBrushes()
        {
            foreach (var b in _brushes) b.Free();
            _brushes.Clear();
        }

        /// <summary>Counts a line that was left out and keeps the first one's number and reason (the load's warning).</summary>
        void Skip(int line, string reason)
        {
            if (_skipped++ == 0)
            {
                _firstSkippedLine = line;
                _firstSkipReason = reason;
            }
        }

        public Model? File()
        {
            _root = _context.CreateModel();
            foreach (var line in ObjText.Lines(ObjText.Decode(_context.Data)))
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
                    case KeywordGroup:
                        if (_sawObject) break;   // in a file with objects, a group is only a label
                        EndObject();
                        _name = string.Join(' ', line.Fields);
                        break;
                }
            }
            EndObject();
            return _root.Children.Count > 0 ? _root : null;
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
            }
            _positions.Add(null);
            Skip(line.Number, ReasonPosition);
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
            Skip(line.Number, ReasonTexture);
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
            Skip(line.Number, ReasonNormal);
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

        /// <summary>One <c>v</c>, <c>v/vt</c>, <c>v//vn</c> or <c>v/vt/vn</c> corner. False (with the reason) when the
        /// face has to be skipped; a <c>vt</c> or <c>vn</c> that does not exist is only left out of the corner.</summary>
        bool TryCorner(string word, out Corner corner, out string reason)
        {
            corner = default;
            reason = ReasonFaceCorner;
            var parts = word.Split(CornerSeparator);
            if (parts.Length > MaxCornerParts || !ObjText.TryIndex(parts[0], out var v))
                return false;
            var texture = NoIndex;
            var normal = NoIndex;
            if (parts.Length > 1 && parts[1].Length > 0)
            {
                if (!ObjText.TryIndex(parts[1], out var t)) return false;
                if (Resolve(t, _textures.Count, out texture) && _textures[texture] is null) return false;
            }
            if (parts.Length > 2 && parts[2].Length > 0)
            {
                if (!ObjText.TryIndex(parts[2], out var n)) return false;
                if (Resolve(n, _normals.Count, out normal) && _normals[normal] is null) return false;
            }
            if (!Resolve(v, _positions.Count, out var position) || _positions[position] is null)
            {
                reason = ReasonFaceIndex;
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
                if (!TryCorner(line.Fields[k], out read[k], out var reason))
                {
                    Skip(line.Number, reason);
                    return;
                }
            }
            var corners = read.Select(VertexOf).ToArray();   // only now: a skipped face leaves nothing behind
            // Interim: a fan from the first corner (polygons of any size come with the next step).
            for (var k = 1; k + 1 < corners.Length; k++)
            {
                var (a, b, c) = (corners[0], corners[k], corners[k + 1]);
                if (_flipTris) (b, c) = (c, b);
                _builder.AddTriangle(a, b, c, _defaultBrush);
                _triangles++;
            }
        }

        /// <summary>The builder's vertex for a corner, made when no corner of this object had the same indices.</summary>
        int VertexOf(Corner corner)
        {
            if (_vertexOf.TryGetValue(corner, out var index))
                return index;
            var v = MeshBuilder.NewVertex(_positions[corner.Position]!.Value);
            if (corner.Texture != NoIndex && _textures[corner.Texture] is { } uv)
            {
                v.U0 = v.U1 = uv.U;
                v.V0 = v.V1 = uv.V;
            }
            BVector? given = null;
            if (corner.Normal != NoIndex && _normals[corner.Normal] is { } n && n.Length() > 0)
            {
                given = n;
                v.Normal = n;
            }
            else
            {
                _missingNormals = true;
            }
            index = _builder.VertexCount;
            _builder.AddVertex(v);
            _given.Add(given);
            _vertexOf.Add(corner, index);
            return index;
        }

        /// <summary>Closes the object being read: a child model when it has triangles, and a fresh start for the next.</summary>
        void EndObject()
        {
            if (_triangles > 0)
            {
                var model = _context.CreateModel(_root);
                model.Name = _name;
                var placed = new List<(Surface Surface, int Source)>();
                _builder.End(model, placed);
                if (_missingNormals)
                    SmoothMissingNormals(model, placed);
            }
            _name = "";
            _builder = new MeshBuilder();
            _vertexOf = [];
            _given = [];
            _triangles = 0;
            _missingNormals = false;
        }

        /// <summary>Interim: Blitz3D's smooth normals for the whole object, then the normals the file gave put back.</summary>
        void SmoothMissingNormals(Model model, List<(Surface Surface, int Source)> placed)
        {
            MeshOps.UpdateNormals(model);
            var next = new Dictionary<Surface, int>();
            foreach (var (surface, source) in placed)
            {
                next.TryGetValue(surface, out var index);
                next[surface] = index + 1;
                if (_given[source] is { } given)
                    surface.SetRawNormal(index, given);
            }
        }
    }
}

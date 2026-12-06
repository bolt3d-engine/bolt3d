using Bolt.Scene.Geom;

namespace Bolt.Scene.Loading;

/// <summary>
/// The <c>.mtl</c> reader of the <c>.obj</c> loader: material names to brushes, as designed in
/// docs/superpowers/specs/2026-12-06-obj-loader-design.md ("Materials").
/// </summary>
/// <remarks>
/// <para>A set is made per <c>.obj</c> load and filled by each <c>mtllib</c> line (<see cref="Add"/>); a later
/// <c>newmtl</c> of a name replaces the earlier one for the <c>usemtl</c> lines that follow. The brushes belong to the
/// set: the loader frees them with <see cref="FreeBrushes"/> when its read ends, as <see cref="Loader3ds"/> does for its
/// own (a surface keeps a copy of the brush it is given, so nothing is lost by freeing).</para>
/// <para>A <c>.mtl</c> file is looked for the way textures are: the file name alone in the model's folder, then the name
/// as written from the model's folder, then as written from the program's current folder; a network name only the
/// first, so that a model file cannot make the host contact another machine.</para>
/// </remarks>
internal sealed class ObjMaterials
{
    const string KeywordNew = "newmtl", KeywordDiffuse = "Kd", KeywordSpecular = "Ks", KeywordShininess = "Ns",
        KeywordIllumination = "illum", KeywordAlpha = "d", KeywordTransparency = "Tr", KeywordColourMap = "map_Kd",
        KeywordAlphaMap = "map_d";

    /// <summary>The statements of a <c>.mtl</c> file, by keyword. The keywords match whatever their case: tools write
    /// <c>map_Kd</c>, <c>map_kd</c> and <c>Map_Kd</c> alike (the <c>.obj</c> keywords stay exact).</summary>
    enum Statement { New, Diffuse, Specular, Shininess, Illumination, Alpha, Transparency, ColourMap, AlphaMap }

    static readonly Dictionary<string, Statement> Statements = new(StringComparer.OrdinalIgnoreCase)
    {
        [KeywordNew] = Statement.New, [KeywordDiffuse] = Statement.Diffuse, [KeywordSpecular] = Statement.Specular,
        [KeywordShininess] = Statement.Shininess, [KeywordIllumination] = Statement.Illumination,
        [KeywordAlpha] = Statement.Alpha, [KeywordTransparency] = Statement.Transparency,
        [KeywordColourMap] = Statement.ColourMap, [KeywordAlphaMap] = Statement.AlphaMap,
    };

    /// <summary>The statements whose words are a name (a material or a texture file), in which <c>#</c> is part of
    /// the name, not a comment (<see cref="ObjText.Lines"/>).</summary>
    static bool CarriesName(string keyword) =>
        Statements.TryGetValue(keyword, out var s) && s is Statement.New or Statement.ColourMap or Statement.AlphaMap;

    /// <summary>How many library names that cannot be found a load looks for. Every miss costs file system calls, and a
    /// hostile file can name a hundred thousand different ones; after this many the rest are counted as skipped
    /// without a look (a model with more than a few libraries is rare, and one with sixteen missing even rarer).</summary>
    const int MaxMissingLibraries = 16;

    /// <summary>Why a <c>mtllib</c> line is counted as skipped: it names no file (<see cref="ReasonNoLibrary"/>), or a
    /// file that could not be read (<see cref="ReasonLibrary"/>, a format string with the name).</summary>
    internal const string ReasonNoLibrary = "the material library line names no file",
        ReasonLibrary = "the .mtl file \"{0}\" cannot be read";

    /// <summary>The <c>illum</c> models that mean "no highlight" (constant colour, and diffuse only).</summary>
    const int IlluminationConstant = 0, IlluminationDiffuse = 1;

    /// <summary>The largest <c>Ns</c> that counts (a specular exponent): 1000 is the format's customary maximum.</summary>
    const float MaxExponent = 1000;

    const int ColourFields = 3;

    /// <summary>The texture map options that take a fixed number of arguments; <c>-o</c>, <c>-s</c> and <c>-t</c> take up
    /// to three numbers (<see cref="OptionalNumberOptions"/>).</summary>
    static readonly Dictionary<string, int> OptionArguments = new(StringComparer.Ordinal)
    {
        ["-blendu"] = 1, ["-blendv"] = 1, ["-cc"] = 1, ["-clamp"] = 1, ["-mm"] = 2, ["-texres"] = 1, ["-bm"] = 1,
        ["-imfchan"] = 1, ["-type"] = 1,
    };

    static readonly HashSet<string> OptionalNumberOptions = new(StringComparer.Ordinal) { "-o", "-s", "-t" };

    const int MaxOptionalNumbers = 3;

    /// <summary>What looking for a written <c>.mtl</c> name gave.</summary>
    enum Found { Missing, Read, AlreadyRead }

    readonly ModelReadContext _context;
    readonly Dictionary<string, Brush> _byName = new(StringComparer.Ordinal);
    readonly List<Brush> _brushes = [];

    // The materials read, by name, whose brush is made when a usemtl first asks for it (a library of 200 materials must
    // not decode 200 textures for a model that uses two); with the folder of the .mtl that defined each.
    readonly Dictionary<string, (Pending Material, string Folder)> _pending = new(StringComparer.Ordinal);
    int _missing;

    // What each name written by a mtllib line gave (so a hostile file naming one file many times costs one look), and
    // the files read (a file is parsed once per load, whatever names reach it).
    readonly Dictionary<string, bool> _nameRead = new(StringComparer.Ordinal);
    readonly HashSet<string> _filesRead = new(StringComparer.Ordinal);

    public ObjMaterials(ModelReadContext context) => _context = context;

    /// <summary>The brush of material <paramref name="name"/>, or null when no <c>.mtl</c> read so far defines it. Made
    /// (with its texture) at the first call for the name and kept for the later ones. Owned by this set: do not free
    /// it.</summary>
    public Brush? Find(string name)
    {
        if (_byName.TryGetValue(name, out var made))
            return made;
        if (!_pending.TryGetValue(name, out var defined))
            return null;
        return _byName[name] = Make(defined.Material, defined.Folder);
    }

    /// <summary>Frees every brush the set made, once the loader's read is over.</summary>
    public void FreeBrushes()
    {
        foreach (var brush in _brushes) brush.Free();
        _brushes.Clear();
        _byName.Clear();
        _pending.Clear();
    }

    /// <summary>
    /// Reads the files named by a <c>mtllib</c> line. A name with spaces is tried whole first and, when no such file is
    /// there, split at the spaces into one name each. A file that cannot be read is reported through
    /// <paramref name="skip"/> (with <paramref name="line"/>, the <c>mtllib</c> line of the <c>.obj</c>, a format string
    /// and the name) and the load goes on. A file already read in this load is not read again, and that is not a skip.
    /// </summary>
    public void Add(string[] names, int line, Action<int, string, object?> skip)
    {
        if (names.Length == 0)
        {
            skip(line, ReasonNoLibrary, null);
            return;
        }
        if (names.Length > 1)
        {
            var whole = TryRead(string.Join(' ', names), out var wholeData, out var wholeFolder);
            if (whole == Found.Read)
                Parse(wholeData, wholeFolder);
            if (whole != Found.Missing)
                return;
        }
        foreach (var name in names)
        {
            var found = TryRead(name, out var data, out var folder);
            if (found == Found.Read)
                Parse(data, folder);
            else if (found == Found.Missing)
                skip(line, ReasonLibrary, name);
        }
    }

    Found TryRead(string written, out byte[] data, out string folder)
    {
        data = [];
        folder = "";
        if (_nameRead.TryGetValue(written, out var read))
            return read ? Found.AlreadyRead : Found.Missing;
        if (_missing >= MaxMissingLibraries)
            return Found.Missing;   // not looked for, and not remembered either: the lines still count as skipped
        var (name, local, fileOnly) = ModelReadContext.PrepareName(written);
        var candidates = new List<string> { ModelReadContext.Combined(_context.ModelFolder, fileOnly) };
        if (!ModelReadContext.IsNetworkName(name))
        {
            candidates.Add(ModelReadContext.Combined(_context.ModelFolder, local));
            if (_context.CurrentDirectory is { } current)
                candidates.Add(ModelReadContext.Combined(current, local));
        }
        var tried = new List<string>(candidates.Count);
        foreach (var candidate in candidates)
        {
            var path = FileNames.MatchExistingCase(candidate);
            if (tried.Contains(path))
                continue;   // a plain name gives the same path twice
            tried.Add(path);
            if (_filesRead.Contains(path))
            {
                _nameRead[written] = true;
                return Found.AlreadyRead;
            }
            if (File.Exists(path) && ModelLoader.ReadFile(path) is { } bytes)
            {
                _filesRead.Add(path);
                _nameRead[written] = true;
                data = bytes;
                folder = Path.GetDirectoryName(path) ?? "";
                return Found.Read;
            }
        }
        _nameRead[written] = false;
        _missing++;
        return Found.Missing;
    }

    /// <summary>What one <c>newmtl</c> has said so far.</summary>
    sealed class Pending(string name)
    {
        public readonly string Name = name;
        public BVector? Diffuse, Specular;
        public float? Alpha, Transparency, Exponent;
        public int? Illumination;
        public string? ColourMap, AlphaMap;
    }

    void Parse(byte[] data, string folder)
    {
        Pending? pending = null;
        foreach (var line in ObjText.Lines(ObjText.Decode(data), CarriesName))
        {
            if (!Statements.TryGetValue(line.Keyword, out var statement))
                continue;
            if (statement == Statement.New)
            {
                Finish(pending, folder);
                pending = line.Fields.Length > 0 ? new Pending(string.Join(' ', line.Fields)) : null;
                continue;
            }
            if (pending is null) continue;
            switch (statement)
            {
                case Statement.Diffuse:
                    pending.Diffuse = Colour(line.Fields) ?? pending.Diffuse;
                    break;
                case Statement.Specular:
                    pending.Specular = Colour(line.Fields) ?? pending.Specular;
                    break;
                case Statement.Shininess:
                    pending.Exponent = Number(line.Fields) ?? pending.Exponent;
                    break;
                case Statement.Alpha:
                    pending.Alpha = Number(line.Fields) ?? pending.Alpha;
                    break;
                case Statement.Transparency:
                    pending.Transparency = Number(line.Fields) ?? pending.Transparency;
                    break;
                case Statement.Illumination:
                    if (line.Fields.Length > 0 && ObjText.TryIndex(line.Fields[0], out var model))
                        pending.Illumination = (int)Math.Clamp(model, int.MinValue, int.MaxValue);
                    break;
                case Statement.ColourMap:
                    pending.ColourMap = MapFile(line.Fields) ?? pending.ColourMap;
                    break;
                case Statement.AlphaMap:
                    pending.AlphaMap = MapFile(line.Fields) ?? pending.AlphaMap;
                    break;
            }
        }
        Finish(pending, folder);
    }

    static BVector? Colour(string[] fields) =>
        fields.Length >= ColourFields && ObjText.TryFloat(fields[0], out var r) && ObjText.TryFloat(fields[1], out var g)
            && ObjText.TryFloat(fields[2], out var b) ? new BVector(r, g, b) : null;

    static float? Number(string[] fields) =>
        fields.Length >= 1 && ObjText.TryFloat(fields[0], out var value) ? value : null;

    /// <summary>The file name of a <c>map_*</c> statement: what follows its options (with their arguments), which may
    /// itself have spaces; null when there is none.</summary>
    static string? MapFile(string[] fields)
    {
        var at = 0;
        while (at < fields.Length && (OptionArguments.ContainsKey(fields[at]) || OptionalNumberOptions.Contains(fields[at])))
        {
            var option = fields[at++];
            if (OptionArguments.TryGetValue(option, out var count))
                at += count;
            else
                for (var numbers = 0; numbers < MaxOptionalNumbers && at < fields.Length && ObjText.TryFloat(fields[at], out _); numbers++)
                    at++;
        }
        return at < fields.Length ? string.Join(' ', fields[at..]) : null;
    }

    /// <summary>Notes a material as read: a later <c>newmtl</c> of the name replaces an earlier one, brush and all.
    /// Nothing is made until a <c>usemtl</c> asks for it (<see cref="Find"/>).</summary>
    void Finish(Pending? pending, string folder)
    {
        if (pending is null) return;
        _pending[pending.Name] = (pending, folder);
        _byName.Remove(pending.Name);
    }

    /// <summary>The material as a brush: white with its texture when it has one (as Blitz3D's loaders do), else its
    /// <c>Kd</c>; alpha from <c>d</c> or else <c>Tr</c>, kept within 0..1.</summary>
    Brush Make(Pending pending, string folder)
    {
        var brush = new Brush();
        _brushes.Add(brush);
        var alpha = pending.Alpha ?? (pending.Transparency is { } transparency ? 1 - transparency : 1);
        brush.Alpha = Math.Clamp(alpha, 0, 1);
        brush.Shininess = Shininess(pending.Specular, pending.Exponent, pending.Illumination);
        if (pending.ColourMap is { } map)
        {
            var withAlpha = pending.AlphaMap is { } alphaMap && string.Equals(alphaMap, map, StringComparison.OrdinalIgnoreCase);
            var texture = _context.LoadTexture(map, withAlpha ? TextureFlags.Alpha : TextureFlags.None, folder);
            brush.SetTexture(texture);
            texture.Free();   // the brush holds it
        }
        else if (pending.Diffuse is { } diffuse)
        {
            brush.Rgb = new System.Numerics.Vector3(diffuse.X, diffuse.Y, diffuse.Z);
        }
        return brush;
    }

    /// <summary>
    /// A Blitz brush has one number for how strong the highlight is: the mean of <c>Ks</c> times <c>Ns</c> (at most
    /// 1000) over 1000; 0 for the illumination models without a highlight (<c>illum</c> 0 and 1) and when <c>Ks</c> or
    /// <c>Ns</c> is missing. Never below 0.
    /// </summary>
    internal static float Shininess(BVector? ks, float? ns, int? illum)
    {
        if (ks is not { } colour || ns is not { } exponent || illum is IlluminationConstant or IlluminationDiffuse)
            return 0;
        var strength = (colour.X + colour.Y + colour.Z) / ColourFields;
        return Math.Max(0, strength * Math.Min(exponent, MaxExponent) / MaxExponent);
    }
}

namespace Bolt.Scene.Loading;

/// <summary>What an <see cref="XValue"/> holds.</summary>
internal enum XValueKind
{
    /// <summary>No value: what a lookup of a member that does not exist gives (<see cref="XValue.Missing"/>).</summary>
    None,
    /// <summary>A WORD, DWORD, SWORD, SDWORD, CHAR, UCHAR, BYTE or ULONGLONG: <see cref="XValue.Integer"/>.</summary>
    Integer,
    /// <summary>A FLOAT or DOUBLE: <see cref="XValue.Float"/>.</summary>
    Float,
    /// <summary>A STRING (or CSTRING, UNICODE, LPSTR): <see cref="XValue.String"/>.</summary>
    String,
    /// <summary>A member whose type is a template (a Vector, a MeshFace...): its members in <see cref="XValue.Items"/>.</summary>
    Struct,
    /// <summary>An <c>array</c> member: its elements in <see cref="XValue.Items"/> (a multi-dimensional array is
    /// flattened, last dimension fastest, as DirectX laid it out).</summary>
    Array,
}

/// <summary>
/// A member of a data object, an element of an array member, or (in an opaque binary object) an untyped value.
/// <see cref="Name"/> is the member's name ("" for array elements and untyped values); <see cref="Type"/> the declared
/// type: a primitive keyword in capitals (<c>DWORD</c>, <c>FLOAT</c>, <c>STRING</c>...) or a template name
/// (<c>Vector</c>); "" for untyped values. An array's <see cref="Type"/> is its element type.
/// </summary>
/// <remarks>Integers keep the value their type gives the bits (a DWORD of -1 written in a text file is 4294967295,
/// as DirectX stored it; <see cref="AsInt"/> gives -1 back, as loader_x.cpp's <c>int*</c> reads did). Floats are kept
/// as doubles, whatever the header's float size; <see cref="AsFloat"/> rounds to single precision.</remarks>
internal sealed class XValue
{
    XValue(string name, string type, XValueKind kind, long integer, double number, string? text, IReadOnlyList<XValue> items)
    {
        Name = name;
        Type = type;
        Kind = kind;
        Integer = integer;
        Float = number;
        String = text;
        Items = items;
    }

    public static XValue Missing { get; } = new("", "", XValueKind.None, 0, 0, null, []);

    public static XValue OfInteger(string name, string type, long value) => new(name, type, XValueKind.Integer, value, value, null, []);

    public static XValue OfFloat(string name, string type, double value) =>
        new(name, type, XValueKind.Float, XNumbers.Truncate(value), value, null, []);

    public static XValue OfString(string name, string type, string value) => new(name, type, XValueKind.String, 0, 0, value, []);

    public static XValue OfStruct(string name, string type, IReadOnlyList<XValue> members) =>
        new(name, type, XValueKind.Struct, 0, 0, null, members);

    public static XValue OfArray(string name, string type, IReadOnlyList<XValue> elements) =>
        new(name, type, XValueKind.Array, 0, 0, null, elements);

    public string Name { get; }
    public string Type { get; }
    public XValueKind Kind { get; }

    /// <summary>An integer's value (a float's, truncated).</summary>
    public long Integer { get; }

    /// <summary>A float's value (an integer's, converted).</summary>
    public double Float { get; }

    /// <summary>A string's value; null for the other kinds.</summary>
    public string? String { get; }

    /// <summary>A struct's members or an array's elements; empty for the other kinds.</summary>
    public IReadOnlyList<XValue> Items { get; }

    /// <summary>A struct's member by name (exact, else ignoring case), or <see cref="Missing"/>: lookups chain
    /// without exceptions on files whose templates differ from the expected ones.</summary>
    public XValue this[string member] => Kind == XValueKind.Struct ? Find(Items, member) : Missing;

    public int AsInt() => Kind switch
    {
        XValueKind.Integer => unchecked((int)Integer),
        XValueKind.Float => (int)Math.Clamp(Integer, int.MinValue, int.MaxValue),
        _ => 0,
    };

    public float AsFloat() => Kind is XValueKind.Integer or XValueKind.Float ? (float)Float : 0;

    internal static XValue Find(IReadOnlyList<XValue> values, string name)
    {
        foreach (var v in values)
            if (v.Name == name)
                return v;
        foreach (var v in values)
            if (string.Equals(v.Name, name, StringComparison.OrdinalIgnoreCase))
                return v;
        return Missing;
    }

    public override string ToString() => Kind switch
    {
        XValueKind.Integer => $"{Type} {Name} = {Integer}",
        XValueKind.Float => $"{Type} {Name} = {Float}",
        XValueKind.String => $"{Type} {Name} = \"{String}\"",
        XValueKind.Struct => $"{Type} {Name} {{ {Items.Count} members }}",
        XValueKind.Array => $"array {Type} {Name}[{Items.Count}]",
        _ => "missing",
    };
}

/// <summary>
/// A data object of a <c>.x</c> file (DirectX's <c>IDirectXFileData</c>), or a reference to one
/// (<c>IDirectXFileDataReference</c>, written <c>{ Name }</c>).
/// </summary>
/// <remarks>
/// <para>A data object: <see cref="Template"/> is its template's name as the template declares it (a file writing
/// <c>TextureFileName</c> gives "TextureFilename"), <see cref="TemplateGuid"/> its GUID (what loader_x.cpp compared),
/// <see cref="Name"/> the instance name ("" when none), <see cref="Values"/> the members in declaration order,
/// <see cref="Children"/> the nested objects and references in file order.</para>
/// <para>A reference (<see cref="IsReference"/>): <see cref="Template"/> is "", <see cref="Name"/> the name written
/// ("" when only a GUID is), <see cref="ObjectGuid"/> the GUID written (or empty), <see cref="Candidates"/> every data
/// object of that name in file order (exact name, else ignoring case; by GUID for a reference without a name) and
/// <see cref="Target"/> the one it resolves to: inside a template with a closed restriction list (MeshMaterialList
/// takes <c>[Material]</c>) the first candidate of an allowed template, otherwise (or when none is allowed) the first
/// candidate; null when there is none. <see cref="ResolveAs"/> asks for a template instead (an Animation's
/// <c>{ x3dc_2 }</c> as "Frame"). <see cref="Resolved"/> is the object itself for a data object and the target for a
/// reference, so a list of children with materials inline and by name reads the same.</para>
/// <para>References may form cycles: <c>Frame A { { A } }</c> gives a child whose <see cref="Target"/> is
/// <c>A</c> itself. <see cref="XFile.AllObjects"/> does not follow references; a walk that does must guard against
/// cycles.</para>
/// <para>An opaque object (<see cref="IsOpaque"/>): its template is neither built in nor declared (or cannot be read:
/// a member of an unknown type, a template containing itself). <see cref="Template"/> is the name as written. Text
/// form: <see cref="RawText"/> holds what is between its braces, nothing else is read. Binary form: its values,
/// untyped, in <see cref="Values"/> and its nested objects in <see cref="Children"/>.</para>
/// </remarks>
internal sealed class XObject
{
    internal XObject(string template, Guid templateGuid, string name, IReadOnlyList<XValue> values, IReadOnlyList<XObject> children,
        bool isOpaque = false, string? rawText = null, bool isReference = false)
    {
        Template = template;
        TemplateGuid = templateGuid;
        Name = name;
        Values = values;
        Children = children;
        IsOpaque = isOpaque;
        RawText = rawText;
        IsReference = isReference;
    }

    internal static XObject Reference(string name, Guid guid) =>
        new("", Guid.Empty, name, [], [], isReference: true) { ObjectGuid = guid };

    public string Template { get; }
    public Guid TemplateGuid { get; }
    public string Name { get; }
    public IReadOnlyList<XValue> Values { get; }
    public IReadOnlyList<XObject> Children { get; }
    public bool IsOpaque { get; }
    public string? RawText { get; }
    public bool IsReference { get; }
    public XObject? Target { get; internal set; }

    /// <summary>The instance GUID the file gave the object or the reference (empty when none).</summary>
    public Guid ObjectGuid { get; internal init; }

    /// <summary>A reference's candidates (see remarks); empty for a data object.</summary>
    public IReadOnlyList<XObject> Candidates { get; internal set; } = [];

    /// <summary>The child templates a data object's template restricts it to, when its list is closed and not empty;
    /// null otherwise (open, or no list). Used to resolve its references.</summary>
    internal IReadOnlyList<string>? AllowedChildren { get; init; }

    public XObject? Resolved => IsReference ? Target : this;

    /// <summary>A reference's first candidate of <paramref name="template"/> (ignoring case), or null; for a data
    /// object, itself when it is of that template.</summary>
    public XObject? ResolveAs(string template)
    {
        if (!IsReference)
            return string.Equals(Template, template, StringComparison.OrdinalIgnoreCase) ? this : null;
        foreach (var c in Candidates)
            if (string.Equals(c.Template, template, StringComparison.OrdinalIgnoreCase))
                return c;
        return null;
    }

    /// <summary>A member by name (exact, else ignoring case), or <see cref="XValue.Missing"/>.</summary>
    public XValue this[string member] => XValue.Find(Values, member);

    public override string ToString() =>
        IsReference ? $"{{ {Name} }}" : $"{Template}{(Name.Length > 0 ? " " + Name : "")}{(IsOpaque ? " (opaque)" : "")}";
}

/// <summary>Number helpers shared by the tokenizers and values.</summary>
internal static class XNumbers
{
    /// <summary>A double truncated toward zero to a long, saturating (NaN gives 0).</summary>
    public static long Truncate(double value) =>
        double.IsNaN(value) ? 0 : value >= 9.2233720368547758E18 ? long.MaxValue : value <= -9.2233720368547758E18 ? long.MinValue : (long)value;
}

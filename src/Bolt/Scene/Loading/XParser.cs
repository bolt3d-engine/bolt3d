namespace Bolt.Scene.Loading;

/// <summary>
/// Reads templates and data objects from the tokens of either form. A data object's members are filled from the value
/// tokens in order, separators ignored: the template says how many values each member takes (an array's count comes
/// from an earlier member), so the text form's <c>;</c> and <c>,</c> are not needed to place them, as the binary form
/// carries none. This is what makes exporters' loose text acceptable: missing final separators, doubled ones, values
/// spread over lines in any way.
/// </summary>
/// <remarks>
/// <para>Tolerance, as DirectX's own parser was tolerant of the corpus files: template names match ignoring case when
/// no exact match exists; values left over after the last member are ignored (room.X and 747.X write MeshFaceWraps
/// with one Boolean2d per face, though the template holds one); restrictions on child objects are not enforced; an
/// object of an unknown template is kept opaque instead of failing the file.</para>
/// <para>Safety: every array element must consume at least one value token, and every token takes bytes of the file,
/// so no count can make the parser loop or allocate beyond what the file holds; lists start with a capacity of at
/// most <see cref="InitialCapacity"/>. Objects nest at most <see cref="MaxObjectDepth"/> deep and template members at
/// most <see cref="MaxStructDepth"/> deep; the braces of an opaque text object are skipped without recursion.</para>
/// <para>Templates can multiply values without tokens: a "diamond" (T1 holds two T2, T2 two T3...) makes 2^n values
/// of one object, and a template of many empty arrays used as an array element makes thousands of values per token.
/// So each template's shape (the number of values one of its data objects makes when its variable arrays hold one
/// element, and its nesting height) is computed once and memoised (forgotten when a template is declared under a
/// name a shape looked up); a template whose shape exceeds <see cref="MaxTemplateValues"/> values or
/// <see cref="MaxStructDepth"/> levels, contains itself or names an unknown type is unreadable and its objects
/// opaque. Computing shapes is capped at <see cref="MaxShapeWork"/> member visits per file, and the values made at
/// <see cref="ValueAllowance"/> plus <see cref="ValuesPerToken"/> per value token read: beyond either the file is
/// refused.</para>
/// </remarks>
internal sealed class XParser
{
    public const int MaxObjectDepth = 256;
    public const int MaxStructDepth = 32;
    const int InitialCapacity = 1024;
    public const long MaxTemplateValues = 65_536;
    public const long MaxShapeWork = 1 << 24;
    public const long ValueAllowance = 16_384;
    public const long ValuesPerToken = 8;

    readonly XTokenizer _tokens;
    readonly bool _binary;
    readonly Dictionary<string, XTemplate> _exact = new(StringComparer.Ordinal);
    readonly Dictionary<string, XTemplate> _loose = new(StringComparer.OrdinalIgnoreCase);
    long _valuesRead;
    long _valuesMade;
    long _shapeWork;

    // Template shapes (see remarks). Values < 0: unreadable (Unreadable is permanent while the names it looked up keep
    // their templates; TooDeep holds only from where it was reached and is never memoised).
    const long Unreadable = -1, TooDeep = -2;
    readonly Dictionary<XTemplate, (long Values, int Height)> _shapes = [];
    readonly HashSet<string> _shapeNames = new(StringComparer.OrdinalIgnoreCase);
    readonly Dictionary<XTemplate, bool> _readable = [];

    public XParser(XTokenizer tokens, IReadOnlyDictionary<string, XTemplate> builtIn)
    {
        _tokens = tokens;
        _binary = tokens is XBinaryTokenizer;
        foreach (var t in builtIn.Values)
            Register(t);
    }

    public List<XObject> Objects { get; } = [];

    /// <summary>The templates the file declared, in order.</summary>
    public List<XTemplate> Declared { get; } = [];

    void Register(XTemplate template)
    {
        _exact[template.Name] = template;
        _loose[template.Name] = template;
        if (_shapeNames.Contains(template.Name))
        {
            _shapes.Clear();
            _shapeNames.Clear();
            _readable.Clear();
        }
    }

    XTemplate? Lookup(string name) =>
        _exact.TryGetValue(name, out var t) ? t : _loose.TryGetValue(name, out t) ? t : null;

    public void Run()
    {
        while (true)
        {
            var token = _tokens.Next();
            if (token.Kind == XTokenKind.End)
                return;
            // zenith/scare's crate.x and level.x end with one '}' too many (their exporter closed the root frame
            // twice); Blitz3D loaded them, so a stray '}' between top-level objects is ignored.
            if (token.IsSeparator || token.Kind == XTokenKind.CBrace)
                continue;
            if (token.IsName("template"))
                ReadTemplate();
            else if (token.Kind == XTokenKind.Name)
                Objects.Add(ReadObject(token, 1));
            else if (token.Kind == XTokenKind.OBrace)
                ReadReference(token);
            else
                throw _tokens.Error(token, $"expected a template or a data object, found {token}");
        }
    }

    XToken Expect(XTokenKind kind, string what)
    {
        var token = _tokens.Next();
        if (token.Kind != kind)
            throw _tokens.Error(token, $"expected {what}, found {token}");
        return token;
    }

    // ---------------------------------------------------------------- templates

    void ReadTemplate()
    {
        var name = Expect(XTokenKind.Name, "a template name").Text!;
        Expect(XTokenKind.OBrace, "'{' after template " + name);
        var guid = _tokens.Peek().Kind == XTokenKind.Guid ? _tokens.Next().Guid : Guid.Empty;
        var members = new List<XMember>();
        var restrictions = new List<string>();
        var open = false;
        while (true)
        {
            var token = _tokens.Next();
            if (token.Kind == XTokenKind.CBrace)
                break;
            if (token.IsSeparator)
                continue;
            if (token.Kind == XTokenKind.OBracket)
            {
                open |= ReadRestrictions(restrictions);
                continue;
            }
            if (token.Kind != XTokenKind.Name)
                throw _tokens.Error(token, $"expected a member of template {name}, found {token}");
            var isArray = token.IsName("array");
            if (isArray)
                token = Expect(XTokenKind.Name, "the type of an array member of template " + name);
            var type = XTemplate.Primitives.ContainsKey(token.Text!) ? token.Text!.ToUpperInvariant() : token.Text!;
            var memberName = _tokens.Peek().Kind == XTokenKind.Name ? _tokens.Next().Text! : "";
            var dimensions = new List<XDimension>();
            while (isArray && _tokens.Peek().Kind == XTokenKind.OBracket)
            {
                _tokens.Next();
                var size = _tokens.Next();
                if (size.Kind == XTokenKind.Integer && size.Integer is >= 0 and <= int.MaxValue)
                    dimensions.Add(new XDimension((int)size.Integer, null));
                else if (size.Kind == XTokenKind.Name)
                    dimensions.Add(new XDimension(0, size.Text));
                else
                    throw _tokens.Error(size, $"bad array size {size} in template {name}");
                Expect(XTokenKind.CBracket, "']'");
            }
            if (isArray && dimensions.Count == 0)
                throw _tokens.Error(token, $"array member {memberName} of template {name} has no size");
            members.Add(new XMember(type, memberName, dimensions));
        }
        var template = new XTemplate(name, guid, members, open, restrictions);
        Declared.Add(template);
        Register(template);
    }

    /// <summary>After '[': <c>...</c> (true: open) or template names with optional GUIDs, up to ']'.</summary>
    bool ReadRestrictions(List<string> restrictions)
    {
        var open = false;
        while (true)
        {
            var token = _tokens.Next();
            switch (token.Kind)
            {
                case XTokenKind.CBracket:
                    return open;
                case XTokenKind.Dot:
                    open = true;
                    break;
                case XTokenKind.Name when token.Text!.Trim('.').Length == 0:
                    open = true;
                    break;
                case XTokenKind.Name:
                    restrictions.Add(token.Text!);
                    break;
                case XTokenKind.Guid or XTokenKind.Comma or XTokenKind.Semicolon:
                    break;
                default:
                    throw _tokens.Error(token, $"expected a template name or ']', found {token}");
            }
        }
    }

    /// <summary>Whether data of this template can be read: every member type is known, no template contains itself
    /// (directly or through others), the nesting is at most <see cref="MaxStructDepth"/> deep and one object makes at
    /// most <see cref="MaxTemplateValues"/> values (variable arrays counted with one element).
    /// Remembered per template (a walk from the top that finds it too deep is not memoised by <see cref="Shape"/>,
    /// whose answers hold from any depth), and forgotten with the shapes.</summary>
    bool IsReadable(XTemplate template)
    {
        if (!_readable.TryGetValue(template, out var readable))
        {
            readable = Shape(template, 0, []).Values is >= 0 and <= MaxTemplateValues;
            _readable[template] = readable;
        }
        return readable;
    }

    /// <summary>The number of values one object of <paramref name="template"/> makes (itself included, saturating just
    /// above <see cref="MaxTemplateValues"/>) and its nesting height, reached at <paramref name="depth"/>; or
    /// <see cref="Unreadable"/> / <see cref="TooDeep"/>. A failure returns at once without visiting further members,
    /// so a failing walk costs at most its depth; a successful one memoises every template it visited.</summary>
    (long Values, int Height) Shape(XTemplate template, int depth, HashSet<XTemplate> path)
    {
        if (_shapes.TryGetValue(template, out var known))
            return known.Values >= 0 && depth + known.Height > MaxStructDepth ? (TooDeep, 0) : known;
        if (depth >= MaxStructDepth)
            return (TooDeep, 0);
        if (!path.Add(template))
            return (Unreadable, 0);   // a cycle: every template on the path contains it (memoised below as it unwinds)
        long values = 1;
        var height = 1;
        foreach (var m in template.Members)
        {
            if (++_shapeWork > MaxShapeWork)
                throw new XFormatException("the file's templates are too complex to read");
            long element = 1;
            if (!XTemplate.Primitives.ContainsKey(m.Type))
            {
                _shapeNames.Add(m.Type);
                var (inner, innerHeight) = Lookup(m.Type) is { } t ? Shape(t, depth + 1, path) : (Unreadable, 0);
                if (inner < 0)
                {
                    path.Remove(template);
                    if (inner == Unreadable)
                        _shapes[template] = (Unreadable, 0);
                    return (inner, 0);
                }
                element = inner;
                height = Math.Max(height, innerHeight + 1);
            }
            if (m.IsArray)
            {
                long count = 1;
                foreach (var d in m.Dimensions)
                    if (d.Member is null)
                        count = SaturatingMultiply(count, d.Size);
                element = SaturatingMultiply(count, element) + 1;   // the elements and the array value itself
            }
            values = Math.Min(values + Math.Min(element, MaxTemplateValues + 1), MaxTemplateValues + 1);
        }
        path.Remove(template);
        _shapes[template] = (values, height);
        return (values, height);
    }

    static long SaturatingMultiply(long a, long b) =>
        a == 0 || b == 0 ? 0 : a > (MaxTemplateValues + 1) / b ? MaxTemplateValues + 1 : Math.Min(a * b, MaxTemplateValues + 1);

    /// <summary>Counts one value made; refuses the file beyond the allowance (see remarks).</summary>
    void Made()
    {
        if (++_valuesMade > ValueAllowance + ValuesPerToken * _valuesRead)
            throw _tokens.Error(_tokens.Peek(), "the file's templates make too many values for the values it holds");
    }

    // ---------------------------------------------------------------- data objects

    /// <summary>After the template name: [instance name] '{' [GUID] members children '}'.</summary>
    XObject ReadObject(XToken templateToken, int depth)
    {
        if (depth > MaxObjectDepth)
            throw _tokens.Error(templateToken, $"objects nested too deep (more than {MaxObjectDepth})");
        System.Runtime.CompilerServices.RuntimeHelpers.EnsureSufficientExecutionStack();
        var templateName = templateToken.Text!;
        var name = "";
        var token = _tokens.Next();
        if (token.Kind is XTokenKind.Name or XTokenKind.Integer or XTokenKind.Float)
        {
            name = _tokens.TextOf(token);
            token = _tokens.Next();
        }
        var guid = Guid.Empty;
        if (token.Kind == XTokenKind.Guid)
        {
            guid = token.Guid;
            token = _tokens.Next();
        }
        if (token.Kind != XTokenKind.OBrace)
            throw _tokens.Error(token, $"expected '{{' after {templateName} {name}, found {token}");
        var open = token;
        if (_tokens.Peek().Kind == XTokenKind.Guid)
            guid = _tokens.Next().Guid;

        var template = Lookup(templateName);
        if (template is null || !IsReadable(template))
            return _binary ? ReadOpaqueBinary(templateName, name, open, depth, guid) : ReadOpaqueText(templateName, name, open, guid);

        var values = ReadMembers(template);
        var children = new List<XObject>();
        while (true)
        {
            token = _tokens.Next();
            switch (token.Kind)
            {
                case XTokenKind.CBrace:
                    return new XObject(template.Name, template.Guid, name, values, children) { ObjectGuid = guid };
                case XTokenKind.Name:
                    children.Add(ReadObject(token, depth + 1));
                    break;
                case XTokenKind.OBrace:
                    children.Add(ReadReference(token));
                    break;
                case XTokenKind.Integer or XTokenKind.Float or XTokenKind.String:
                    break; // values beyond the template (see remarks)
                case XTokenKind.Semicolon or XTokenKind.Comma or XTokenKind.Guid:
                    break;
                case XTokenKind.End:
                    throw _tokens.Error(token, $"unexpected end of file in {templateName} {name} begun at {_tokens.Where(open)}");
                default:
                    throw _tokens.Error(token, $"unexpected {token} in {templateName} {name}");
            }
        }
    }

    /// <summary>After '{': name [GUID] '}', or GUID '}'.</summary>
    XObject ReadReference(XToken open)
    {
        var token = _tokens.Next();
        var name = "";
        if (token.Kind is XTokenKind.Name or XTokenKind.Integer or XTokenKind.Float)
        {
            name = _tokens.TextOf(token);
            token = _tokens.Next();
        }
        var guid = Guid.Empty;
        if (token.Kind == XTokenKind.Guid)
        {
            guid = token.Guid;
            token = _tokens.Next();
        }
        if (token.Kind != XTokenKind.CBrace)
            throw _tokens.Error(token, $"expected '}}' to close the reference begun at {_tokens.Where(open)}, found {token}");
        return XObject.Reference(name, guid);
    }

    XObject ReadOpaqueText(string templateName, string name, XToken open, Guid guid)
    {
        var depth = 1;
        while (true)
        {
            var token = _tokens.Next();
            if (token.Kind == XTokenKind.OBrace)
                depth++;
            else if (token.Kind == XTokenKind.CBrace && --depth == 0)
                return new XObject(templateName, Guid.Empty, name, [], [], isOpaque: true,
                    rawText: _tokens.Slice(open.Start + 1, token.Start)) { ObjectGuid = guid };
            else if (token.Kind == XTokenKind.End)
                throw _tokens.Error(token, $"unexpected end of file in {templateName} {name} begun at {_tokens.Where(open)}");
        }
    }

    XObject ReadOpaqueBinary(string templateName, string name, XToken open, int depth, Guid guid)
    {
        var values = new List<XValue>();
        var children = new List<XObject>();
        while (true)
        {
            var token = _tokens.Next();
            switch (token.Kind)
            {
                case XTokenKind.CBrace:
                    return new XObject(templateName, Guid.Empty, name, values, children, isOpaque: true) { ObjectGuid = guid };
                case XTokenKind.Integer:
                    _valuesRead++;
                    Made();
                    values.Add(XValue.OfInteger("", "", token.Integer));
                    break;
                case XTokenKind.Float:
                    _valuesRead++;
                    Made();
                    values.Add(XValue.OfFloat("", "", token.Float));
                    break;
                case XTokenKind.String:
                    _valuesRead++;
                    Made();
                    values.Add(XValue.OfString("", "", token.Text!));
                    break;
                case XTokenKind.Name:
                    children.Add(ReadObject(token, depth + 1));
                    break;
                case XTokenKind.OBrace:
                    children.Add(ReadReference(token));
                    break;
                case XTokenKind.End:
                    throw _tokens.Error(token, $"unexpected end of file in {templateName} {name} begun at {_tokens.Where(open)}");
                default:
                    break;
            }
        }
    }

    // ---------------------------------------------------------------- members

    List<XValue> ReadMembers(XTemplate template)
    {
        var values = new List<XValue>(template.Members.Count);
        foreach (var member in template.Members)
        {
            if (!member.IsArray)
            {
                values.Add(ReadSingle(member.Type, member.Name, template));
                continue;
            }
            var count = 1L;
            foreach (var d in member.Dimensions)
            {
                long size = d.Size;
                if (d.Member is { } sizeName)
                {
                    var holder = XValue.Find(values, sizeName);
                    if (holder.Kind != XValueKind.Integer)
                        throw _tokens.Error(_tokens.Peek(), $"array {member.Name} of {template.Name} is sized by {sizeName}, which is not an earlier integer member");
                    size = holder.Integer;
                }
                // each factor first: a 64-bit size (ULONGLONG) times the count so far could wrap around
                if (size < 0 || size > int.MaxValue || (count *= size) > int.MaxValue)
                    throw _tokens.Error(_tokens.Peek(), $"array {member.Name} of {template.Name} is too large ({size} elements)");
            }
            Made();
            var elements = new List<XValue>((int)Math.Min(count, InitialCapacity));
            for (var i = 0; i < count; i++)
            {
                var before = _valuesRead;
                elements.Add(ReadSingle(member.Type, "", template));
                if (_valuesRead == before)
                    throw _tokens.Error(_tokens.Peek(), $"array {member.Name} of {template.Name} has elements without values");
            }
            var elementType = XTemplate.Primitives.ContainsKey(member.Type) ? member.Type : Lookup(member.Type)!.Name;
            values.Add(XValue.OfArray(member.Name, elementType, elements));
        }
        return values;
    }

    XValue ReadSingle(string type, string name, XTemplate owner)
    {
        if (!XTemplate.Primitives.TryGetValue(type, out var kind))
        {
            // IsReadable checked the type exists, the nesting is finite and shallow, and the expansion small.
            var inner = Lookup(type)!;
            Made();
            return XValue.OfStruct(name, inner.Name, ReadMembers(inner));
        }

        var token = _tokens.Next();
        while (token.IsSeparator)
            token = _tokens.Next();
        if (!token.IsValue)
            throw token.Kind == XTokenKind.End
                ? _tokens.Error(token, $"unexpected end of file in member {name} of {owner.Name}")
                : _tokens.Error(token, $"expected a value for member {name} of {owner.Name}, found {token}");
        _valuesRead++;
        Made();
        switch (kind)
        {
            case XValueKind.Integer when token.Kind != XTokenKind.String:
                return XValue.OfInteger(name, type, AsType(type, token.Integer));
            case XValueKind.Float when token.Kind != XTokenKind.String:
                return XValue.OfFloat(name, type, token.Float);
            case XValueKind.String when token.Kind == XTokenKind.String:
                return XValue.OfString(name, type, token.Text!);
            default:
                throw _tokens.Error(token, $"expected a {type} for member {name} of {owner.Name}, found {token}");
        }
    }

    /// <summary>An integer as its type holds it (the binary form's lists hold DWORDs; a text file may write -1 for a
    /// DWORD).</summary>
    static long AsType(string type, long value) => type switch
    {
        "WORD" => (ushort)value,
        "SWORD" => (short)value,
        "DWORD" => (uint)value,
        "SDWORD" => (int)value,
        "CHAR" => (sbyte)value,
        "UCHAR" or "BYTE" => (byte)value,
        _ => value,
    };
}

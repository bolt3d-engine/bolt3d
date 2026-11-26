using System.Text;

namespace Bolt.Scene.Loading;

/// <summary>
/// A DirectX <c>.x</c> file read into a generic object tree: what Blitz3D's loader_x.cpp got from DirectX's own
/// parser (<c>IDirectXFileEnumObject</c>, <c>IDirectXFileData</c>), so that the loader can walk the same things: each
/// object's template, instance name, member data in declaration order with types, and children (nested objects and
/// references by name, resolved). Text and binary forms, versions 0302 and 0303, 32- or 64-bit floats as the header
/// says; compressed files (<c>tzip</c>, <c>bzip</c>) are refused.
/// </summary>
/// <remarks>
/// <para>Templates: the built-in set (<see cref="XTemplate.BuiltIn"/>, DirectX's <c>D3DRM_XTEMPLATES</c>) plus those
/// the file declares (<see cref="Templates"/>), which add to or replace built-in ones from where they are declared.</para>
/// <para>References resolve by name to an object anywhere in the file, before or after the reference. Names are not
/// unique in real files: 747.X calls a Material, a Frame and a Mesh all <c>x3dc_2</c>, and refers to the material
/// from a MeshMaterialList and to the frame from an Animation. So a reference inside a template with a closed
/// restriction list resolves to the first object of that name of an allowed template, otherwise to the first of that
/// name; <see cref="XObject.ResolveAs"/> and <see cref="XObject.Candidates"/> give the others.</para>
/// <para>Hostile files (truncated, huge counts, deep nesting, garbage) give null and an error naming the line or
/// offset; no exception leaves <see cref="Parse"/> (see <see cref="XParser"/> for the limits).</para>
/// </remarks>
internal sealed class XFile
{
    XFile(string version, bool isBinary, int floatSize, IReadOnlyList<XObject> objects, IReadOnlyList<XTemplate> templates)
    {
        Version = version;
        IsBinary = isBinary;
        FloatSize = floatSize;
        Objects = objects;
        Templates = templates;
    }

    /// <summary>"0302", "0303"... as the header writes it.</summary>
    public string Version { get; }

    public bool IsBinary { get; }

    /// <summary>32 or 64.</summary>
    public int FloatSize { get; }

    /// <summary>The top-level data objects, in file order.</summary>
    public IReadOnlyList<XObject> Objects { get; }

    /// <summary>The templates the file declares, in order.</summary>
    public IReadOnlyList<XTemplate> Templates { get; }

    /// <summary>Every data object (not references), depth first in file order.</summary>
    public IEnumerable<XObject> AllObjects()
    {
        var stack = new Stack<XObject>();
        for (var i = Objects.Count - 1; i >= 0; i--)
            stack.Push(Objects[i]);
        while (stack.Count > 0)
        {
            var o = stack.Pop();
            yield return o;
            for (var i = o.Children.Count - 1; i >= 0; i--)
                if (!o.Children[i].IsReference)
                    stack.Push(o.Children[i]);
        }
    }

    /// <summary>Every data object with this instance name, in file order.</summary>
    public IEnumerable<XObject> ObjectsNamed(string name) => AllObjects().Where(o => o.Name == name);

    public const string CompressedError = "compressed .x files are not supported";

    /// <summary>The file, or null with <paramref name="error"/> saying why (naming the line or offset).</summary>
    public static XFile? Parse(ReadOnlySpan<byte> data, out string? error)
    {
        try
        {
            var file = Read(data.ToArray());
            error = null;
            return file;
        }
        catch (XFormatException e)
        {
            error = e.Message;
            return null;
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            // A bug, not a file error: still no exception for the caller (the loader returns nothing).
            error = $"internal error reading the .x file: {e.GetType().Name}: {e.Message}";
            return null;
        }
    }

    static XFile Read(byte[] data)
    {
        if (data.Length < 16)
            throw new XFormatException("not an .x file: the header is shorter than 16 bytes");
        var header = Encoding.ASCII.GetString(data, 0, 16);
        if (!header.StartsWith("xof ", StringComparison.Ordinal))
            throw new XFormatException("not an .x file: the header does not start with 'xof '");
        var version = header[4..8];
        if (!version.All(char.IsAsciiDigit))
            throw new XFormatException($"bad version '{version}' in the header");
        var format = header[8..12];
        if (format is "tzip" or "bzip")
            throw new XFormatException(CompressedError);
        if (format is not ("txt " or "bin "))
            throw new XFormatException($"unknown format '{format}' in the header");
        var floatSize = header[12..16] switch
        {
            "0032" => 32,
            "0064" => 64,
            var other => throw new XFormatException($"bad float size '{other}' in the header"),
        };

        var binary = format == "bin ";
        XTokenizer tokens = binary ? new XBinaryTokenizer(data, 16, floatSize) : new XTextTokenizer(data, 16);
        var parser = new XParser(tokens, XTemplate.BuiltIn);
        parser.Run();
        var file = new XFile(version, binary, floatSize, parser.Objects, parser.Declared);
        file.ResolveReferences();
        return file;
    }

    /// <summary>Resolves every reference (see <see cref="XObject"/>): candidates by exact name, else by name ignoring
    /// case, or by GUID for a reference without a name; the target is the first candidate of a template the parent
    /// allows (a closed restriction list), else the first candidate.</summary>
    void ResolveReferences()
    {
        var exact = new Dictionary<string, List<XObject>>(StringComparer.Ordinal);
        var loose = new Dictionary<string, List<XObject>>(StringComparer.OrdinalIgnoreCase);
        var byGuid = new Dictionary<Guid, List<XObject>>();
        static void Add<TKey>(Dictionary<TKey, List<XObject>> map, TKey key, XObject o) where TKey : notnull
        {
            if (!map.TryGetValue(key, out var list))
                map[key] = list = [];
            list.Add(o);
        }
        foreach (var o in AllObjects())
        {
            if (o.Name.Length > 0)
            {
                Add(exact, o.Name, o);
                Add(loose, o.Name, o);
            }
            if (o.ObjectGuid != Guid.Empty)
                Add(byGuid, o.ObjectGuid, o);
        }
        foreach (var o in AllObjects())
            foreach (var c in o.Children)
            {
                if (!c.IsReference)
                    continue;
                var candidates = c.Name.Length > 0
                    ? exact.GetValueOrDefault(c.Name) ?? loose.GetValueOrDefault(c.Name)
                    : c.ObjectGuid != Guid.Empty ? byGuid.GetValueOrDefault(c.ObjectGuid) : null;
                if (candidates is null)
                    continue;
                c.Candidates = candidates;
                c.Target = o.AllowedChildren is { } allowed
                    ? candidates.FirstOrDefault(x => allowed.Contains(x.Template, StringComparer.OrdinalIgnoreCase)) ?? candidates[0]
                    : candidates[0];
            }
    }
}

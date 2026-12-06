using System.Buffers.Binary;
using System.Text.Json;
using static Bolt.Scene.Loading.GltfNames;

namespace Bolt.Scene.Loading;

/// <summary>
/// Checks a glTF file's JSON before the glTF library sees it, with the framework's own <see cref="JsonDocument"/>:
/// the counts and the node graph that, left to the library, could exhaust its stack or memory.
/// </summary>
/// <remarks>
/// <para>A stack overflow cannot be caught and would end the host, so the limits that guard against one must not depend
/// on how the library walks the file: here the node graph is walked without recursion, and the JSON parser's own depth
/// limit (64 by default) refuses deeply nested JSON. Nothing is decoded: no buffer, no accessor, no image.</para>
/// <para>The JSON is the whole file for a <c>.gltf</c> (a UTF-8 byte order mark skipped), or the first chunk of a
/// file starting with the GLB magic, after its header is checked: version <see cref="GltfNames.GlbVersion"/>, a
/// declared length not above the file's, a first chunk of type JSON lying inside that length.</para>
/// <para>Refused, with a sentence saying why: JSON that does not parse, is not an object, repeats a key within an
/// object (the library joins repeated lists, so the checks would see only part of them) or holds a string that is
/// not valid text; more than
/// <see cref="GltfLimits.MaxNodes"/> nodes; a child index out of range or not a number; a node with two parents; a
/// cycle; nodes nested deeper than <see cref="GltfLimits.MaxDepth"/>; an accessor whose count is negative or not a
/// whole number, or which has no buffer view (a non-negative whole number) and more than <see cref="GltfLimits.MaxUnbackedAccessorElements"/>
/// elements (the library would allocate them from the count alone); a required extension other than
/// <see cref="GltfNames.KhrMaterialsUnlit"/>. Anything else is left to the library and the loader.</para>
/// </remarks>
internal static class GltfPrecheck
{
    // the GLB header: magic, version, total length; then the first chunk's header: length, type; all 32-bit
    const int GlbVersionAt = 4, GlbLengthAt = 8, GlbHeaderBytes = 12;
    const int GlbChunkTypeAt = 4, GlbChunkHeaderBytes = 8;

    /// <summary>The UTF-8 byte order mark, skipped at the start of the JSON.</summary>
    internal static ReadOnlySpan<byte> ByteOrderMark => [0xEF, 0xBB, 0xBF];

    /// <summary>Whether <paramref name="file"/> is a <c>.glb</c> container: it starts with the GLB magic, whatever its
    /// name says (the library tells the two apart the same way). Anything else is read as JSON.</summary>
    internal static bool IsGlb(ReadOnlySpan<byte> file) =>
        file.Length >= sizeof(uint) && BinaryPrimitives.ReadUInt32LittleEndian(file) == GlbMagic;

    /// <summary>A node's depth while the walk up from it is still under way (<see cref="CheckGraph"/>).</summary>
    const int OnPath = -1;

    /// <summary>True when <paramref name="file"/> may go to the library; otherwise false and the reason in
    /// <paramref name="problem"/>.</summary>
    public static bool Check(byte[] file, out string? problem)
    {
        problem = FindJson(file, out var json) ?? CheckJson(json);
        return problem is null;
    }

    /// <summary>The names (URIs as the file writes them) that the file's images give and none of its buffers: the
    /// files a read that wants no image need not open (<see cref="LoadHints.AnimationOnly"/>). Empty when the JSON
    /// cannot be found or read, which <see cref="Check"/> refuses first.</summary>
    public static HashSet<string> ImageOnlyUris(byte[] file)
    {
        var names = new HashSet<string>(StringComparer.Ordinal);
        if (FindJson(file, out var json) is not null)
            return names;
        try
        {
            using var document = JsonDocument.Parse(json, new JsonDocumentOptions { AllowDuplicateProperties = false });
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
                return names;
            foreach (var uri in UrisOf(root, Images)) names.Add(uri);
            foreach (var uri in UrisOf(root, Buffers)) names.Remove(uri);
        }
        catch (Exception e) when (e is JsonException or InvalidOperationException)
        {
            names.Clear();
        }
        return names;
    }

    /// <summary>The <c>uri</c> of every entry of the list <paramref name="list"/> that has one.</summary>
    static IEnumerable<string> UrisOf(JsonElement root, string list)
    {
        if (!root.TryGetProperty(list, out var items) || items.ValueKind != JsonValueKind.Array)
            yield break;
        foreach (var item in items.EnumerateArray())
            if (item.ValueKind == JsonValueKind.Object && item.TryGetProperty(ResourceUri, out var uri) && uri.ValueKind == JsonValueKind.String)
                yield return uri.GetString()!;
    }

    /// <summary>The JSON of the file in <paramref name="json"/>, or why it cannot be found.</summary>
    static string? FindJson(byte[] file, out ReadOnlyMemory<byte> json)
    {
        json = file;
        if (IsGlb(file))
        {
            if (file.Length < GlbHeaderBytes + GlbChunkHeaderBytes)
                return "the .glb file is shorter than its headers";
            var version = BinaryPrimitives.ReadUInt32LittleEndian(file.AsSpan(GlbVersionAt));
            if (version != GlbVersion)
                return $"the .glb file is version {version}; only version {GlbVersion} is read";
            var declared = BinaryPrimitives.ReadUInt32LittleEndian(file.AsSpan(GlbLengthAt));
            if (declared > file.Length)
                return $"the .glb file says it is {declared} bytes long but has {file.Length}";
            var length = BinaryPrimitives.ReadUInt32LittleEndian(file.AsSpan(GlbHeaderBytes));
            if (BinaryPrimitives.ReadUInt32LittleEndian(file.AsSpan(GlbHeaderBytes + GlbChunkTypeAt)) != GlbChunkJson)
                return "the .glb file's first chunk is not its JSON";
            if (GlbHeaderBytes + GlbChunkHeaderBytes + (long)length > declared)
                return $"the .glb file's JSON chunk of {length} bytes runs past the end of the file";
            json = file.AsMemory(GlbHeaderBytes + GlbChunkHeaderBytes, (int)length);
        }
        if (json.Span.StartsWith(ByteOrderMark))
            json = json[ByteOrderMark.Length..];
        return null;
    }

    static string? CheckJson(ReadOnlyMemory<byte> json)
    {
        try
        {
            // duplicate keys refused: the library would join two "nodes" lists that the checks here would see one of
            using var document = JsonDocument.Parse(json, new JsonDocumentOptions { AllowDuplicateProperties = false });
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
                return "the file's JSON is not an object";
            return CheckGraph(root) ?? CheckAccessors(root) ?? CheckExtensions(root);
        }
        catch (JsonException e)
        {
            return "the file is not valid JSON (" + e.Message + ")";
        }
        catch (InvalidOperationException)
        {
            // a string the parser let through that is not text: invalid UTF-8 or a lone surrogate escape
            return "the file's JSON holds a string that is not valid text";
        }
    }

    /// <summary>The node count, the child lists, and the graph they make: a forest no deeper than
    /// <see cref="GltfLimits.MaxDepth"/>. Walked from each node up through its one parent, each node once.</summary>
    static string? CheckGraph(JsonElement root)
    {
        if (!root.TryGetProperty(Nodes, out var nodes))
            return null;
        if (nodes.ValueKind != JsonValueKind.Array)
            return "the file's nodes are not a list";
        var count = nodes.GetArrayLength();
        if (count > GltfLimits.MaxNodes)
            return $"the file has {count} nodes, more than the {GltfLimits.MaxNodes} read";

        var parent = new int[count];
        Array.Fill(parent, -1);
        var index = 0;
        foreach (var node in nodes.EnumerateArray())
        {
            if (node.ValueKind != JsonValueKind.Object)
                return $"node {index} is not an object";
            if (node.TryGetProperty(Children, out var children))
            {
                if (children.ValueKind != JsonValueKind.Array)
                    return $"the children of node {index} are not a list";
                foreach (var child in children.EnumerateArray())
                {
                    if (child.ValueKind != JsonValueKind.Number || !child.TryGetInt32(out var c))
                        return $"node {index} has a child that is not a node number";
                    if (c < 0 || c >= count)
                        return $"node {index} has child {c}, but the file has {count} nodes";
                    if (parent[c] >= 0)
                        return $"node {c} is a child of both node {parent[c]} and node {index}";
                    parent[c] = index;
                }
            }
            index++;
        }

        // depth[n]: 0 not walked yet, OnPath on the current walk, otherwise its depth (a root is 1)
        var depth = new int[count];
        var path = new List<int>();
        for (var n = 0; n < count; n++)
        {
            path.Clear();
            var m = n;
            while (m >= 0 && depth[m] <= 0)
            {
                if (depth[m] == OnPath)
                    return $"node {m} is its own ancestor";
                depth[m] = OnPath;
                path.Add(m);
                m = parent[m];
            }
            var d = m < 0 ? 0 : depth[m];
            for (var i = path.Count - 1; i >= 0; i--)
            {
                if (++d > GltfLimits.MaxDepth)
                    return $"the nodes are nested more than {GltfLimits.MaxDepth} deep";
                depth[path[i]] = d;
            }
        }
        return null;
    }

    static string? CheckAccessors(JsonElement root)
    {
        if (!root.TryGetProperty(Accessors, out var accessors))
            return null;
        if (accessors.ValueKind != JsonValueKind.Array)
            return "the file's accessors are not a list";
        var index = 0;
        foreach (var accessor in accessors.EnumerateArray())
        {
            if (accessor.ValueKind != JsonValueKind.Object)
                return $"accessor {index} is not an object";
            if (accessor.TryGetProperty(Count, out var count))
            {
                if (count.ValueKind != JsonValueKind.Number || !count.TryGetInt64(out var elements))
                    return $"the count of accessor {index} is not a whole number";
                if (elements < 0)
                    return $"accessor {index} has a negative count ({elements})";
                var backed = accessor.TryGetProperty(BufferView, out var view) && view.ValueKind == JsonValueKind.Number
                             && view.TryGetInt32(out var viewIndex) && viewIndex >= 0;
                if (!backed && elements > GltfLimits.MaxUnbackedAccessorElements)
                    return $"accessor {index} has {elements} elements and no buffer view, more than the "
                        + $"{GltfLimits.MaxUnbackedAccessorElements} read";
            }
            index++;
        }
        return null;
    }

    static string? CheckExtensions(JsonElement root)
    {
        if (!root.TryGetProperty(ExtensionsRequired, out var required))
            return null;
        if (required.ValueKind != JsonValueKind.Array)
            return "the file's required extensions are not a list";
        foreach (var extension in required.EnumerateArray())
        {
            if (extension.ValueKind != JsonValueKind.String)
                return "the file requires an extension that is not a name";
            if (!extension.ValueEquals(KhrMaterialsUnlit))
                return $"the file requires the glTF extension {GltfLoader.Short(extension.GetString() ?? "")}, which is not supported";
        }
        return null;
    }
}

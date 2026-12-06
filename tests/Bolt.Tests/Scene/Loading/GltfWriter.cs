using System.Buffers.Binary;
using System.IO.Compression;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json.Nodes;

namespace Bolt.Tests.Scene.Loading;

/// <summary>
/// Writes glTF 2.0 files (test only): the document as a <see cref="JsonObject"/> (<see cref="Json"/>, open for tests
/// that break the file) plus one binary buffer, emitted as <c>.gltf</c> with a <c>.bin</c> and image files beside it
/// (<see cref="WriteGltf"/>), as one <c>.gltf</c> with data URIs (<see cref="WriteGltfEmbedded"/>) or as a <c>.glb</c>
/// (<see cref="WriteGlb"/>).
/// </summary>
/// <remarks>
/// <para>Everything is written exactly as given, in glTF's own right-handed space: no conversion and no checks of its
/// own, so a test can write broken files as easily as valid ones. The only things it adds are those glTF asks of
/// every file: the asset version, a scene holding the nodes without a parent, a buffer view per accessor (each
/// starting on a 4-byte boundary), <c>min</c> and <c>max</c> on every float accessor (required for <c>POSITION</c>
/// and animation inputs; left out when a value is not finite, as JSON cannot hold it), and the GLB chunks padded to 4
/// bytes.</para>
/// <para>A <see cref="Matrix4x4"/> is written in its memory order, which is glTF's column-major order for a matrix
/// built the System.Numerics way (<c>CreateTranslation</c> puts the translation in elements 12 to 14).</para>
/// </remarks>
public sealed class GltfWriter
{
    // accessor component types (glTF 2.0, accessor.componentType)
    public const int Byte = 5120, UnsignedByte = 5121, Short = 5122, UnsignedShort = 5123, UnsignedInt = 5125, Float = 5126;

    readonly MemoryStream _buffer = new();
    readonly Dictionary<string, byte[]> _imageFiles = new(StringComparer.Ordinal);

    /// <summary>The document as it will be written. The buffer's entry is kept up to date with its length; its
    /// <c>uri</c> is filled in only when written, and only if a test has not set one.</summary>
    public JsonObject Json { get; } = new()
    {
        ["asset"] = new JsonObject { ["version"] = "2.0", ["generator"] = "Bolt.Tests GltfWriter" },
    };

    /// <summary>A mesh primitive: attribute name (<c>POSITION</c>, <c>TEXCOORD_0</c>...) to accessor, the index
    /// accessor, the material and the topology mode (4: triangles); -1 leaves a property out.</summary>
    public sealed record Primitive(IReadOnlyDictionary<string, int> Attributes, int Indices = -1, int Material = -1, int Mode = 4);

    /// <summary>An animation channel with its own sampler: the target node and path (<c>translation</c>,
    /// <c>rotation</c>, <c>scale</c>, <c>weights</c>), the key times, the values flat (x, y, z, w for a rotation; for
    /// <c>CUBICSPLINE</c> in-tangent, value, out-tangent per key) and the interpolation.</summary>
    public sealed record Channel(int Node, string Path, float[] Times, float[] Values, string Interpolation = "LINEAR");

    JsonArray List(string name)
    {
        if (Json[name] is not JsonArray list)
            Json[name] = list = [];
        return list;
    }

    static int Append(JsonArray list, JsonNode item)
    {
        list.Add(item);
        return list.Count - 1;
    }

    static JsonArray Numbers(params float[] values) => [.. values.Select(v => (JsonNode)v)];

    /// <summary>A node, a root of the scene when <paramref name="parent"/> is -1, otherwise the parent's last child;
    /// a transform part is written only when given.</summary>
    public int AddNode(string? name, int parent = -1, Vector3? t = null, Quaternion? r = null, Vector3? s = null)
    {
        var node = new JsonObject();
        if (name is not null) node["name"] = name;
        if (t is { } tv) node["translation"] = Numbers(tv.X, tv.Y, tv.Z);
        if (r is { } rv) node["rotation"] = Numbers(rv.X, rv.Y, rv.Z, rv.W);
        if (s is { } sv) node["scale"] = Numbers(sv.X, sv.Y, sv.Z);
        var index = Append(List("nodes"), node);
        if (parent < 0)
        {
            if (List("scenes").Count == 0)
            {
                List("scenes").Add(new JsonObject { ["nodes"] = new JsonArray() });
                Json["scene"] = 0;
            }
            ((JsonArray)List("scenes")[0]!["nodes"]!).Add(index);
        }
        else
        {
            var parentNode = (JsonObject)List("nodes")[parent]!;
            if (parentNode["children"] is not JsonArray children)
                parentNode["children"] = children = [];
            children.Add(index);
        }
        return index;
    }

    /// <summary>Bytes appended to the buffer as a buffer view of their own, starting on a 4-byte boundary.</summary>
    int AddBufferView(ReadOnlySpan<byte> bytes)
    {
        while (_buffer.Length % 4 != 0) _buffer.WriteByte(0);
        var offset = _buffer.Length;
        _buffer.Write(bytes);
        if (List("buffers").Count == 0) List("buffers").Add(new JsonObject());
        List("buffers")[0]!["byteLength"] = _buffer.Length;
        return Append(List("bufferViews"), new JsonObject
        {
            ["buffer"] = 0,
            ["byteOffset"] = offset,
            ["byteLength"] = bytes.Length,
        });
    }

    static int ComponentSize(int componentType) => componentType switch
    {
        Byte or UnsignedByte => 1,
        Short or UnsignedShort => 2,
        UnsignedInt or Float => 4,
        _ => throw new ArgumentOutOfRangeException(nameof(componentType), componentType, "not a glTF component type"),
    };

    static int ComponentCount(string type) => type switch
    {
        "SCALAR" => 1,
        "VEC2" => 2,
        "VEC3" => 3,
        "VEC4" or "MAT2" => 4,
        "MAT3" => 9,
        "MAT4" => 16,
        _ => throw new ArgumentOutOfRangeException(nameof(type), type, "not a glTF accessor type"),
    };

    /// <summary>An accessor over <paramref name="data"/>'s bytes as they are in memory (little-endian, tightly
    /// packed), in a buffer view of its own; its count is the bytes over the element size of
    /// <paramref name="type"/> and <paramref name="componentType"/>.</summary>
    /// <typeparam name="T">Any unmanaged type whose memory is the elements: <see cref="Vector3"/> for <c>VEC3</c>
    /// floats, <see cref="ushort"/> for indices, <see cref="byte"/> for anything packed by hand.</typeparam>
    public int AddAccessor<T>(ReadOnlySpan<T> data, string type, int componentType, bool normalized = false) where T : unmanaged
    {
        var bytes = MemoryMarshal.AsBytes(data);
        var components = ComponentCount(type);
        var elementSize = components * ComponentSize(componentType);
        if (bytes.Length % elementSize != 0)
            throw new ArgumentException($"{bytes.Length} bytes is not a whole number of {type} elements", nameof(data));
        var accessor = new JsonObject
        {
            ["bufferView"] = AddBufferView(bytes),
            ["componentType"] = componentType,
            ["count"] = bytes.Length / elementSize,
            ["type"] = type,
        };
        if (normalized) accessor["normalized"] = true;
        if (componentType == Float && bytes.Length > 0)
        {
            var values = MemoryMarshal.Cast<byte, float>(bytes);
            if (AllFinite(values))
            {
                var min = new float[components];
                var max = new float[components];
                Array.Fill(min, float.MaxValue);
                Array.Fill(max, float.MinValue);
                for (var i = 0; i < values.Length; i++)
                {
                    min[i % components] = Math.Min(min[i % components], values[i]);
                    max[i % components] = Math.Max(max[i % components], values[i]);
                }
                accessor["min"] = Numbers(min);
                accessor["max"] = Numbers(max);
            }
        }
        return Append(List("accessors"), accessor);
    }

    static bool AllFinite(ReadOnlySpan<float> values)
    {
        foreach (var v in values)
            if (!float.IsFinite(v)) return false;
        return true;
    }

    public int AddMesh(params Primitive[] primitives)
    {
        var list = new JsonArray();
        foreach (var p in primitives)
        {
            var attributes = new JsonObject();
            foreach (var (name, accessor) in p.Attributes) attributes[name] = accessor;
            var primitive = new JsonObject { ["attributes"] = attributes, ["mode"] = p.Mode };
            if (p.Indices >= 0) primitive["indices"] = p.Indices;
            if (p.Material >= 0) primitive["material"] = p.Material;
            list.Add(primitive);
        }
        return Append(List("meshes"), new JsonObject { ["primitives"] = list });
    }

    /// <summary>Gives <paramref name="node"/> a mesh, and a skin unless <paramref name="skin"/> is -1.</summary>
    public void SetMesh(int node, int mesh, int skin = -1)
    {
        var n = (JsonObject)List("nodes")[node]!;
        n["mesh"] = mesh;
        if (skin >= 0) n["skin"] = skin;
    }

    public int AddMaterial(JsonObject material) => Append(List("materials"), material);

    /// <summary>An image: with a <paramref name="uri"/>, a file of that name written beside a <c>.gltf</c> or
    /// <c>.glb</c> (a data URI in <see cref="WriteGltfEmbedded"/>); without, PNG bytes in the buffer.</summary>
    public int AddImage(byte[] png, string? uri)
    {
        var image = new JsonObject();
        if (uri is null)
        {
            image["bufferView"] = AddBufferView(png);
            image["mimeType"] = "image/png";
        }
        else
        {
            image["uri"] = uri;
            _imageFiles[uri] = png;
        }
        return Append(List("images"), image);
    }

    /// <summary>A texture of <paramref name="image"/>, with <paramref name="sampler"/> as a sampler of its own when
    /// given.</summary>
    public int AddTexture(int image, JsonObject? sampler = null)
    {
        var texture = new JsonObject { ["source"] = image };
        if (sampler is not null) texture["sampler"] = Append(List("samplers"), sampler);
        return Append(List("textures"), texture);
    }

    /// <summary>A skin of <paramref name="joints"/> (node indices) with an inverse bind matrix per joint when
    /// given (see the remarks for the order).</summary>
    public int AddSkin(int[] joints, Matrix4x4[]? inverseBind)
    {
        var skin = new JsonObject { ["joints"] = new JsonArray([.. joints.Select(j => (JsonNode)j)]) };
        if (inverseBind is not null)
            skin["inverseBindMatrices"] = AddAccessor<Matrix4x4>(inverseBind, "MAT4", Float);
        return Append(List("skins"), skin);
    }

    /// <summary>An animation, a sampler per channel: times as a <c>SCALAR</c> accessor, values as <c>VEC4</c> for a
    /// rotation, <c>SCALAR</c> for weights and <c>VEC3</c> otherwise.</summary>
    public int AddAnimation(string name, params Channel[] channels)
    {
        var samplers = new JsonArray();
        var targets = new JsonArray();
        foreach (var c in channels)
        {
            var type = c.Path switch { "rotation" => "VEC4", "weights" => "SCALAR", _ => "VEC3" };
            var sampler = Append(samplers, new JsonObject
            {
                ["input"] = AddAccessor<float>(c.Times, "SCALAR", Float),
                ["output"] = AddAccessor<float>(c.Values, type, Float),
                ["interpolation"] = c.Interpolation,
            });
            targets.Add(new JsonObject
            {
                ["sampler"] = sampler,
                ["target"] = new JsonObject { ["node"] = c.Node, ["path"] = c.Path },
            });
        }
        return Append(List("animations"), new JsonObject { ["name"] = name, ["samplers"] = samplers, ["channels"] = targets });
    }

    // ---------------------------------------------------------------- output

    /// <summary><paramref name="name"/><c>.gltf</c> in <paramref name="folder"/> (made if needed), with
    /// <paramref name="name"/><c>.bin</c> and the image files beside it; the <c>.gltf</c>'s path.</summary>
    public string WriteGltf(string folder, string name)
    {
        Directory.CreateDirectory(folder);
        var json = Copy(bufferUri: name + ".bin");
        if (_buffer.Length > 0) File.WriteAllBytes(Path.Combine(folder, name + ".bin"), _buffer.ToArray());
        WriteImageFiles(folder);
        return WriteText(folder, name + ".gltf", json);
    }

    /// <summary><paramref name="name"/><c>.gltf</c> alone in <paramref name="folder"/>: the buffer and the image
    /// files as base64 data URIs; its path.</summary>
    public string WriteGltfEmbedded(string folder, string name)
    {
        Directory.CreateDirectory(folder);
        var json = Copy(bufferUri: "data:application/octet-stream;base64," + Convert.ToBase64String(_buffer.ToArray()));
        if (json["images"] is JsonArray images)
            foreach (var image in images)
                if (image?["uri"]?.GetValue<string>() is { } uri && _imageFiles.TryGetValue(uri, out var png))
                    image["uri"] = "data:image/png;base64," + Convert.ToBase64String(png);
        return WriteText(folder, name + ".gltf", json);
    }

    /// <summary><paramref name="name"/><c>.glb</c> in <paramref name="folder"/>: the JSON chunk (padded with spaces)
    /// and, when the buffer has bytes, the BIN chunk (padded with zeros); images with a uri as files beside it; its
    /// path.</summary>
    public string WriteGlb(string folder, string name)
    {
        Directory.CreateDirectory(folder);
        var json = Encoding.UTF8.GetBytes(Json.ToJsonString());
        var bin = _buffer.ToArray();
        int Padded(int length) => (length + 3) & ~3;
        var total = 12 + 8 + Padded(json.Length) + (bin.Length > 0 ? 8 + Padded(bin.Length) : 0);

        var file = new byte[total];
        var at = 0;
        void Int(uint value)
        {
            BinaryPrimitives.WriteUInt32LittleEndian(file.AsSpan(at), value);
            at += 4;
        }
        void Chunk(uint type, byte[] data, byte pad)
        {
            Int((uint)Padded(data.Length));
            Int(type);
            data.CopyTo(file, at);
            file.AsSpan(at + data.Length, Padded(data.Length) - data.Length).Fill(pad);
            at += Padded(data.Length);
        }
        Int(0x46546C67);                // "glTF"
        Int(2);
        Int((uint)total);
        Chunk(0x4E4F534A, json, (byte)' ');   // "JSON"
        if (bin.Length > 0) Chunk(0x004E4942, bin, 0);   // "BIN\0"

        WriteImageFiles(folder);
        var path = Path.Combine(folder, name + ".glb");
        File.WriteAllBytes(path, file);
        return path;
    }

    /// <summary>A copy of <see cref="Json"/> whose buffer has <paramref name="bufferUri"/>, unless it has a uri
    /// already.</summary>
    JsonObject Copy(string bufferUri)
    {
        var json = (JsonObject)Json.DeepClone();
        if (json["buffers"] is JsonArray { Count: > 0 } buffers && buffers[0] is JsonObject buffer && !buffer.ContainsKey("uri"))
            buffer["uri"] = bufferUri;
        return json;
    }

    void WriteImageFiles(string folder)
    {
        foreach (var (uri, png) in _imageFiles)
        {
            var path = Path.Combine(folder, uri);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);   // a uri may name a subfolder
            File.WriteAllBytes(path, png);
        }
    }

    static string WriteText(string folder, string file, JsonObject json)
    {
        var path = Path.Combine(folder, file);
        File.WriteAllText(path, json.ToJsonString());
        return path;
    }

    // ---------------------------------------------------------------- PNG: 8-bit RGBA or RGB, one IDAT chunk, no filtering

    static readonly uint[] CrcTable = MakeCrcTable();

    static uint[] MakeCrcTable()
    {
        var table = new uint[256];
        for (uint n = 0; n < 256; n++)
        {
            var c = n;
            for (var k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xEDB88320u ^ (c >> 1) : c >> 1;
            table[n] = c;
        }
        return table;
    }

    /// <summary>A PNG image of <paramref name="pixel"/> (x, y; top row first), alpha kept; with
    /// <paramref name="alpha"/> false an RGB image (no alpha channel, the pixels' alpha dropped).</summary>
    public static byte[] Png(int width, int height, Func<int, int, Color> pixel, bool alpha = true)
    {
        var channels = alpha ? 4 : 3;
        var raw = new byte[(width * channels + 1) * height];
        var o = 0;
        for (var y = 0; y < height; y++)
        {
            raw[o++] = 0;   // filter: none
            for (var x = 0; x < width; x++)
            {
                var p = pixel(x, y);
                raw[o++] = p.R;
                raw[o++] = p.G;
                raw[o++] = p.B;
                if (alpha) raw[o++] = p.A;
            }
        }
        using var compressed = new MemoryStream();
        using (var z = new ZLibStream(compressed, CompressionLevel.Optimal, leaveOpen: true)) z.Write(raw);

        var header = new byte[13];
        BinaryPrimitives.WriteInt32BigEndian(header, width);
        BinaryPrimitives.WriteInt32BigEndian(header.AsSpan(4), height);
        header[8] = 8;   // bit depth
        header[9] = (byte)(alpha ? 6 : 2);   // colour type: RGBA or RGB

        using var file = new MemoryStream();
        file.Write([0x89, (byte)'P', (byte)'N', (byte)'G', 0x0D, 0x0A, 0x1A, 0x0A]);
        WriteChunk(file, "IHDR"u8, header);
        WriteChunk(file, "IDAT"u8, compressed.ToArray());
        WriteChunk(file, "IEND"u8, []);
        return file.ToArray();
    }

    static void WriteChunk(Stream to, ReadOnlySpan<byte> type, ReadOnlySpan<byte> data)
    {
        Span<byte> number = stackalloc byte[4];
        BinaryPrimitives.WriteInt32BigEndian(number, data.Length);
        to.Write(number);
        to.Write(type);
        to.Write(data);
        var c = 0xFFFFFFFFu;
        foreach (var b in type) c = CrcTable[(c ^ b) & 0xFF] ^ (c >> 8);
        foreach (var b in data) c = CrcTable[(c ^ b) & 0xFF] ^ (c >> 8);
        BinaryPrimitives.WriteUInt32BigEndian(number, c ^ 0xFFFFFFFFu);
        to.Write(number);
    }
}

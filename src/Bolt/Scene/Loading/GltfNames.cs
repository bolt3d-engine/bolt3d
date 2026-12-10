namespace Bolt.Scene.Loading;

/// <summary>
/// The glTF 2.0 names and numbers the loader compares a file against (the glTF 2.0 specification): the GLB
/// container's header and chunk types, the JSON properties the pre-check reads (<see cref="GltfPrecheck"/>), the vertex
/// attributes the loader reads (<see cref="GltfLoader"/>), the extensions the loader supports, and the glTF library's
/// names for the material channels <see cref="GltfMaterials"/> reads. Named once here so that
/// no string or number in the loader is a bare literal.
/// </summary>
internal static class GltfNames
{
    /// <summary>The first four bytes of a <c>.glb</c>: <c>glTF</c> as a little-endian number.</summary>
    public const uint GlbMagic = 0x46546C67;

    /// <summary>The only GLB container version read.</summary>
    public const uint GlbVersion = 2;

    /// <summary>The type of the GLB chunk holding the JSON (<c>JSON</c>); it must come first.</summary>
    public const uint GlbChunkJson = 0x4E4F534A;

    // JSON properties
    public const string Nodes = "nodes";
    public const string Children = "children";
    public const string Accessors = "accessors";
    public const string Count = "count";
    public const string BufferView = "bufferView";
    public const string ExtensionsRequired = "extensionsRequired";

    public const string Buffers = "buffers";
    public const string Images = "images";
    /// <summary>The name of the file a buffer or image is read from.</summary>
    public const string ResourceUri = "uri";

    /// <summary>An animation sampler's key times and values (accessor numbers), as the glTF library's reflection of the
    /// sampler names them (the sampler type itself is not public).</summary>
    public const string SamplerInput = "input";
    public const string SamplerOutput = "output";

    // vertex attributes of a mesh primitive
    public const string Position = "POSITION";
    public const string Normal = "NORMAL";
    public const string TexCoord0 = "TEXCOORD_0";
    public const string TexCoord1 = "TEXCOORD_1";
    public const string Color0 = "COLOR_0";
    public const string Joints0 = "JOINTS_0";
    public const string Weights0 = "WEIGHTS_0";

    /// <summary>Materials drawn without lighting: the one extension a file may require.</summary>
    public const string KhrMaterialsUnlit = "KHR_materials_unlit";

    /// <summary>The start of a data URI (an image or buffer inside the file), compared ignoring case.</summary>
    public const string DataUriScheme = "data:";

    // the glTF library's keys for a material's channels (SharpGLTF Material.FindChannel), which the materials read
    /// <summary>The base colour: <c>pbrMetallicRoughness.baseColorFactor</c> and <c>baseColorTexture</c>.</summary>
    public const string BaseColorChannel = "BaseColor";

    /// <summary>The normal texture: <c>normalTexture</c>.</summary>
    public const string NormalChannel = "Normal";
}

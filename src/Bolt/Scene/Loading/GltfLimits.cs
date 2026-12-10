namespace Bolt.Scene.Loading;

/// <summary>
/// The limits of the glTF loader: how much a file may ask for before it is refused, so that a hostile or broken file
/// gives null quickly instead of exhausting memory, time or the stack. Each is far above any real model (the values are the
/// design's: docs/superpowers/specs/2026-12-06-gltf-loader-design.md, "Limits and hostile files"); the file size itself is
/// capped by <see cref="ModelLoader.MaxFileBytes"/>.
/// </summary>
internal static class GltfLimits
{
    /// <summary>Frames per second of a loaded animation: glTF keys are in seconds, Bolt's in frames.</summary>
    public const int FramesPerSecond = 60;

    /// <summary>Nodes in one file.</summary>
    public const int MaxNodes = 65_536;

    /// <summary>The deepest nesting of nodes, a root counting as 1: the other formats' limit
    /// (<see cref="LoaderB3d.MaxDepth"/>), as Bolt's entity tree operations recurse per level.</summary>
    public const int MaxDepth = 256;

    /// <summary>Vertices built over the whole file, a mesh counted once per node that uses it.</summary>
    public const int MaxVertices = 1 << 24;

    /// <summary>Triangles built over the whole file, a mesh counted once per node that uses it.</summary>
    public const int MaxTriangles = 1 << 24;

    /// <summary>Joints of a skin that is loaded: a vertex names a bone in a byte, bone 0 being the model and
    /// <see cref="LoadedVertexBones.None"/> (255) no bone. A skin with more loads without bones.</summary>
    public const int MaxSkinJoints = LoadedVertexBones.None - 1;

    /// <summary>Values the inverse bind matrices accessor of a skin may say it has (a skin reads one per joint, but
    /// an accessor without bytes behind it is allocated from its count alone): one per node of the largest file.</summary>
    public const int MaxInverseBindMatrices = MaxNodes;

    /// <summary>Elements of an accessor with no buffer view behind it (all zeros, which the library would allocate
    /// from the count alone).</summary>
    public const int MaxUnbackedAccessorElements = 1 << 24;

    /// <summary>Characters of a name or message from the file or the library quoted in a problem sentence; the rest is
    /// cut (a URI can be megabytes long).</summary>
    public const int MaxQuotedCharacters = 120;

    /// <summary>Frames of one animation: an hour at <see cref="FramesPerSecond"/>.</summary>
    public const int MaxAnimationFrames = 216_000;

    /// <summary>Keys over all sequences of the file.</summary>
    public const int MaxKeys = 1 << 24;

    /// <summary>Sentences written for one file about what was left out of it (each a debug line); past this they
    /// are only counted, and one more sentence gives the count, so a hostile file naming millions of missing images
    /// cannot flood the output or the memory.</summary>
    public const int MaxSentences = 16;

    /// <summary>Distinct names of buffer or image files beside the model that may be not served (missing,
    /// unreadable or not allowed) before no further file is looked for: past this every name not already read is
    /// not served, without touching the disk, so a hostile file naming hundreds of thousands of missing files still
    /// loads quickly. A name not served is remembered, so naming it again costs nothing.</summary>
    public const int MaxFilesNotServed = 1024;

    /// <summary>Pixels a side of an image the materials decode when there is no graphics device to ask (whose
    /// <c>MaxTextureSize</c> is the limit otherwise): the engine's own figure for a texture file.</summary>
    public const int MaxTextureSideWithoutDevice = WorldTexture.MaxSideWithoutDevice;
}

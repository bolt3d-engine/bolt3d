using System.Numerics;
using Gltf = SharpGLTF.Schema2;

namespace Bolt.Scene.Loading;

/// <summary>
/// The brushes of one glTF read (<see cref="GltfLoader.Reading"/>): each primitive's material, and whether the
/// primitive has vertex colours, become the brush its triangles are added with, its images textures the engine
/// draws. The material says exactly how a texture is drawn, so neither the Blitz file rules (alpha from brightness,
/// black as the mask) nor the program's texture filters apply: the pixels are decoded and given their alpha here.
/// </summary>
/// <remarks>
/// <para><b>The brush</b> (the design's materials table). No material: a white brush. The base colour factor,
/// each channel clamped to 0..1: its red, green and blue are the brush colour; its alpha is the brush alpha in
/// <c>BLEND</c> mode, goes into the mask in <c>MASK</c> mode (below) and is ignored in <c>OPAQUE</c> mode. Double
/// sided: FX 16. <c>KHR_materials_unlit</c>: FX 1. A primitive with <c>COLOR_0</c>: FX 2, the brush left white and
/// opaque, and the loader multiplies the factor into the vertex colours (<see cref="VertexFactor"/>); in
/// <c>BLEND</c> mode also FX 32, the factor's alpha going into the vertex alphas. Metallic, roughness, emissive and
/// occlusion are ignored; the shininess stays 0. One brush per material and vertex-colour use, so primitives in one
/// material share a surface.</para>
/// <para><b>Layers.</b> The base colour texture is layer 0, the normal texture the layer after it (layer 1, or 0
/// when the material has no base colour texture) with the <see cref="TextureRole.NormalMap"/> role (glTF's green-up
/// convention is the engine's; its scale is ignored). Each layer has its texture's coordinate set; a texture
/// mapped by a set other than <c>TEXCOORD_0</c> or <c>TEXCOORD_1</c> (the two the loader reads) is left out. The
/// sampler's <c>CLAMP_TO_EDGE</c> gives flag 16 (U) or 32 (V); mirrored repeat is drawn as repeat; filters are
/// ignored (the engine always filters linearly with mipmaps).</para>
/// <para><b>Textures.</b> An image's bytes come from the library (a file beside the model through the loader's
/// reader, a GLB chunk, a data URI). One texture is made per image, alpha treatment and clamp flags in a read
/// (<see cref="ModelReadContext.TextureFromPixels"/>), each from a decoding of its own (<see cref="Texture.DecodePixels"/>,
/// under the device's largest texture size, or <see cref="GltfLimits.MaxTextureSideWithoutDevice"/>, a side) handed
/// to it: decoded pixels are never kept, so the memory a read needs at once is that of one image, not of all of
/// them (an image used with two treatments is decoded twice). The treatments: <c>OPAQUE</c> (and every normal texture) sets every alpha to 255, flags 1; <c>BLEND</c> keeps the
/// alpha, flags 1 + 2 when the image has an alpha channel and 1 otherwise; <c>MASK</c> sets an alpha to 255 where
/// alpha/255 times the factor's alpha is at least the cutoff and to 0 elsewhere, flags 1 + 4. A texture is named by
/// the file name of the image's URI, else the image's glTF name, else "". Each layer is a texture of its own over
/// those frames, with its own coordinate set and role (as two loads of one file in Blitz3D share frames).</para>
/// <para><b>An image that is missing</b> (not served: see <see cref="GltfLoader.Reading.NotServed"/>), cannot be
/// read by the library or cannot be decoded leaves its layers without a picture, with one sentence for it, and the
/// model loads. The sentences are given (<see cref="ReportProblems"/>) only when the read succeeds: a refused file
/// has one sentence, the reason it was refused. At most <see cref="GltfLimits.MaxSentences"/> are kept and written
/// for a file; the rest are counted, and one sentence gives the count. Anything else the library throws while a material is read is a
/// broken file (<see cref="GltfLoader.FromLibrary{T}"/>).</para>
/// <para><b>Ownership.</b> The brushes, the textures and the layers' textures are this read's, freed when it ends
/// (<see cref="Free"/>); the surfaces hold what they use, as with <see cref="LoaderB3d"/>.</para>
/// </remarks>
internal sealed class GltfMaterials(GltfLoader.Reading reading)
{
    /// <summary>The value of a full alpha channel.</summary>
    const float ChannelMax = 255;

    /// <summary>The coordinate sets a layer may use: the loader reads <c>TEXCOORD_0</c> and <c>TEXCOORD_1</c>.</summary>
    const int MaxCoordSet = 1;

    /// <summary>The material number of no material in <see cref="_brushes"/>.</summary>
    const int NoMaterial = -1;

    readonly Dictionary<(int Material, bool VertexColours), Brush> _brushes = [];
    readonly Dictionary<int, MaterialRaw> _materials = [];
    /// <summary>Ends a sentence about an image whose textures are left out.</summary>
    const string LeftOut = "; the textures made from it are left out";

    readonly Dictionary<TextureKey, WorldTexture> _textures = [];
    readonly List<WorldTexture> _layers = [];
    // what was left out and has been noted once: images, textures without an image, materials mapping by another set
    readonly HashSet<int> _failedImages = [], _imageless = [], _otherCoordSet = [];
    // the sentences kept for the end of the read (at most GltfLimits.MaxSentences), and how many more were not kept
    readonly List<string> _problems = [];
    int _notKept;

    // ---------------------------------------------------------------- what is copied out of the library

    /// <summary>A texture a material uses: the texture's number, its image (null: none), the coordinate set it is
    /// mapped by and its sampler's wrap modes.</summary>
    readonly record struct TextureRaw(int Index, Gltf.Image? Image, int CoordSet, Gltf.TextureWrapMode WrapS,
        Gltf.TextureWrapMode WrapT);

    /// <summary>A material as the library gives it.</summary>
    sealed record MaterialRaw(int Index, Gltf.AlphaMode Mode, float Cutoff, bool DoubleSided, bool Unlit, Vector4 Factor,
        TextureRaw? Colour, TextureRaw? Normal);

    /// <summary>An image as the library gives it: its number, glTF name, URI (null: in the file), bytes.</summary>
    readonly record struct ImageRaw(int Index, string? Name, string? Uri, ReadOnlyMemory<byte> Bytes);

    /// <summary>An image decoded for one texture (the pixels are handed to it, and not kept: another texture of the
    /// image decodes it again): its pixels, size, whether it stores an alpha channel, and the texture's name.</summary>
    sealed record Decoded(Color[] Pixels, int Width, int Height, bool HasAlpha, string Name);

    /// <summary>How a texture's alpha is made from the image's (see the class remarks, "Textures"); the factor's
    /// alpha and the cutoff are those of <c>MASK</c> and 0 otherwise.</summary>
    internal readonly record struct AlphaTreatment(Gltf.AlphaMode Mode, float FactorAlpha, float Cutoff)
    {
        public static readonly AlphaTreatment Opaque = new(Gltf.AlphaMode.OPAQUE, 0, 0);
    }

    /// <summary>What makes one texture of a read: the image, its alpha treatment and the clamp flags.</summary>
    readonly record struct TextureKey(int Image, AlphaTreatment Treatment, TextureFlags Clamps);

    static MaterialRaw ReadMaterial(Gltf.Material material)
    {
        var colour = material.FindChannel(GltfNames.BaseColorChannel);
        return new MaterialRaw(material.LogicalIndex, material.Alpha, material.AlphaCutoff, material.DoubleSided, material.Unlit,
            colour?.Color ?? Vector4.One, TextureOf(colour), TextureOf(material.FindChannel(GltfNames.NormalChannel)));
    }

    static TextureRaw? TextureOf(Gltf.MaterialChannel? channel)
    {
        if (channel is not { Texture: { } texture } c)
            return null;
        var sampler = texture.Sampler;
        return new TextureRaw(texture.LogicalIndex, texture.PrimaryImage, c.TextureCoordinate,
            sampler?.WrapS ?? Gltf.TextureWrapMode.REPEAT, sampler?.WrapT ?? Gltf.TextureWrapMode.REPEAT);
    }

    static ImageRaw ReadImage(Gltf.Image image)
    {
        var content = image.Content;
        return new ImageRaw(image.LogicalIndex, image.Name, content.SourcePath, content.Content);
    }

    // ---------------------------------------------------------------- brushes

    /// <summary>The brush of a primitive in <paramref name="material"/> (null: none), with
    /// <paramref name="hasVertexColours"/> when it has <c>COLOR_0</c>; it lives until <see cref="Free"/>.</summary>
    public Brush BrushFor(Gltf.Material? material, bool hasVertexColours)
    {
        var raw = Raw(material);
        var key = (raw?.Index ?? NoMaterial, hasVertexColours);
        if (!_brushes.TryGetValue(key, out var brush))
        {
            brush = new Brush();
            _brushes.Add(key, brush);   // freed with the read even if the file is refused while it is painted
            Paint(brush, raw, hasVertexColours);
        }
        return brush;
    }

    /// <summary>What the loader multiplies the vertex colours of a primitive in <paramref name="material"/> by: the
    /// base colour factor, its alpha only in <c>BLEND</c> mode (1 otherwise and without a material).</summary>
    public Vector4 VertexFactor(Gltf.Material? material) => Raw(material) switch
    {
        null => Vector4.One,
        { Mode: Gltf.AlphaMode.BLEND } raw => raw.Factor,
        var raw => raw.Factor with { W = 1 },
    };

    MaterialRaw? Raw(Gltf.Material? material)
    {
        if (material is null)
            return null;
        var index = GltfLoader.FromLibrary(() => material.LogicalIndex);
        if (!_materials.TryGetValue(index, out var raw))
        {
            raw = GltfLoader.FromLibrary(() => ReadMaterial(material));
            raw = raw with { Factor = Vector4.Clamp(raw.Factor, Vector4.Zero, Vector4.One) };
            _materials.Add(index, raw);
        }
        return raw;
    }

    /// <summary>Gives a new brush <paramref name="material"/>'s colour, alpha, effects and layers (see the class
    /// remarks).</summary>
    void Paint(Brush brush, MaterialRaw? material, bool vertexColours)
    {
        var effects = vertexColours ? MaterialEffects.VertexColor : MaterialEffects.None;
        brush.Effects = effects;
        if (material is null)
            return;

        var blend = material.Mode == Gltf.AlphaMode.BLEND;
        if (vertexColours)
        {
            // the factor is in the vertices (VertexFactor)
            if (blend) effects |= MaterialEffects.VertexAlpha;
        }
        else
        {
            brush.Rgb = new Vector3(material.Factor.X, material.Factor.Y, material.Factor.Z);
            if (blend) brush.Alpha = material.Factor.W;
        }
        if (material.DoubleSided) effects |= MaterialEffects.TwoSided;
        if (material.Unlit) effects |= MaterialEffects.FullBright;
        brush.Effects = effects;

        var layer = 0;
        if (material.Colour is { } colour)
        {
            var treatment = material.Mode switch
            {
                Gltf.AlphaMode.MASK => new AlphaTreatment(Gltf.AlphaMode.MASK, material.Factor.W, material.Cutoff),
                Gltf.AlphaMode.BLEND => new AlphaTreatment(Gltf.AlphaMode.BLEND, 0, 0),
                _ => AlphaTreatment.Opaque,
            };
            if (Layer(material, colour, treatment, TextureRole.Color) is { } texture)
                brush.SetTexture(texture, 0, layer);
            layer++;
        }
        if (material.Normal is { } normal && Layer(material, normal, AlphaTreatment.Opaque, TextureRole.NormalMap) is { } map)
            brush.SetTexture(map, 0, layer);
    }

    // ---------------------------------------------------------------- textures

    /// <summary>A texture of its own for one layer, over the frames of the read's texture for
    /// <paramref name="raw"/>'s image, treatment and clamps; null when there is no picture to be had (noted).</summary>
    WorldTexture? Layer(MaterialRaw material, TextureRaw raw, AlphaTreatment treatment, TextureRole role)
    {
        if (raw.CoordSet is < 0 or > MaxCoordSet)
        {
            if (_otherCoordSet.Add(material.Index))
                Note($"material {material.Index} maps texture {raw.Index} by TEXCOORD_{raw.CoordSet}, which is not read: "
                    + "that texture is left out");
            return null;
        }
        if (raw.Image is not { } image)
        {
            if (_imageless.Add(raw.Index))
                Note($"texture {raw.Index} of the file has no image it can be drawn with: it is left out");
            return null;
        }
        var index = GltfLoader.FromLibrary(() => image.LogicalIndex);
        if (_failedImages.Contains(index))
            return null;

        var clamps = (raw.WrapS == Gltf.TextureWrapMode.CLAMP_TO_EDGE ? TextureFlags.ClampU : TextureFlags.None)
                     | (raw.WrapT == Gltf.TextureWrapMode.CLAMP_TO_EDGE ? TextureFlags.ClampV : TextureFlags.None);
        var key = new TextureKey(index, treatment, clamps);
        if (!_textures.TryGetValue(key, out var shared))
        {
            // decoded for this texture alone and handed to it: no image's pixels outlive the texture they make
            if (Decode(image, index) is not { } decoded)
            {
                _failedImages.Add(index);
                return null;
            }
            var flags = ApplyAlpha(decoded.Pixels, treatment, decoded.HasAlpha) | clamps;
            shared = reading.Context.TextureFromPixels(decoded.Pixels, decoded.Width, decoded.Height, flags, decoded.Name);
            _textures.Add(key, shared);
        }

        var frames = shared.Data.Frames;
        frames.AddReference();
        var layer = new WorldTexture(new TextureData(shared.Width, shared.Height, shared.Flags, shared.Name, frames));
        _layers.Add(layer);
        layer.CoordSet = raw.CoordSet;
        layer.Role = role;
        return layer;
    }

    /// <summary>Gives <paramref name="pixels"/> their alpha by <paramref name="treatment"/> (see the class
    /// remarks, "Textures") and returns the texture's flags.</summary>
    internal static TextureFlags ApplyAlpha(Span<Color> pixels, AlphaTreatment treatment, bool hasAlpha)
    {
        switch (treatment.Mode)
        {
            case Gltf.AlphaMode.BLEND:
                return hasAlpha ? TextureFlags.Color | TextureFlags.Alpha : TextureFlags.Color;
            case Gltf.AlphaMode.MASK:
                for (var i = 0; i < pixels.Length; i++)
                    pixels[i] = pixels[i] with
                    {
                        A = pixels[i].A / ChannelMax * treatment.FactorAlpha >= treatment.Cutoff ? byte.MaxValue : byte.MinValue,
                    };
                return TextureFlags.Color | TextureFlags.Masked;
            default:
                for (var i = 0; i < pixels.Length; i++)
                    pixels[i] = pixels[i] with { A = byte.MaxValue };
                return TextureFlags.Color;
        }
    }

    /// <summary>The image's pixels, or null with the reason noted.</summary>
    Decoded? Decode(Gltf.Image image, int index)
    {
        ImageRaw raw;
        try
        {
            raw = ReadImage(image);
        }
        catch (Exception e) when (e is not OutOfMemoryException)
        {
            Note($"image {index} could not be read by the glTF library ({e.GetType().Name}: "
                + $"{GltfLoader.Short(e.Message.Trim())}){LeftOut}");
            return null;
        }

        if (raw.Bytes.IsEmpty)
        {
            Note((raw.Uri is not null && reading.NotServed.TryGetValue(raw.Uri, out var reason)
                ? reason
                : $"image {index} of the file has no bytes") + LeftOut);
            return null;
        }
        var name = FileName(raw.Uri) ?? raw.Name ?? "";
        var max = GraphicsDevice.Current?.MaxTextureSize ?? GltfLimits.MaxTextureSideWithoutDevice;
        try
        {
            var pixels = Texture.DecodePixels(raw.Bytes, max, (long)max * max, out var width, out var height, out var hasAlpha);
            return new Decoded(pixels, width, height, hasAlpha, name);
        }
        catch (InvalidDataException e)
        {
            var named = name.Length > 0 ? $" (\"{GltfLoader.Short(name)}\")" : "";
            Note($"image {index}{named} could not be decoded "
                + $"({GltfLoader.Short(e.Message.Trim())}){LeftOut}");
            return null;
        }
    }

    /// <summary>The file name of an image's URI (percent-decoded), or null for an image in the file itself (a GLB
    /// chunk or a data URI) or a URI with no file name.</summary>
    static string? FileName(string? uri)
    {
        if (string.IsNullOrEmpty(uri) || uri.StartsWith(GltfNames.DataUriScheme, StringComparison.OrdinalIgnoreCase))
            return null;
        var name = Path.GetFileName(Uri.UnescapeDataString(uri).Replace('\\', '/'));
        return name.Length > 0 ? name : null;
    }

    // ---------------------------------------------------------------- the end of the read

    /// <summary>Keeps a sentence about what was left out for the end of the read: at most
    /// <see cref="GltfLimits.MaxSentences"/>, the rest only counted.</summary>
    void Note(string sentence)
    {
        if (_problems.Count < GltfLimits.MaxSentences)
            _problems.Add(sentence);
        else
            _notKept++;
    }

    /// <summary>Says what was left out, a sentence for each image, texture or material
    /// (<see cref="GltfLoader.Reading.Report"/>, which caps them for the file): called only when the read
    /// succeeds.</summary>
    public void ReportProblems()
    {
        foreach (var sentence in _problems) reading.Report(sentence);
        reading.ReportLeftOut(_notKept);
    }

    /// <summary>Frees the read's brushes and textures: the surfaces hold what they use.</summary>
    public void Free()
    {
        Cleanup.ForEach(_brushes.Values, b => b.Free());
        Cleanup.ForEach(_layers, t => t.Free());
        Cleanup.ForEach(_textures.Values, t => t.Free());
    }
}

namespace Bolt.Scene;

/// <summary>Why <see cref="World.LoadTerrain(string, Entity?, out TerrainLoadError)"/> made no terrain (each is a
/// runtime error of Blitz3D's <c>LoadTerrain</c>).</summary>
public enum TerrainLoadError
{
    /// <summary>A terrain was made.</summary>
    None,

    /// <summary>The file is missing or is not a BMP, PNG or JPG image that can be decoded ("Unable to load heightmap
    /// image").</summary>
    Unreadable,

    /// <summary>The image is not as wide as it is high ("Terrain must be square").</summary>
    NotSquare,

    /// <summary>The side is not a valid <see cref="Terrain.Size"/> (<see cref="Terrain.IsValidSize"/>; "Illegal
    /// terrain size").</summary>
    IllegalSize,
}

public sealed partial class World
{
    /// <summary>Images up to this many pixels are decoded before their size is judged, so that a file that cannot be
    /// decoded fails as unreadable whatever its size, as in Blitz3D (which loads the image first); larger ones are
    /// judged by the size their header claims, without decoding.</summary>
    const long DecodeFirstPixels = 1 << 22;

    /// <summary>Creates a flat terrain of <paramref name="size"/> x <paramref name="size"/> grid squares (Blitz3D's
    /// <c>CreateTerrain</c>) under <paramref name="parent"/>, or at the root.</summary>
    /// <remarks>Memory grows with the square of the size, as in Blitz3D (one byte of height and, for two triangles of the
    /// collision tree, four bytes a grid square): a size of 1024 needs about 5 MB, 16384 about 1.3 GB (more when
    /// drawn).</remarks>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="size"/> is not <see cref="Terrain.IsValidSize"/>
    /// (Blitz3D: "Illegal terrain size").</exception>
    /// <exception cref="ObjectDisposedException"><paramref name="parent"/> has been freed.</exception>
    /// <exception cref="ArgumentException"><paramref name="parent"/> belongs to another world.</exception>
    public Terrain CreateTerrain(int size, Entity? parent = null)
    {
        if (!Terrain.IsValidSize(size))
            throw new ArgumentOutOfRangeException(nameof(size), size, $"A terrain size is a power of two from 1 to {Terrain.MaxSize}.");
        CheckNewParent(parent);
        var terrain = new Terrain(this, Shift(size));
        terrain.AttachTo(parent);
        return terrain;
    }

    /// <summary>
    /// Loads a terrain from a heightmap image (Blitz3D's <c>LoadTerrain</c>, bbblitz3d.cpp <c>bbLoadTerrain</c>): as
    /// many grid squares a side as the image has pixels, the height of each grid point the largest of the pixel's
    /// red, green and blue over 255 (the manual says red; real Blitz3D takes the largest), the image's bottom row at
    /// z = 0. A BMP cut short loads with the missing pixels black, as in Blitz3D. Null when the file cannot be loaded
    /// or its image is not square with a side of <see cref="Terrain.IsValidSize"/>, with the reason in
    /// <paramref name="error"/>.
    /// </summary>
    /// <exception cref="ArgumentNullException"><paramref name="path"/> is null.</exception>
    /// <exception cref="ObjectDisposedException"><paramref name="parent"/> has been freed.</exception>
    /// <exception cref="ArgumentException"><paramref name="parent"/> belongs to another world.</exception>
    public Terrain? LoadTerrain(string path, Entity? parent, out TerrainLoadError error)
    {
        ArgumentNullException.ThrowIfNull(path);
        CheckNewParent(parent);

        int w, h;
        Color[]? pixels = null;
        try
        {
            (w, h) = Texture.ReadSize(path);
            if ((long)w * h <= DecodeFirstPixels) pixels = Texture.LoadPixels(path, out w, out h);
        }
        catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException
                                      or ArgumentException or NotSupportedException or OutOfMemoryException)
        {
            error = TerrainLoadError.Unreadable;
            return null;
        }
        if (w != h)
        {
            error = TerrainLoadError.NotSquare;
            return null;
        }
        if (!Terrain.IsValidSize(w))
        {
            error = TerrainLoadError.IllegalSize;
            return null;
        }
        Terrain terrain;
        try
        {
            if (pixels is null)
            {
                if (!FileCanHold(path, w, h))
                {
                    error = TerrainLoadError.Unreadable;
                    return null;
                }
                pixels = Texture.LoadPixels(path, w, (long)w * w, out var dw, out var dh);
                if (dw != w || dh != h) throw new InvalidDataException("The image's size changed while loading.");
            }
            terrain = new Terrain(this, Shift(w));
        }
        catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException
                                      or ArgumentException or NotSupportedException or OutOfMemoryException)
        {
            error = TerrainLoadError.Unreadable;
            return null;
        }

        for (var y = 0; y < h; ++y)
            for (var x = 0; x < w; ++x)
            {
                var c = pixels[y * w + x];
                int r = c.R, g = c.G, b = c.B;
                var p = (r > g ? (r > b ? r : b) : (g > b ? g : b)) / 255.0f;
                terrain.SetHeight(x, h - 1 - y, p, false);
            }
        terrain.AttachTo(parent);
        error = TerrainLoadError.None;
        return terrain;
    }

    /// <summary><see cref="LoadTerrain(string, Entity?, out TerrainLoadError)"/> without the reason.</summary>
    public Terrain? LoadTerrain(string path, Entity? parent = null) => LoadTerrain(path, parent, out _);

    /// <summary>
    /// Whether the file is long enough to hold a <paramref name="w"/> x <paramref name="h"/> image, for an image too
    /// large to decode before judging it (more than <see cref="DecodeFirstPixels"/>), so that a small file claiming a
    /// huge size is not decoded. A BMP with plain rows (uncompressed, or with bit fields: compression 3 or 6) must
    /// hold all its rows (unlike Blitz3D, which would fill the missing pixels black, as it still does here for
    /// smaller images); a run-length BMP (compression 1 or 2) at least two bytes for every 255 pixels; a PNG at
    /// least its rows at deflate's best ratio (about 1032 to 1, rows of one bit a pixel and a filter byte); a JPG at
    /// least one bit for every 8x8 block (the shortest code of one grey block of a progressive file). Anything else
    /// (another format the decoder knows, a BMP of another compression or with a header of an unknown kind) at least
    /// one byte for every <see cref="MostPixelsPerByte"/> pixels, more than any of them can pack. These are lower
    /// limits: a file that passes is decoded, and running out of memory then counts as unreadable.
    /// </summary>
    static bool FileCanHold(string path, int w, int h)
    {
        Span<byte> head = stackalloc byte[34];
        long length;
        using (var stream = File.OpenRead(path))
        {
            length = stream.Length;
            if (stream.ReadAtLeast(head, head.Length, throwOnEndOfStream: false) < head.Length) return false;
        }
        if (head[0] == 'B' && head[1] == 'M')
        {
            // Where the bit count and compression are depends on the header: the OS/2 BITMAPCOREHEADER (12 bytes) has
            // the bit count at 24 and no compression; the OS/2 2.x short header (16) the bit count at 28 and no
            // compression; BITMAPINFOHEADER (40), the headers extending it (52, 56, V4 108, V5 124) and the OS/2 2.x
            // full header (64) the bit count at 28 and the compression at 30. Unknown kinds are decoded.
            var headerSize = BitConverter.ToUInt32(head[14..]);
            int bits;
            switch (headerSize)
            {
                case 12:
                    bits = BitConverter.ToUInt16(head[24..]);
                    break;
                case 16:
                    bits = BitConverter.ToUInt16(head[28..]);
                    break;
                case 40 or 52 or 56 or 64 or 108 or 124:
                    bits = BitConverter.ToUInt16(head[28..]);
                    switch (BitConverter.ToUInt32(head[30..]))
                    {
                        case 0 or 3 or 6:   // BI_RGB, BI_BITFIELDS, BI_ALPHABITFIELDS: plain rows
                            break;
                        case 1 or 2:        // BI_RLE8, BI_RLE4: a pair of bytes gives at most 255 pixels
                            return length / 2 * 255 >= (long)w * h;
                        default:
                            return length * MostPixelsPerByte >= (long)w * h;
                    }
                    break;
                default:
                    return length * MostPixelsPerByte >= (long)w * h;
            }
            if (bits == 0) return false;   // no pixels in any row: cannot hold the image
            var offset = BitConverter.ToUInt32(head[10..]);
            var row = ((long)w * bits + 31) / 32 * 4;
            return offset + row * h <= length;
        }
        if (head[0] == 0x89 && head[1] == 'P' && head[2] == 'N' && head[3] == 'G')
            return length * 1032 >= (1 + ((long)w + 7) / 8) * h;
        if (head[0] == 0xFF && head[1] == 0xD8)
            return length * 8 >= (((long)w + 7) / 8) * (((long)h + 7) / 8);   // JPG: a bit for each 8x8 block
        return length * MostPixelsPerByte >= (long)w * h;
    }

    /// <summary>More pixels than one byte of any image format the decoder reads can give (the densest are PNG, judged
    /// on its own in <see cref="FileCanHold"/>, and GIF, whose 12-bit codes each give fewer than 4096 pixels): the
    /// least length asked of a file whose format has no closer limit.</summary>
    const int MostPixelsPerByte = 4096;

    static int Shift(int size)
    {
        var shift = 0;
        while ((1 << shift) < size) ++shift;
        return shift;
    }
}

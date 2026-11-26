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
                                      or ArgumentException or NotSupportedException)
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
        if (pixels is null)
        {
            try
            {
                pixels = Texture.LoadPixels(path, w, (long)w * w, out var dw, out var dh);
                if (dw != w || dh != h) throw new InvalidDataException("The image's size changed while loading.");
            }
            catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException
                                          or ArgumentException or NotSupportedException)
            {
                error = TerrainLoadError.Unreadable;
                return null;
            }
        }

        var terrain = new Terrain(this, Shift(w));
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

    static int Shift(int size)
    {
        var shift = 0;
        while ((1 << shift) < size) ++shift;
        return shift;
    }
}

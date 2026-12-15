namespace Bolt.Ui;

/// <summary>The textures the GUI draws with, shared by every <see cref="Gui"/> on the graphics device: the generated
/// rounded boxes, by radius and border in pixels, and the theme images, by full path. A texture not used for 120 GUI
/// frames (counted by the GUI's own clock, not <see cref="Frame"/>'s number) is freed; the textures of a device that is
/// gone are forgotten.</summary>
internal static class GuiTextures
{
    const long KeepFrames = 120;

    static readonly Dictionary<(int Radius, int Border), (Texture Texture, long LastUsed)> boxes = new();
    static readonly Dictionary<string, (Texture Texture, long LastUsed)> files = new(StringComparer.Ordinal);
    static object? device;

    /// <summary>How many times a theme image was read from disk; for tests.</summary>
    internal static int FileLoads { get; private set; }

    /// <summary>The size of a box texture's corner, in pixels: the larger of the radius and the border, at least
    /// 1.</summary>
    public static int CornerOf(int radius, int border) => Math.Max(1, Math.Max(radius, border));

    /// <summary>A white rounded box of a radius and border in pixels, made once. Its left half is the filled shape and
    /// its right half the border ring, each <c>2c + 1</c> pixels square with <c>c</c> from <see cref="CornerOf"/>: the
    /// middle row and column stretch. One pixel of gap lies between the halves.</summary>
    public static Texture Box(int radius, int border, long frame)
    {
        CheckDevice();
        var key = (radius, border);
        if (boxes.TryGetValue(key, out var found) && !found.Texture.IsDisposed)
        {
            boxes[key] = (found.Texture, frame);
            return found.Texture;
        }
        var texture = MakeBox(radius, border);
        boxes[key] = (texture, frame);
        return texture;
    }

    /// <summary>An image file as a texture, loaded once. A file that cannot be loaded throws as
    /// <see cref="Texture.Load"/> does.</summary>
    public static Texture File(string path, long frame)
    {
        CheckDevice();
        if (files.TryGetValue(path, out var found) && !found.Texture.IsDisposed)
        {
            files[path] = (found.Texture, frame);
            return found.Texture;
        }
        FileLoads++;
        var texture = Texture.Load(path);
        files[path] = (texture, frame);
        return texture;
    }

    static void CheckDevice()
    {
        GraphicsDevice.CheckThread();
        var current = GraphicsDevice.Require();
        if (ReferenceEquals(device, current))
            return;
        // The old device's GPU objects died with it; forget them without freeing anything.
        foreach (var entry in boxes.Values)
            entry.Texture.Abandon();
        foreach (var entry in files.Values)
            entry.Texture.Abandon();
        boxes.Clear();
        files.Clear();
        device = current;
    }

    static Texture MakeBox(int radius, int border)
    {
        int c = CornerOf(radius, border);
        int side = 2 * c + 1;
        int width = 2 * side + 1;
        var pixels = new Color[width * side];
        int inner = Math.Max(0, radius - border);
        const int samples = 4;
        for (int y = 0; y < side; y++)
        for (int x = 0; x < side; x++)
        {
            int fill = 0, ring = 0;
            for (int sy = 0; sy < samples; sy++)
            for (int sx = 0; sx < samples; sx++)
            {
                float px = x + (sx + 0.5f) / samples, py = y + (sy + 0.5f) / samples;
                if (!Inside(px, py, 0, side, radius))
                    continue;
                fill++;
                if (!Inside(px, py, border, side, inner))
                    ring++;
            }
            const int all = samples * samples;
            pixels[y * width + x] = new Color(255, 255, 255, (byte)(fill * 255 / all));
            pixels[y * width + side + 1 + x] = new Color(255, 255, 255, (byte)(ring * 255 / all));
        }
        for (int y = 0; y < side; y++)
            pixels[y * width + side] = new Color(255, 255, 255, 0);
        return Texture.Create(width, side, pixels);
    }

    // True when a point is inside a square from inset to size - inset with corners of a radius.
    static bool Inside(float x, float y, float inset, float size, float radius)
    {
        float lo = inset, hi = size - inset;
        if (x < lo || x > hi || y < lo || y > hi)
            return false;
        if (radius <= 0)
            return true;
        float cx = Math.Clamp(x, lo + radius, MathF.Max(lo + radius, hi - radius));
        float cy = Math.Clamp(y, lo + radius, MathF.Max(lo + radius, hi - radius));
        float dx = x - cx, dy = y - cy;
        return dx * dx + dy * dy <= radius * radius;
    }

    /// <summary>Frees the textures not used in the last 120 GUI frames; <paramref name="frame"/> is the GUI's
    /// clock.</summary>
    public static void Sweep(long frame)
    {
        if (!ReferenceEquals(device, GraphicsDevice.Current))
            return;
        SweepOld(boxes, frame);
        SweepOld(files, frame);
    }

    static void SweepOld<TKey>(Dictionary<TKey, (Texture Texture, long LastUsed)> cache, long frame) where TKey : notnull
    {
        if (cache.Count == 0)
            return;
        List<TKey>? old = null;
        foreach (var (key, entry) in cache)
            if (frame - entry.LastUsed >= KeepFrames)
                (old ??= []).Add(key);
        if (old == null)
            return;
        foreach (var key in old)
        {
            cache[key].Texture.Dispose();
            cache.Remove(key);
        }
    }
}

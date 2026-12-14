namespace Bolt.Ui;

/// <summary>The fonts the GUI has baked, by name and pixel size, shared by every <see cref="Gui"/> on the graphics
/// device. A font not used for 120 frames is freed; the fonts of a device that is gone are forgotten.</summary>
internal static class GuiFonts
{
    const long KeepFrames = 120;

    static readonly Dictionary<(string Name, int Pixels), (Font Font, long LastUsed)> fonts = new();
    static object? device;

    /// <summary>The font a theme names, at its size times the scale in whole pixels (at least 1). <c>builtin</c> is
    /// Bolt's built-in font; another name is a font file in the theme's folder, else an installed font, else the
    /// built-in font.</summary>
    public static Font Get(Theme theme, FontSpec spec, float scale, long frame)
    {
        GraphicsDevice.CheckThread();
        var current = GraphicsDevice.Require();
        if (!ReferenceEquals(device, current))
        {
            // The old device's GPU objects died with it; forget them without freeing anything.
            foreach (var entry in fonts.Values)
                entry.Font.Abandon();
            fonts.Clear();
            device = current;
        }
        int pixels = Math.Max(1, (int)MathF.Round(spec.Size * scale));
        string name = spec.Name == ThemeValues.BuiltinFont
            ? spec.Name
            : Path.GetFullPath(Path.Combine(theme.BaseFolder, spec.Name)) is var file && File.Exists(file)
                ? file
                : spec.Name;
        var key = (name, pixels);
        if (fonts.TryGetValue(key, out var found) && !found.Font.IsDisposed)
        {
            fonts[key] = (found.Font, frame);
            return found.Font;
        }
        var font = Load(name, pixels);
        fonts[key] = (font, frame);
        return font;
    }

    static Font Load(string name, int pixels)
    {
        if (name == ThemeValues.BuiltinFont)
            return Font.LoadBuiltIn(pixels);
        if (Path.IsPathFullyQualified(name) && File.Exists(name))
        {
            try { return Font.Load(name, pixels); }
            catch (Exception e) when (e is IOException or InvalidDataException or UnauthorizedAccessException)
            {
                return Font.LoadBuiltIn(pixels);
            }
        }
        return Font.LoadSystem(name, pixels) ?? Font.LoadBuiltIn(pixels);
    }

    /// <summary>Frees the fonts not used in the last 120 frames.</summary>
    public static void Sweep(long frame)
    {
        if (fonts.Count == 0 || !ReferenceEquals(device, GraphicsDevice.Current))
            return;
        List<(string, int)>? old = null;
        foreach (var (key, entry) in fonts)
            if (frame - entry.LastUsed >= KeepFrames)
                (old ??= []).Add(key);
        if (old == null)
            return;
        foreach (var key in old)
        {
            fonts[key].Font.Dispose();
            fonts.Remove(key);
        }
    }
}

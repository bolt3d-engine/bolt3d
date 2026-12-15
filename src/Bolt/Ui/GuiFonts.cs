namespace Bolt.Ui;

/// <summary>The fonts the GUI has baked, by name and pixel size, shared by every <see cref="Gui"/> on the graphics
/// device. A font not used for 120 GUI frames (counted by the GUI's own clock, not <see cref="Frame"/>'s number) is
/// freed; the fonts of a device that is gone are forgotten.</summary>
internal static class GuiFonts
{
    const long KeepFrames = 120;

    // The family names of the embedded GUI font's two weights.
    const string GuiFamily = "Inter", GuiSemiboldFamily = "Inter SemiBold";

    static readonly Dictionary<(string Name, int Pixels), (Font Font, long LastUsed)> fonts = new();
    static readonly Dictionary<(string Folder, string Name), string> resolved = new();
    static object? device;

    /// <summary>How many times a font name was looked up on disk; for tests.</summary>
    internal static int FileLookups { get; private set; }

    /// <summary>The font a theme names, at its size times the scale in whole pixels (at least 1). <c>builtin</c> is
    /// Bolt's built-in font (ProggyClean); <c>gui</c> and <c>gui-semibold</c>, and the family names <c>Inter</c> and
    /// <c>Inter SemiBold</c>, are the GUI's embedded font (these names match in any case); another name is a font file
    /// in the theme's folder, else an installed font, else the built-in font.</summary>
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
        var key = (Resolve(theme.BaseFolder, spec.Name), pixels);
        if (fonts.TryGetValue(key, out var found) && !found.Font.IsDisposed)
        {
            fonts[key] = (found.Font, frame);
            return found.Font;
        }
        var font = Load(key.Item1, pixels);
        fonts[key] = (font, frame);
        return font;
    }

    // A font name as loaded: builtin, gui or gui-semibold (named in any case), the full path of a file in the theme's
    // folder, or else the name of an installed font. The embedded fonts come before files and installed fonts, so a
    // theme naming Inter gets the same font on every computer. Looked up on disk once per folder and name.
    static string Resolve(string folder, string name)
    {
        if (Is(name, ThemeValues.BuiltinFont))
            return ThemeValues.BuiltinFont;
        if (Is(name, ThemeValues.GuiFont) || Is(name, GuiFamily))
            return ThemeValues.GuiFont;
        if (Is(name, ThemeValues.GuiSemiboldFont) || Is(name, GuiSemiboldFamily))
            return ThemeValues.GuiSemiboldFont;
        if (resolved.TryGetValue((folder, name), out string? found))
            return found;
        FileLookups++;
        string file = Path.GetFullPath(Path.Combine(folder, name));
        found = File.Exists(file) ? file : name;
        resolved[(folder, name)] = found;
        return found;
    }

    static bool Is(string name, string other) => name.Equals(other, StringComparison.OrdinalIgnoreCase);

    static Font Load(string name, int pixels)
    {
        if (name == ThemeValues.BuiltinFont)
            return Font.LoadBuiltIn(pixels);
        if (name == ThemeValues.GuiFont)
            return Font.LoadGui(pixels);
        if (name == ThemeValues.GuiSemiboldFont)
            return Font.LoadGui(pixels, semibold: true);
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

    /// <summary>Frees the fonts not used in the last 120 GUI frames; <paramref name="frame"/> is the GUI's
    /// clock.</summary>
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

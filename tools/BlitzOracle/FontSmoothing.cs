using System.Runtime.InteropServices;

namespace Bolt.Blitz.Oracle;

/// <summary>The Windows font smoothing (antialiasing) setting. Blitz3D programs that open a graphics window switch it off while they run
/// and restore it on a normal exit, so a killed program leaves the desktop without it. The oracle snapshots the setting before a run
/// and puts it back afterwards if it differs. Only the live setting is changed (SPIF_SENDCHANGE); neither the user profile nor the registry is written.</summary>
internal readonly record struct FontSmoothing(int Enabled, int Type)
{
    const uint GetFontSmoothing = 0x004A;
    const uint SetFontSmoothing = 0x004B;
    const uint GetFontSmoothingType = 0x200A;
    const uint SetFontSmoothingType = 0x200B;
    const uint SendChange = 2;

    /// <summary>The current setting, or null when it cannot be read (not Windows).</summary>
    public static FontSmoothing? Read()
    {
        if (!OperatingSystem.IsWindows())
            return null;
        var enabled = 0;
        var type = 0;
        if (!SystemParametersInfo(GetFontSmoothing, 0, ref enabled, 0) || !SystemParametersInfo(GetFontSmoothingType, 0, ref type, 0))
            return null;
        return new FontSmoothing(enabled, type);
    }

    /// <summary>Sets the setting back to <paramref name="snapshot"/> if it has changed since; does nothing for null.</summary>
    public static void Restore(FontSmoothing? snapshot)
    {
        if (snapshot is not { } wanted || Read() is not { } now || now == wanted)
            return;
        SystemParametersInfo(SetFontSmoothing, (uint)wanted.Enabled, IntPtr.Zero, SendChange);
        SystemParametersInfo(SetFontSmoothingType, 0, (IntPtr)wanted.Type, SendChange);
    }

    [DllImport("user32.dll", SetLastError = true)]
    static extern bool SystemParametersInfo(uint action, uint param, ref int value, uint winIni);

    [DllImport("user32.dll", SetLastError = true)]
    static extern bool SystemParametersInfo(uint action, uint param, IntPtr value, uint winIni);
}

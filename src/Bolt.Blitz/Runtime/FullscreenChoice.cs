namespace Bolt.Blitz;

/// <summary>Who decides whether a program's <c>Graphics</c> covers the screen.</summary>
public enum FullscreenChoice
{
    /// <summary>The program: mode 1 covers the screen, every other mode is a window. Alt+Enter switches while it runs.</summary>
    Program,

    /// <summary>Every <c>Graphics</c> covers the screen (<c>bolt run --fullscreen</c>). Alt+Enter switches while it runs.</summary>
    Always,

    /// <summary>The program always has a window, and Alt+Enter is an ordinary key (<c>bolt run --windowed</c>).</summary>
    Never,
}

internal static class FullscreenChoices
{
    /// <summary>The <c>Graphics</c> mode that asks for the whole screen. Mode 0 asks for it only in Blitz3D's release
    /// builds (bbgraphics.cpp, bbGraphics); in Bolt 0 is a window, in debug and release mode.</summary>
    public const int FullscreenMode = 1;

    /// <summary>The mode that asks for a window: of the default display, and after EndGraphics.</summary>
    public const int WindowMode = 2;

    public static bool Wants(this FullscreenChoice choice, int mode) => choice switch
    {
        FullscreenChoice.Always => true,
        FullscreenChoice.Never => false,
        _ => mode == FullscreenMode,
    };
}

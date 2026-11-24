namespace Bolt.Blitz.SmokeTests;

/// <summary>A fact that moves the real mouse pointer (MoveMouse warps it on the desktop): it runs only when
/// BOLT_INPUT_TESTS=1, since it takes the pointer from whoever uses the machine and a hand on the mouse can disturb it;
/// reported as skipped otherwise (xUnit 2 has no Assert.Skip).</summary>
public sealed class InputFactAttribute : FactAttribute
{
    public InputFactAttribute()
    {
        if (Environment.GetEnvironmentVariable("BOLT_INPUT_TESTS") != "1")
            Skip = "moves the real mouse pointer: set BOLT_INPUT_TESTS=1 to run";
    }
}

/// <summary>Why a test needing these font families cannot run here, or null when they are all installed.</summary>
static class InstalledFonts
{
    public static string? Missing(string[] families) =>
        families.FirstOrDefault(f => SystemFonts.Find(f) is null) is { } missing
            ? $"needs the {missing} font, which is not installed"
            : null;
}

/// <summary>A fact whose program loads TrueType fonts: skipped, with the reason, when one of the families is not installed
/// (LoadFont would fall back to another font and the expected metrics and pixels would not apply).</summary>
public sealed class FontsFactAttribute : FactAttribute
{
    public FontsFactAttribute(params string[] families)
    {
        if (InstalledFonts.Missing(families) is { } reason)
            Skip = reason;
    }
}

/// <summary>A theory whose programs load TrueType fonts: skipped, with the reason, when one of the families is not installed.</summary>
public sealed class FontsTheoryAttribute : TheoryAttribute
{
    public FontsTheoryAttribute(params string[] families)
    {
        if (InstalledFonts.Missing(families) is { } reason)
            Skip = reason;
    }
}

/// <summary>A theory over programs of the Blitz3D corpus: skipped, with the reason, when the corpus is neither cached
/// (%LOCALAPPDATA%/Bolt/corpus, or BOLT_CORPUS_DIR) nor downloadable. Deciding this fetches the corpus when it is not
/// cached yet.</summary>
public sealed class CorpusTheoryAttribute : TheoryAttribute
{
    public CorpusTheoryAttribute()
    {
        try
        {
            _ = Bolt.Blitz.Tests.Corpus.Root;
        }
        catch (Exception e) when (e is InvalidOperationException or IOException or UnauthorizedAccessException)
        {
            Skip = "the Blitz3D corpus is neither cached nor downloadable: " + e.Message;
        }
    }
}

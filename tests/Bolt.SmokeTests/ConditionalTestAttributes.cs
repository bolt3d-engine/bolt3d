using System.Reflection;
using Xunit.Sdk;

namespace Bolt.SmokeTests;

/// <summary>A fact that moves the real mouse pointer or posts key messages, which disturbs whoever is using the machine:
/// it runs only when BOLT_INPUT_TESTS=1.</summary>
public sealed class InputFactAttribute : FactAttribute
{
    public InputFactAttribute()
    {
        if (Environment.GetEnvironmentVariable("BOLT_INPUT_TESTS") != "1")
            Skip = "moves the real pointer or posts key messages: set BOLT_INPUT_TESTS=1 to run";
    }
}

/// <summary>A fact that needs an installed font family; skipped, with the family named, where it is not installed.</summary>
public sealed class InstalledFontFactAttribute : FactAttribute
{
    public InstalledFontFactAttribute(string family)
    {
        if (SystemFonts.Find(family) == null) Skip = $"the font family '{family}' is not installed on this machine";
    }
}

/// <summary>One row of a theory whose first argument is an installed font family; the row is skipped, with the family
/// named, where it is not installed.</summary>
public sealed class InstalledFontDataAttribute : DataAttribute
{
    private readonly object[] _row;

    public InstalledFontDataAttribute(string family, params object[] rest)
    {
        _row = [family, .. rest];
        if (SystemFonts.Find(family) == null) Skip = $"the font family '{family}' is not installed on this machine";
    }

    public override IEnumerable<object[]> GetData(MethodInfo testMethod) => [_row];
}

/// <summary>A fact that needs a font file in the Windows fonts folder.</summary>
public sealed class WindowsFontFileFactAttribute : FactAttribute
{
    public WindowsFontFileFactAttribute(string fileName)
    {
        var path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Fonts", fileName);
        if (!File.Exists(path)) Skip = $"'{path}' does not exist on this machine";
    }
}

/// <summary>A fact that needs an installed font collection (.ttc) with more than one face.</summary>
public sealed class FontCollectionFactAttribute : FactAttribute
{
    public FontCollectionFactAttribute()
    {
        if (!SystemFonts.All.Any(f => f.FaceIndex > 0)) Skip = "no .ttc collection with several faces is installed on this machine";
    }
}

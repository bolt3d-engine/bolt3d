namespace Bolt.Ide.Core;

/// <summary>Display titles of the command categories: one per implementing class, plus "Not implemented".</summary>
internal static class Categories
{
    public const string NotImplemented = "Not implemented";

    static readonly Dictionary<string, string> fixedTitles = new(StringComparer.Ordinal)
    {
        ["SoundEffectCommands"] = "Audio",
        ["World3DCommands"] = "3D world",
        ["CameraEffectCommands"] = "Camera effects",
        ["ConsoleCommands"] = "Console",
        ["MathCommands"] = "Maths",
        ["MathExtensionCommands"] = "Maths",
        ["BodyCommands"] = "Physics 2D",
        ["PhysicsCommands"] = "Physics 3D",
        ["JointCommands"] = "Physics 3D",
        ["Md2Commands"] = "MD2",
        ["BspCommands"] = "BSP",
        ["GuiCommands"] = "GUI",
    };

    /// <summary>The title of the category of the commands of the class <paramref name="className"/>.</summary>
    public static string Of(string className)
    {
        if (fixedTitles.TryGetValue(className, out var title))
            return title;
        const string suffix = "Commands";
        return className.EndsWith(suffix, StringComparison.Ordinal) && className.Length > suffix.Length
            ? className[..^suffix.Length]
            : className;
    }

    /// <summary>Display order: alphabetical, "Not implemented" last.</summary>
    public static IEnumerable<string> InDisplayOrder(IEnumerable<string> titles) =>
        titles.Distinct(StringComparer.Ordinal)
            .OrderBy(t => t == NotImplemented ? 1 : 0)
            .ThenBy(t => t, StringComparer.OrdinalIgnoreCase);
}

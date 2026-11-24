namespace Bolt.Blitz;

/// <summary>How a debugger shows the value of a <see cref="DebugVariable"/> (or one element of an array) as Blitz prints it.</summary>
internal static class BlitzDebugText
{
    /// <summary>An int or float as Str gives it, a string in quotes, Null for null, an object as Str of an object gives it
    /// ("[10,\"x\"]": its fields in brackets; "Null" for a deleted object).</summary>
    public static string Format(object? value) => value switch
    {
        null => "Null",
        int i => BlitzConvert.ToString(i),
        float f => BlitzConvert.ToString(f),
        string s => "\"" + s + "\"",
        BlitzObject o => BlitzObjects.ToText(o) is var text && text == "[NULL]" ? "Null" : text,
        _ => value.ToString() ?? "",
    };
}

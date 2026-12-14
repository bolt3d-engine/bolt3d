namespace Bolt.Audio;

/// <summary>The names the world reverb takes: OpenAL Soft's 26 standard presets.</summary>
public static class ReverbNames
{
    /// <summary>Every preset's own name, lower case without spaces.</summary>
    public static IReadOnlyList<string> All { get; } =
    [
        "generic", "paddedcell", "room", "bathroom", "livingroom", "stoneroom", "auditorium", "concerthall", "cave",
        "arena", "hangar", "carpetedhallway", "hallway", "stonecorridor", "alley", "forest", "city", "mountains",
        "quarry", "plain", "parkinglot", "sewerpipe", "underwater", "drugged", "dizzy", "psychotic",
    ];

    /// <summary>The preset a name means, read in any case with spaces ignored: its own name, "" for no reverb ("" or
    /// "off"), or null when there is no such preset. "hall" is "concerthall" and "corridor" is "stonecorridor".</summary>
    public static string? Canonical(string name)
    {
        var key = name.Replace(" ", "").ToLowerInvariant();
        return key switch
        {
            "" or "off" => "",
            "hall" => "concerthall",
            "corridor" => "stonecorridor",
            _ => All.Contains(key) ? key : null,
        };
    }
}

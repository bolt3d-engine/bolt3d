namespace Bolt.Blitz;

/// <summary>Marks a public static method as a Blitz command. The name defaults to the method name.</summary>
[AttributeUsage(AttributeTargets.Method)]
public sealed class BlitzCommandAttribute : Attribute
{
    public BlitzCommandAttribute() { }

    public BlitzCommandAttribute(string name) => Name = name;

    public string? Name { get; }
}

/// <summary>Marks a static class whose [BlitzCommand] methods are built in (found by reflection over this assembly).</summary>
[AttributeUsage(AttributeTargets.Class)]
internal sealed class BlitzCommandsAttribute : Attribute
{
    /// <summary>The class's commands are Bolt's own, which Blitz3D does not have ("extension commands"): no Blitz3D
    /// signature is checked for them, and their names must be neither Blitz3D's nor names the bundled programs use. A
    /// program's own function, array, type, variable or label of the same name wins over such a command, as over any
    /// command.</summary>
    public bool Extension { get; set; }
}

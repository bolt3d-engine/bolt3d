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
internal sealed class BlitzCommandsAttribute : Attribute;

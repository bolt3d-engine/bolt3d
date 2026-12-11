using Bolt.Blitz;
using Bolt.Ide.Core;

namespace Bolt.Ide.Tests.Core;

public class CommandCatalogTests
{
    static CommandInfo Get(string name)
    {
        Assert.True(CommandCatalog.Default.TryGet(name, out var command), name);
        return command;
    }

    [Fact]
    public void Catalog_HasEveryCompilerCommand()
    {
        var implementations = new CommandRegistry(CommandRegistry.BuiltInClasses);
        var expected = CommandTable.Blitz3D.Merge(implementations.All.Select(c => c.Signature)).Names
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var actual = CommandCatalog.Default.All.Select(c => c.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        Assert.Equal(expected.Count, CommandCatalog.Default.All.Count);
        Assert.True(expected.SetEquals(actual));
    }

    [Fact]
    public void Catalog_IsOrderedByName()
    {
        var names = CommandCatalog.Default.All.Select(c => c.Name).ToList();
        Assert.Equal(names.OrderBy(n => n, StringComparer.OrdinalIgnoreCase), names);
    }

    [Fact]
    public void Catalog_BoltCommandsAreThoseBlitz3DLacks()
    {
        Assert.All(CommandCatalog.Default.All, c =>
            Assert.Equal(!CommandTable.Blitz3D.TryGet(c.Name, out _), c.Origin == CommandOrigin.Bolt));
        Assert.Equal(CommandOrigin.Bolt, Get("CreateBody").Origin);
        Assert.Equal(CommandOrigin.Bolt, Get("EntityBody").Origin);
        Assert.Equal(CommandOrigin.Bolt, Get("LightShadows").Origin);
        Assert.Equal(CommandOrigin.Blitz3D, Get("Cls").Origin);
    }

    /// <summary>GetCameraZoom is Bolt's own and sits with Blitz3D's camera commands (decision 2 of the Milestone 5
    /// report), as CollisionForce sits with the collision commands.</summary>
    [Fact]
    public void Catalog_GetCameraZoomIsBoltsOwnInTheCameraCategory()
    {
        var command = Get("GetCameraZoom");
        Assert.Equal(CommandOrigin.Bolt, command.Origin);
        Assert.Equal("Camera", command.Category);
        Assert.Equal(Get("CameraZoom").Category, command.Category);
        Assert.True(command.ReturnsValue);
        Assert.Equal(TypeTag.Float, command.ReturnTag);
    }

    [Fact]
    public void Catalog_PhysicsCategories()
    {
        Assert.Equal("Physics 2D", Get("CreateBody").Category);
        Assert.Equal("Physics 3D", Get("EntityBody").Category);
        Assert.Equal("Physics 3D", Get("CreateHingeJoint").Category);
        Assert.DoesNotContain("Body", CommandCatalog.Default.Categories);
        Assert.DoesNotContain("Joint", CommandCatalog.Default.Categories);
        Assert.DoesNotContain("Physics", CommandCatalog.Default.Categories);
    }

    [Fact]
    public void Catalog_StopIsImplementedBecauseTheCompilerBuildsIt()
    {
        var command = Get("Stop");
        Assert.True(command.Implemented);
        Assert.Equal("System", command.Category);
        Assert.False(command.ReturnsValue);
    }

    [Fact]
    public void Catalog_MarksUnimplemented()
    {
        var command = Get("CallDLL");
        Assert.False(command.Implemented);
        Assert.Equal("Not implemented", command.Category);
        Assert.True(command.ReturnsValue);
        Assert.Equal(CommandOrigin.Blitz3D, command.Origin);
    }

    [Fact]
    public void Catalog_ReturnsValue()
    {
        Assert.True(Get("KeyHit").ReturnsValue);
        Assert.True(Get("LoadImage").ReturnsValue);
        Assert.False(Get("Graphics").ReturnsValue);
        Assert.False(Get("Color").ReturnsValue);
        Assert.False(Get("Flip").ReturnsValue);
        Assert.False(Get("LightShadows").ReturnsValue);
    }

    [Fact]
    public void Catalog_EveryBuiltInClassHasACategory()
    {
        Assert.All(CommandCatalog.Default.All, c => Assert.False(string.IsNullOrWhiteSpace(c.Category), c.Name));
        Assert.Equal("String", Get("Upper").Category);
        Assert.Equal("3D world", Get("UpdateWorld").Category);
        foreach (var type in CommandRegistry.BuiltInClasses)
            Assert.False(string.IsNullOrWhiteSpace(Categories.Of(type.Name)), type.Name);
        Assert.Contains("Not implemented", CommandCatalog.Default.Categories);
    }

    [Fact]
    public void Catalog_LookupIgnoresCase()
    {
        Assert.Equal("Graphics", Get("gRaPhIcS").Name);
        Assert.False(CommandCatalog.Default.TryGet("NoSuchCommand", out _));
    }

    [Fact]
    public void Catalog_Keywords()
    {
        var keywords = CommandCatalog.Default.Keywords;
        Assert.Contains("wend", keywords);
        Assert.Contains("function", keywords);
        Assert.True(Lexical.Keywords.SetEquals(keywords));
        Assert.Equal(keywords.OrderBy(k => k, StringComparer.Ordinal), keywords);
    }
}

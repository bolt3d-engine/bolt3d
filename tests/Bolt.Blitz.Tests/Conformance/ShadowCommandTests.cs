namespace Bolt.Blitz.Tests.Conformance;

/// <summary>The shadow commands (Milestone 5 task H5, <see cref="ShadowCommands"/>) where no window is needed: they are
/// Bolt's own extension commands, and a handle that is no entity is "Entity does not exist" in both modes, before any
/// 3D-mode check (as the light and entity commands of Blitz3D). Everything needing Graphics3D is in
/// Bolt.Blitz.SmokeTests/World3DShadowTests.cs.</summary>
[Collection(BlitzProgramsCollection.Name)]
public class ShadowCommandTests
{
    public static readonly TheoryData<string> Commands =
    [
        "LightShadows", "EntityCastShadows", "EntityReceiveShadows", "LightShadowSize", "LightShadowSoftness",
        "LightShadowDistance",
    ];

    [Theory]
    [MemberData(nameof(Commands))]
    public void Every_shadow_command_is_an_extension_command(string name)
    {
        var registry = new CommandRegistry(CommandRegistry.BuiltInClasses);
        Assert.True(registry.TryGet(name, out var command));
        Assert.True(command.IsExtension);
    }

    [Theory]
    [InlineData("LightShadows 7,1")]
    [InlineData("LightShadows 0,0")]
    [InlineData("EntityCastShadows 7,1")]
    [InlineData("EntityCastShadows 0,0")]
    [InlineData("EntityReceiveShadows 7,1")]
    [InlineData("EntityReceiveShadows 0,1")]
    [InlineData("LightShadowSize 7,512")]
    [InlineData("LightShadowSize 7,0")]
    [InlineData("LightShadowSoftness 7,1")]
    [InlineData("LightShadowSoftness 7,-1")]
    [InlineData("LightShadowDistance 7,50")]
    [InlineData("LightShadowDistance 7,0")]
    public void A_handle_that_is_no_entity_is_Entity_does_not_exist_in_both_modes(string source)
    {
        Assert.Equal("Entity does not exist", BlitzRun.Fails(source).BlitzMessage);
        var release = Assert.Throws<BlitzRuntimeException>(() => BlitzRun.Load(source, new TestHost(), debug: false).Run());
        Assert.Equal("Entity does not exist", release.BlitzMessage);
    }
}

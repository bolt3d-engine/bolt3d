namespace Bolt.Blitz.Tests.Conformance;

/// <summary>The surface commands of Milestone 5 (task S5) that need no window: their signatures, that they are Bolt's
/// own (extension) commands while TextureCoords stays Blitz3D's, and the bad-handle message in both debug modes, which
/// comes before any 3D-mode check (as debugTexture and debugEntity). What they do to the picture, and their range
/// errors, need Graphics3D and are in Bolt.Blitz.SmokeTests/World3DSurfaceTests.cs.</summary>
[Collection(BlitzProgramsCollection.Name)]
public class SurfaceCommandTests
{
    static string Describe(CommandSignature s) =>
        $"{s.Name}({string.Join(", ", s.Parameters.Select(p => $"{p.Tag} {p.Name}" + (p.DefaultText is null ? "" : $" = {p.DefaultText}")))})";

    [Theory]
    [InlineData("TextureRole", "TextureRole(% texture, % role)", true)]
    [InlineData("TextureDistortion", "TextureDistortion(% texture, # amount)", true)]
    [InlineData("TextureFresnel", "TextureFresnel(% texture, # facing, # power)", true)]
    [InlineData("EntitySway", "EntitySway(% entity, # amount, # speed)", true)]
    [InlineData("TextureCoords", "TextureCoords(% texture, % coords)", false)]
    public void The_commands_have_their_signatures(string name, string signature, bool extension)
    {
        var registry = new CommandRegistry(CommandRegistry.BuiltInClasses);
        Assert.True(registry.TryGet(name, out var command), name);
        Assert.Equal(signature, Describe(command.Signature));
        Assert.Equal(TypeTag.Int, command.Signature.ReturnTag);   // no result (void)
        Assert.Equal(extension, command.IsExtension);
    }

    [Theory]
    [InlineData("TextureRole 7,1", "Texture does not exist")]
    [InlineData("TextureRole 7,9", "Texture does not exist")]      // the handle is checked before the range
    [InlineData("TextureDistortion 7,0.1", "Texture does not exist")]
    [InlineData("TextureFresnel 7,0.1,2", "Texture does not exist")]
    [InlineData("TextureFresnel 7,0,0", "Texture does not exist")]
    [InlineData("TextureCoords 7,2", "Texture does not exist")]
    [InlineData("TextureCoords 7,3", "Texture does not exist")]
    [InlineData("EntitySway 7,0.1,1", "Entity does not exist")]
    [InlineData("EntitySway 7,0,0", "Entity does not exist")]
    public void A_handle_that_is_no_texture_or_entity_is_an_error_in_both_modes(string source, string message)
    {
        Assert.Equal(message, BlitzRun.Fails(source).BlitzMessage);
        var release = Assert.Throws<BlitzRuntimeException>(() => BlitzRun.Load(source, new TestHost(), debug: false).Run());
        Assert.Equal(message, release.BlitzMessage);
    }
}

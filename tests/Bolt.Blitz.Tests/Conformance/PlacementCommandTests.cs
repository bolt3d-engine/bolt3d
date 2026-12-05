namespace Bolt.Blitz.Tests.Conformance;

/// <summary><c>MirrorEntity</c> and <c>CopyEntityInstance</c> (Milestone 5, Bolt's extension commands) where no window is
/// needed: their signatures, and a handle that is no entity being "Entity does not exist" in both modes, as for
/// CopyEntity (no 3D mode is checked before the handles). Everything that needs entities is in
/// Bolt.Blitz.SmokeTests/World3DPlacementTests.cs.</summary>
[Collection(BlitzProgramsCollection.Name)]
public class PlacementCommandTests
{
    static CommandSignature Signature(string name)
    {
        var registry = new CommandRegistry(CommandRegistry.BuiltInClasses);
        return Assert.Single(registry.All, c => string.Equals(c.Signature.Name, name, StringComparison.OrdinalIgnoreCase)).Signature;
    }

    [Fact]
    public void MirrorEntity_takes_three_entities()
    {
        var s = Signature("MirrorEntity");
        Assert.Equal(["entity", "source", "surface"], s.Parameters.Select(p => p.Name));
        Assert.All(s.Parameters, p => Assert.Equal(TypeTag.Int, p.Tag));
        Assert.All(s.Parameters, p => Assert.Null(p.DefaultText));
    }

    [Fact]
    public void CopyEntityInstance_has_CopyEntity_s_signature()
    {
        var ours = Signature("CopyEntityInstance");
        var copy = Signature("CopyEntity");
        Assert.Equal(copy.ReturnTag, ours.ReturnTag);
        Assert.Equal(TypeTag.Int, ours.ReturnTag);
        Assert.Equal(copy.Parameters.Select(p => (p.Name, p.Tag, p.DefaultText)), ours.Parameters.Select(p => (p.Name, p.Tag, p.DefaultText)));
        Assert.Equal(["entity", "parent"], ours.Parameters.Select(p => p.Name));
    }

    [Theory]
    [InlineData("MirrorEntity 1,2,3")]
    [InlineData("MirrorEntity 0,0,0")]
    [InlineData("x=CopyEntityInstance(1)")]
    [InlineData("x=CopyEntityInstance(1,2)")]
    [InlineData("x=CopyEntityInstance(0)")]
    public void A_handle_that_is_no_entity_is_Entity_does_not_exist_in_both_modes(string source)
    {
        Assert.Equal("Entity does not exist", BlitzRun.Fails(source).BlitzMessage);
        var release = Assert.Throws<BlitzRuntimeException>(() => BlitzRun.Load(source, new TestHost(), debug: false).Run());
        Assert.Equal("Entity does not exist", release.BlitzMessage);
    }
}

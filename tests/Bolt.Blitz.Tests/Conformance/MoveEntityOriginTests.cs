namespace Bolt.Blitz.Tests.Conformance;

/// <summary><c>MoveEntity</c>'s optional fifth argument, the origin (Milestone 5), where no window is needed: the
/// command's signature is Blitz3D's with the origin added at the end, defaulting to 0, and a handle that is no entity is
/// "Entity does not exist" in both modes whichever argument it is in. The numbers need Graphics3D and are in
/// Bolt.Blitz.SmokeTests/World3DEntityMoveOriginTests.cs; the maths in Bolt.Tests' MoveWithOriginTests.</summary>
[Collection(BlitzProgramsCollection.Name)]
public class MoveEntityOriginTests
{
    [Fact]
    public void The_origin_is_an_optional_integer_after_Blitz3D_parameters()
    {
        var registry = new CommandRegistry(CommandRegistry.BuiltInClasses);
        var ours = Assert.Single(registry.All, c => string.Equals(c.Signature.Name, "MoveEntity", StringComparison.OrdinalIgnoreCase)).Signature;
        Assert.True(CommandTable.Blitz3D.TryGet("MoveEntity", out var theirs));
        Assert.Equal(theirs.Parameters.Count + 1, ours.Parameters.Count);
        Assert.Equal(theirs.Parameters.Select(p => p.Tag), ours.Parameters.Take(theirs.Parameters.Count).Select(p => p.Tag));
        var origin = ours.Parameters[^1];
        Assert.Equal(TypeTag.Int, origin.Tag);
        Assert.Equal("origin", origin.Name);
        Assert.Equal(0, int.Parse(origin.DefaultText!, System.Globalization.CultureInfo.InvariantCulture));
    }

    [Theory]
    [InlineData("MoveEntity 7,1,2,3,0")]
    [InlineData("MoveEntity 7,1,2,3,7")]
    [InlineData("MoveEntity 7,1,2,3,8")]
    public void A_handle_that_is_no_entity_is_Entity_does_not_exist_in_both_modes(string source)
    {
        Assert.Equal("Entity does not exist", BlitzRun.Fails(source).BlitzMessage);
        var release = Assert.Throws<BlitzRuntimeException>(() => BlitzRun.Load(source, new TestHost(), debug: false).Run());
        Assert.Equal("Entity does not exist", release.BlitzMessage);
    }
}

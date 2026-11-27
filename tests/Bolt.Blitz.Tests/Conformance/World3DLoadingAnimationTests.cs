namespace Bolt.Blitz.Tests.Conformance;

/// <summary>The loading and animation commands (Task B1) that need no window: LoaderMatrix before Graphics3D (Blitz3D has
/// no 3D-mode check there; Graphics3D starts from the default matrices anyway), the 3D-mode check of LoadMesh and
/// LoadAnimMesh (debugParent calls debug3d), and the bad-handle message of the commands taking an entity (debugObject,
/// which does not check the 3D mode first). Texts from bbblitz3d.cpp's debug build. Everything needing Graphics3D is in
/// Bolt.Blitz.SmokeTests (World3DLoadingTests, World3DAnimationTests).</summary>
[Collection(BlitzProgramsCollection.Name)]
public class World3DLoadingAnimationTests
{
    [Fact]
    public void LoaderMatrix_needs_no_3D_mode() =>
        Assert.Equal("ok\n", BlitzRun.Output("LoaderMatrix \"x\",-1,0,0,0,1,0,0,0,1\nPrint \"ok\""));

    [Theory]
    [InlineData("Print LoadMesh(\"a.x\")")]
    [InlineData("Print LoadAnimMesh(\"a.x\")")]
    public void Loading_needs_the_3D_mode(string call) =>
        Assert.Contains("3D Graphics mode not set", BlitzRun.Fails(call).Message);

    [Theory]
    [InlineData("Print LoadAnimSeq(7,\"a.x\")")]
    [InlineData("Animate 7")]
    [InlineData("SetAnimTime 7,1")]
    [InlineData("SetAnimKey 7,0")]
    [InlineData("Print AddAnimSeq(7,1)")]
    [InlineData("Print ExtractAnimSeq(7,0,1)")]
    [InlineData("Print AnimSeq(7)")]
    [InlineData("Print AnimTime(7)")]
    [InlineData("Print AnimLength(7)")]
    [InlineData("Print Animating(7)")]
    public void A_bad_entity_handle_is_Entity_does_not_exist(string call) =>
        Assert.Contains("Entity does not exist", BlitzRun.Fails(call).Message);
}

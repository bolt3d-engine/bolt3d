namespace Bolt.Blitz.Tests.Conformance;

/// <summary>The entity commands that need no window (Task B2): VectorYaw/VectorPitch and the TForm commands between world
/// spaces (bbblitz3d.cpp checks neither the 3D mode nor, for handle 0, an entity), and the bad-handle messages, which come
/// before any 3D-mode check (debugEntity does not call debug3d). Everything needing Graphics3D is in
/// Bolt.Blitz.SmokeTests/World3DEntityTests.cs. The printed values were confirmed on Blitz3D 1.98 (BOLT_ORACLE=1); the
/// error texts come from bbblitz3d.cpp's debug build (the oracle runs the release build, which has no such checks).</summary>
[Collection(BlitzProgramsCollection.Name)]
public class World3DEntityTests
{
    [Fact]
    public void VectorYaw_and_VectorPitch_need_no_3D_mode() =>
        Assert.Equal("-18.4349 -32.3115\n0.0 0.0\n0.0 -90.0 0.0 90.0\n90.0 0.0 -180.0 0.0\n", BlitzRun.Output("""
            Print VectorYaw(1,2,3)+" "+VectorPitch(1,2,3)
            Print VectorYaw(0,0,0)+" "+VectorPitch(0,0,0)
            Print VectorYaw(0,1,0)+" "+VectorPitch(0,1,0)+" "+VectorYaw(0,-1,0)+" "+VectorPitch(0,-1,0)
            Print VectorYaw(-1,0,0)+" "+VectorPitch(-1,0,0)+" "+VectorYaw(0,0,-1)+" "+VectorPitch(0,0,-1)
            """));

    /// <summary>TFormed starts at 0,0,0 and keeps the last result; world to world changes nothing but TFormNormal's
    /// normalizing, and a zero normal normalizes to NaN (Blitz3D's result, kept).</summary>
    [Fact]
    public void TForm_between_world_spaces_needs_no_3D_mode() =>
        Assert.Equal("0.0 0.0 0.0\n1.0 2.0 3.0\n1.0 2.0 3.0\n-1.0 0.5 2.0\n0.267261 0.534522 0.801784\nNaN NaN NaN\n", BlitzRun.Output("""
            Tf
            TFormPoint 1,2,3,0,0 : Tf
            Tf
            TFormVector -1,0.5,2,0,0 : Tf
            TFormNormal 1,2,3,0,0 : Tf
            TFormNormal 0,0,0,0,0 : Tf
            Function Tf()
                Print TFormedX()+" "+TFormedY()+" "+TFormedZ()
            End Function
            """));

    [Theory]
    [InlineData("CopyEntity 7")]
    [InlineData("FreeEntity 7")]
    [InlineData("HideEntity 7")]
    [InlineData("ShowEntity 7")]
    [InlineData("EntityParent 7,0")]
    [InlineData("Print CountChildren(7)")]
    [InlineData("Print GetChild(7,1)")]
    [InlineData("Print FindChild(7,\"a\")")]
    [InlineData("Print GetParent(7)")]
    [InlineData("Print EntityX(7)")]
    [InlineData("Print EntityY(7,1)")]
    [InlineData("Print EntityZ(7)")]
    [InlineData("Print EntityPitch(7)")]
    [InlineData("Print EntityYaw(7,1)")]
    [InlineData("Print EntityRoll(7)")]
    [InlineData("Print GetMatElement(7,0,0)")]
    [InlineData("TFormPoint 1,2,3,7,0")]
    [InlineData("TFormVector 1,2,3,0,7")]
    [InlineData("TFormNormal 1,2,3,7,0")]
    [InlineData("Print EntityDistance(7,7)")]
    [InlineData("Print DeltaYaw(7,7)")]
    [InlineData("Print DeltaPitch(7,7)")]
    [InlineData("MoveEntity 7,1,1,1")]
    [InlineData("TranslateEntity 7,1,1,1")]
    [InlineData("ScaleEntity 7,1,1,1")]
    [InlineData("RotateEntity 7,1,1,1")]
    [InlineData("PointEntity 7,7")]
    [InlineData("AlignToVector 7,1,0,0,1")]
    [InlineData("NameEntity 7,\"a\"")]
    [InlineData("Print EntityName(7)")]
    [InlineData("Print EntityClass(7)")]
    [InlineData("EntityOrder 7,1")]
    [InlineData("EntityAlpha 7,1")]
    [InlineData("EntityShininess 7,1")]
    [InlineData("EntityBlend 7,1")]
    [InlineData("EntityFX 7,1")]
    [InlineData("EntityAutoFade 7,1,2")]
    [InlineData("Print EntityInView(7,7)")]
    public void A_handle_that_is_no_entity_is_Entity_does_not_exist_in_both_modes(string source)
    {
        Assert.Equal("Entity does not exist", BlitzRun.Fails(source).BlitzMessage);
        var release = Assert.Throws<BlitzRuntimeException>(() => BlitzRun.Load(source, new TestHost(), debug: false).Run());
        Assert.Equal("Entity does not exist", release.BlitzMessage);
    }

    [Theory]
    [InlineData("CreatePivot()")]
    [InlineData("CreateSphere()")]
    [InlineData("CreateCylinder()")]
    [InlineData("CreateCone()")]
    [InlineData("CreateSphere(1)")]
    public void Creating_an_entity_without_Graphics3D_is_an_error(string source) =>
        Assert.Equal("3D Graphics mode not set", BlitzRun.Fails(source).BlitzMessage);

    [Fact]
    public void FreeEntity_0_does_nothing() => Assert.Equal("ok\n", BlitzRun.Output("FreeEntity 0\nPrint \"ok\""));
}

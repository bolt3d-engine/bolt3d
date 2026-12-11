namespace Bolt.Blitz.Tests.Conformance;

/// <summary>The camera and light commands that need no window (Task B5): ProjectedX/Y/Z before any CameraProject
/// (bbProjectedX has no 3D-mode check; confirmed on Blitz3D 1.98 with BOLT_ORACLE=1), and the bad-handle message, which
/// comes before any 3D-mode check (debugCamera and debugLight call debugEntity first, which does not call debug3d). The
/// numbers of CameraProject need Graphics3D and are in Bolt.Blitz.SmokeTests/World3DCameraTests.cs.</summary>
[Collection(BlitzProgramsCollection.Name)]
public class World3DCameraTests
{
    [Fact]
    public void ProjectedX_Y_Z_are_0_before_any_CameraProject_and_need_no_3D_mode() =>
        Assert.Equal("0.0 0.0 0.0\n", BlitzRun.Output("Print ProjectedX()+\" \"+ProjectedY()+\" \"+ProjectedZ()"));

    [Theory]
    [InlineData("CameraViewport 7,0,0,10,10")]
    [InlineData("CameraClsColor 7,1,2,3")]
    [InlineData("CameraClsMode 7,0,0")]
    [InlineData("CameraRange 7,1,10")]
    [InlineData("CameraZoom 7,2")]
    [InlineData("z#=GetCameraZoom(7)")]
    [InlineData("CameraProjMode 7,2")]
    [InlineData("CameraFogMode 7,1")]
    [InlineData("CameraFogColor 7,1,2,3")]
    [InlineData("CameraFogRange 7,1,10")]
    [InlineData("CameraProject 7,1,2,3")]
    [InlineData("LightColor 7,1,2,3")]
    [InlineData("LightRange 7,10")]
    [InlineData("LightConeAngles 7,10,20")]
    public void A_handle_that_is_no_entity_is_Entity_does_not_exist_in_both_modes(string source)
    {
        Assert.Equal("Entity does not exist", BlitzRun.Fails(source).BlitzMessage);
        var release = Assert.Throws<BlitzRuntimeException>(() => BlitzRun.Load(source, new TestHost(), debug: false).Run());
        Assert.Equal("Entity does not exist", release.BlitzMessage);
    }
}

using Bolt.Scene;

namespace Bolt.Blitz.SmokeTests;

/// <summary>CameraClipPlane (Milestone 5, Bolt's own command): the surface it sets, 0 and freeing the surface switching it
/// off, and the errors. Its picture is the effect scene <c>clipplane.bb</c> (<see cref="World3DEffectSceneTests"/>).</summary>
[Collection(WindowCollection.Name)]
[Trait("Category", "Gpu")]
public sealed class World3DClipPlaneTests
{
    public static class Probes
    {
        /// <summary>The handle of the camera's clip surface, 0 for none.</summary>
        [BlitzCommand] public static int ProbeClipSurface(BlitzRuntime runtime, int camera)
        {
            var state = Blitz3DState.Of(runtime);
            return state.Camera(camera).ClipSurface is { } surface ? state.HandleOf(surface) : 0;
        }
    }

    [Fact]
    public void The_surface_is_set_switched_off_by_0_and_forgotten_when_freed() =>
        Assert.Equal("1\n0\n1\n0\n", GraphicsRun.Run("""
            Graphics3D 160,120,0,2
            cam=CreateCamera()
            water=CreatePivot()
            CameraClipPlane cam,water
            Print ProbeClipSurface(cam)=water
            CameraClipPlane cam,0
            Print ProbeClipSurface(cam)
            CameraClipPlane cam,water
            Print ProbeClipSurface(cam)=water
            FreeEntity water
            RenderWorld
            Print ProbeClipSurface(cam)
            """, null, typeof(Probes)).Output);

    [Theory]
    [InlineData("c=CreateCube() : CameraClipPlane c,c", "Entity is not a camera")]
    [InlineData("c=CreateCamera() : CameraClipPlane c,12345", "Entity does not exist")]
    [InlineData("c=CreateCamera() : p=CreatePivot() : FreeEntity p : CameraClipPlane c,p", "Entity does not exist")]
    [InlineData("c=CreateCamera() : FreeEntity c : CameraClipPlane c,0", "Entity does not exist")]
    public void CameraClipPlane_on_the_wrong_entity_is_an_error(string source, string message) =>
        Assert.Equal(message, GraphicsRun.Fails("Graphics3D 160,120,0,2\n" + source).BlitzMessage);

    [Fact]
    public void Without_Graphics3D_there_is_no_camera() =>   // as the other camera commands
        Assert.Equal("Entity does not exist", GraphicsRun.Fails("Graphics 160,120,0,2\nCameraClipPlane 1,0").BlitzMessage);
}

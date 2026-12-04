namespace Bolt.Blitz.Tests.Conformance;

/// <summary>The camera effect commands (Milestone 5, Bolt's own) that need no window: a handle that is no camera effect,
/// the 3D-mode check of the commands that make one, and FreeEffect 0. Everything needing Graphics3D is in
/// Bolt.Blitz.SmokeTests/World3DCameraEffectTests.cs. There is no real Blitz3D to compare with.</summary>
[Collection(BlitzProgramsCollection.Name)]
public class CameraEffectCommandTests
{
    /// <summary>The error in debug mode and in release mode (the checks are always on).</summary>
    static string FailsInBothModes(string source)
    {
        var debug = BlitzRun.Fails(source).BlitzMessage;
        var release = Assert.Throws<BlitzRuntimeException>(() => BlitzRun.Load(source, new TestHost(), debug: false).Run());
        Assert.Equal(debug, release.BlitzMessage);
        return debug;
    }

    [Theory]
    [InlineData("FreeEffect 7")]
    [InlineData("EffectEnable 7,1")]
    [InlineData("GlowThreshold 7,0.5")]
    [InlineData("GlowStrength 7,1")]
    [InlineData("GlowRadius 7,4")]
    [InlineData("BlurRadius 7,4")]
    [InlineData("DepthOfFieldFocus 7,10")]
    [InlineData("DepthOfFieldRange 7,5")]
    [InlineData("DepthOfFieldRadius 7,6")]
    [InlineData("ColorFilterTint 7,255,0,0")]
    [InlineData("ColorFilterBrightness 7,1")]
    [InlineData("ColorFilterContrast 7,1")]
    [InlineData("ColorFilterSaturation 7,1")]
    [InlineData("WobbleTexture 7,0")]
    [InlineData("WobbleStrength 7,0.01")]
    [InlineData("WobbleSpeed 7,1")]
    [InlineData("GodRaysLight 7,0")]
    [InlineData("GodRaysStrength 7,0.5")]
    [InlineData("GodRaysLength 7,0.5")]
    [InlineData("EffectFloat 7,\"uA\",1")]
    [InlineData("EffectVector 7,\"uA\",1,2")]
    [InlineData("EffectVector 7,\"uA\",1,2,3,4")]
    [InlineData("EffectColor 7,\"uA\",1,2,3")]
    [InlineData("EffectTexture 7,\"uA\",0")]
    public void A_handle_that_is_no_camera_effect_is_Camera_effect_does_not_exist(string source) =>
        Assert.Equal("Camera effect does not exist", FailsInBothModes(source));

    /// <summary>The camera is checked first, as an entity (the effect handle is not looked at).</summary>
    [Theory]
    [InlineData("AddCameraEffect 7,8")]
    [InlineData("RemoveCameraEffect 7,8")]
    public void Adding_to_a_handle_that_is_no_entity_is_Entity_does_not_exist(string source) =>
        Assert.Equal("Entity does not exist", FailsInBothModes(source));

    [Theory]
    [InlineData("e=CreateGlow()")]
    [InlineData("e=CreateBlur()")]
    [InlineData("e=CreateDepthOfField()")]
    [InlineData("e=CreateColorFilter()")]
    [InlineData("e=CreateWobble()")]
    [InlineData("e=CreateGodRays()")]
    [InlineData("e=CreateEdgeSmoothing()")]
    [InlineData("e=LoadEffect(\"grey.glsl\")")]
    public void Making_a_camera_effect_needs_the_3D_mode(string source) =>
        Assert.Equal("3D Graphics mode not set", FailsInBothModes(source));

    /// <summary>FreeEffect 0 is ignored, as FreeTexture 0 is, without a 3D mode too.</summary>
    [Fact]
    public void FreeEffect_0_does_nothing()
    {
        var host = new TestHost();
        BlitzRun.Load("FreeEffect 0\nPrint \"done\"", host).Run();
        Assert.Equal("done\n", host.Output.ToString());
    }

    /// <summary>A program's own function with a camera effect command's name wins (Review Focus 1).</summary>
    [Fact]
    public void A_program_function_named_like_a_camera_effect_command_wins()
    {
        var host = new TestHost();
        BlitzRun.Load("""
            Print CreateGlow(3)
            FreeEffect 1
            Function CreateGlow(x) : Return x*2 : End Function
            Function FreeEffect(x) : Print "mine " + x : End Function
            """, host).Run();
        Assert.Equal("6\nmine 1\n", host.Output.ToString());
    }
}

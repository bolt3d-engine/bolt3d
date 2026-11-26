namespace Bolt.Blitz.Tests.Conformance;

/// <summary>ActiveTextures and Stats3D without a window. Neither has a 3D-mode check in bbblitz3d.cpp: before Graphics3D
/// they read Blitz3D's globals, which are 0 (confirmed on Blitz3D 1.98, 2026-11-26). Stats3D reports collision and terrain
/// statistics, which Bolt does not have yet: 0 for every type (Blitz3D reads past its ten numbers for a type outside
/// 0..9; Bolt answers 0 there too). The counts with textures alive need Graphics3D and are in
/// Bolt.Blitz.SmokeTests/World3DTextureTests.cs.</summary>
[Collection(BlitzProgramsCollection.Name)]
public class World3DStatsTests
{
    [Fact]
    public void ActiveTextures_and_Stats3D_are_0_before_Graphics3D() =>
        Assert.Equal("0 0.0\n", BlitzRun.Output("Print ActiveTextures()+\" \"+Stats3D(0)"));

    [Fact]
    public void Stats3D_is_0_for_every_type() =>
        Assert.Equal("0.0 0.0 0.0 0.0\n",
            BlitzRun.Output("Print Stats3D(0)+\" \"+Stats3D(1)+\" \"+Stats3D(2)+\" \"+Stats3D(9)"));

    /// <summary>Not sent to real Blitz3D: there a type outside 0..9 reads memory past the array (it printed 1.5708).</summary>
    [Fact]
    public void Stats3D_is_0_for_a_type_out_of_range()
    {
        var host = new TestHost();
        BlitzRun.Load("Print Stats3D(-1)+\" \"+Stats3D(10)", host).Run();
        Assert.Equal("0.0 0.0\n", host.Output.ToString());
    }
}

namespace Bolt.Blitz.SmokeTests;

/// <summary>What Milestone 5's foundation wires between the Blitz layer and the world: RenderWorld gives the world the
/// program's clock (<see cref="Bolt.Scene.World.Time"/>, seconds, from MilliSecs), and a warning the engine raises
/// (<see cref="Bolt.Scene.World.Warning"/>) goes to the debug log once per run, in debug mode only. Bolt-only: real
/// Blitz3D has neither.</summary>
[Collection(WindowCollection.Name)]
[Trait("Category", "Gpu")]
public sealed class World3DEngineSeamTests
{
    [Fact]
    public void RenderWorld_gives_the_world_the_programs_clock_in_seconds()
    {
        var (_, output) = GraphicsRun.Run("""
            Graphics3D 64,64,0,2
            cam=CreateCamera()
            Print ProbeWorldTime()
            Delay 40
            t0=MilliSecs()
            RenderWorld
            t1=MilliSecs()
            t#=ProbeWorldTime()*1000
            Print (t0>=40) And (t>=t0-1) And (t<=t1+1)
            """, null, typeof(EngineSeamProbe));
        Assert.Equal("0.0\n1\n", output);
    }

    const string EightCubeLayers = """
        Graphics3D 64,64,0,2
        cam=CreateCamera()
        cube=CreateCube()
        PositionEntity cube,0,0,4
        tex=CreateTexture(8,8,1+128)
        For i=0 To 7
            EntityTexture cube,tex,0,i
        Next
        RenderWorld
        RenderWorld
        Print "done"
        """;

    static string DebugLogOf(bool debug)
    {
        var log = new StringWriter { NewLine = "\n" };
        var previous = Console.Error;
        GraphicsRun.OnGpu(() => Console.SetError(log));
        try
        {
            Assert.Equal("done\n", GraphicsRun.RunWithOptions(o => o.Debug = debug, EightCubeLayers).Output);
        }
        finally
        {
            GraphicsRun.OnGpu(() => Console.SetError(previous));
        }
        return log.ToString();
    }

    [Fact]
    public void A_surface_with_eight_cube_layers_draws_and_warns_once_in_debug_mode() =>
        Assert.Equal("A surface can show at most 7 cube-map layers: the cube map in the eighth texture layer in use is not drawn\n",
            DebugLogOf(debug: true));

    [Fact]
    public void The_engines_warning_is_not_written_in_release_mode() => Assert.Equal("", DebugLogOf(debug: false));
}

/// <summary>Reads the run's world for <see cref="World3DEngineSeamTests"/>.</summary>
[BlitzCommands]
public static class EngineSeamProbe
{
    [BlitzCommand] public static float ProbeWorldTime(BlitzRuntime runtime) => Blitz3DState.Of(runtime).World.Time;
}

using Bolt.Blitz.Oracle;
using static Bolt.Tests.Scene.Collision.PickingOracle;

namespace Bolt.Blitz.SmokeTests;

/// <summary>
/// The pick commands (Task M3 B2) as Blitz programs: the picking programs of the scene layer's oracle tests
/// (<c>PickingOracle</c>, shared with tests/Bolt.Tests) run unchanged through Bolt's commands and compared with what real
/// Blitz3D 1.98 printed for them (tools/BlitzOracle, 2026-11-26/27); with BOLT_ORACLE=1 each program runs on real
/// Blitz3D again and is checked against the same recording. Error texts are Blitz3D's debug-mode texts (debug3d,
/// debugEntity, debugObject, debugCamera); the error tests are Bolt-only.
/// </summary>
[Collection(WindowCollection.Name)]
[Trait("Category", "Gpu")]
public sealed class World3DPickTests
{
    public static TheoryData<string> Scenarios => new() { "p1", "p2", "p3", "p4", "p5" };

    static (string Body, string Printed) Scenario(string name) => name switch
    {
        "p1" => (P1Program, P1Printed),
        "p2" => (P2Program, P2Printed),
        "p3" => (P3Program, P3Printed),
        "p4" => (P4Program, P4Printed),
        "p5" => (P5Program, P5Printed),
        _ => throw new ArgumentOutOfRangeException(nameof(name)),
    };

    [Theory]
    [MemberData(nameof(Scenarios))]
    public void The_recorded_picking_programs_print_what_Blitz3D_printed(string name)
    {
        var (body, printed) = Scenario(name);
        var source = Header + "\n" + body;
        Printed.Assert(printed, GraphicsRun.Run(source).Output, "Bolt");
        if (Printed.UseOracle) Printed.Assert(printed, Blitz3DOracle.Run(source, drawText: true), "Blitz3D");
    }

    /// <summary>The pick commands return the handle the program holds for the entity hit, and PickedSurface the handle
    /// GetSurface gives; EntityPickMode's obscurer defaults to on (the cube hides the pivot behind it from the camera,
    /// and the camera from the pivot, until it is made a non-obscurer).</summary>
    [Fact]
    public void Picks_return_the_programs_own_handles() => Printed.Check("""
        Graphics3D 320,240,0,2
        cube=CreateCube() : PositionEntity cube,0.3,0.1,5 : EntityPickMode cube,2
        p=CreatePivot() : PositionEntity p,0,0,10
        e=LinePick(0,0,0,0,0,20)
        Print (e=cube)+" "+(PickedEntity()=cube)+" "+(PickedSurface()=GetSurface(cube,1))+" "+PickedTriangle()+" "+PickedTime()
        cam=CreateCamera()
        Print (CameraPick(cam,160,120)=cube)+" "+(EntityPick(cam,20)=cube)+" "+EntityVisible(cam,p)+" "+EntityVisible(p,cam)
        EntityPickMode cube,2,0
        Print EntityVisible(cam,p)
        End
        """, """
        1 1 1 1 0.2
        1 1 0 0
        1
        """);

    /// <summary>Blitz3D's pick state is a static of bbblitz3d.cpp: before the first Graphics3D it holds time 1 and
    /// triangle 65535; Graphics3D resets it; closing the 3D mode (Graphics) keeps the last values.</summary>
    [Fact]
    public void The_pick_state_outside_the_3D_mode() => Printed.Check("""
        Graphics 320,240,0,2
        Print PickedX()+" "+PickedNZ()+" "+PickedTime()+" "+PickedEntity()+" "+PickedSurface()+" "+PickedTriangle()
        Graphics3D 320,240,0,2
        cube=CreateCube() : PositionEntity cube,0.3,0.1,5 : EntityPickMode cube,2
        e=LinePick(0,0,0,0,0,20)
        Graphics 320,240,0,2
        Print PickedX()+" "+PickedZ()+" "+PickedNZ()+" "+PickedTime()+" "+PickedTriangle()
        Graphics3D 320,240,0,2
        Print PickedX()+" "+PickedZ()+" "+PickedNZ()+" "+PickedTime()+" "+PickedEntity()+" "+PickedSurface()+" "+PickedTriangle()
        End
        """, """
        0.0 0.0 1.0 0 0 65535
        0.0 4.0 -1.0 0.2 1
        0.0 0.0 0.0 1.0 0 0 65535
        """);

    // ---------------------------------------------------------------- Review Focus 2: the picked entity freed

    /// <summary>The picked entity freed: PickedEntity and PickedSurface give 0 (real Blitz3D gives the freed entity's
    /// old handle and a dangling surface pointer: a memory accident Bolt does not imitate); the other values stay.
    /// Bolt-only.</summary>
    [Fact]
    public void A_picked_entity_freed_afterwards()
    {
        var output = GraphicsRun.Run("""
            Graphics3D 320,240,0,2
            cube=CreateCube() : PositionEntity cube,0.3,0.1,5 : EntityPickMode cube,2
            e=LinePick(0,0,0,0,0,20)
            FreeEntity cube
            Print PickedEntity()+" "+PickedSurface()+" "+PickedZ()+" "+PickedTime()+" "+PickedTriangle()
            """).Output;
        Assert.Equal("0 0 4.0 0.2 1\n", output);
    }

    // ---------------------------------------------------------------- errors

    static string Error(string source) => GraphicsRun.Fails(source).BlitzMessage;

    const string Setup = """
        Graphics3D 320,240,0,2
        cube=CreateCube()

        """;

    [Theory]
    [InlineData("EntityPickMode 999,1")]
    [InlineData("x=EntityPick(999,10)")]
    [InlineData("x=CameraPick(999,0,0)")]
    [InlineData("x=EntityVisible(999,cube)")]
    [InlineData("x=EntityVisible(cube,999)")]
    public void A_bad_entity_handle_does_not_exist(string call) =>
        Assert.Equal("Entity does not exist", Error(Setup + call));

    [Fact]
    public void CameraPick_needs_a_camera() =>
        Assert.Equal("Entity is not a camera", Error(Setup + "x=CameraPick(cube,0,0)"));

    [Fact]
    public void LinePick_needs_Graphics3D() =>
        Assert.Equal("3D Graphics mode not set", Error("Graphics 320,240,0,2\nx=LinePick(0,0,0,0,0,1)"));
}

using System.Globalization;
using Bolt.Blitz.Oracle;
using static Bolt.Tests.Scene.Collision.CollideLoopOracle;

namespace Bolt.Blitz.SmokeTests;

/// <summary>
/// The collision commands (Task M3 B2) as Blitz programs: the collide-loop programs of the scene layer's oracle tests
/// (<c>CollideLoopOracle</c>, shared with tests/Bolt.Tests) run unchanged through Bolt's commands and compared with what
/// real Blitz3D 1.98 printed for them (tools/BlitzOracle, 2026-11-26/27); with BOLT_ORACLE=1 each program runs on real
/// Blitz3D again and its output is checked against the same recording. Error texts are Blitz3D's debug-mode texts from
/// bbblitz3d.cpp (debugObject, debugColl, bbEntityType), or Bolt's own where Blitz3D has none; the error tests are
/// Bolt-only (the oracle runs the release build, which has no checks).
/// </summary>
/// <remarks>A value written <c>~v</c> in an expected output is a known x87 difference (owner's ruling of 2026-11-26;
/// the list is in the C2 report and in <c>CollideLoopOracle</c>): compared within 1e-4 (relative, absolute below 1).
/// Every other value must print exactly the same.</remarks>
[Collection(WindowCollection.Name)]
[Trait("Category", "Gpu")]
public sealed class World3DCollisionTests
{
    // ---------------------------------------------------------------- the recorded programs

    /// <summary>The recorded programs: x1 and x2 define their own helpers and run with the header only; the others
    /// use the shared library.</summary>
    public static TheoryData<string> Scenarios => new()
    {
        "x1", "x2", "x3", "s1", "s2", "s3", "s4", "s5", "s6", "s7", "s8", "s9", "s10", "s11", "s12", "s13", "t1", "s14", "s15",
    };

    static (string Body, string Printed, bool Library) Scenario(string name) => name switch
    {
        "x1" => (X1Program, X1Printed, false),
        "x2" => (X2Program, X2Printed, false),
        "x3" => (X3Program, X3Printed, true),
        "s1" => (S1Program, S1Printed, true),
        "s2" => (S2Program, S2Printed, true),
        "s3" => (S3Program, S3Printed, true),
        "s4" => (S4Program, S4Printed, true),
        "s5" => (S5Program, S5Printed, true),
        "s6" => (S6Program, S6Printed, true),
        "s7" => (S7Program, S7Printed, true),
        "s8" => (S8Program, S8Printed, true),
        "s9" => (S9Program, S9Printed, true),
        "s10" => (S10Program, S10Printed, true),
        "s11" => (S11Program, S11Printed, true),
        "s12" => (S12Program, S12Printed, true),
        "s13" => (S13Program, S13Printed, true),
        "t1" => (T1Program, T1Printed, true),
        "s14" => (S14Program, S14Printed, true),
        "s15" => (S15Program, S15Printed, true),
        _ => throw new ArgumentOutOfRangeException(nameof(name)),
    };

    /// <summary>What Bolt prints where it differs from real Blitz3D on purpose. s11 frees the destination "ball" after
    /// "toBall" collided with it: real Blitz3D's <c>CollisionEntity</c> still returns the freed entity's old handle (a
    /// dangling pointer), Bolt's returns 0, so the record prints "0" for the other entity and the comparison with the
    /// old handle is 0.</summary>
    static string BoltPrinted(string name, string printed)
    {
        printed = printed.Replace("\r\n", "\n");
        if (name != "s11")
            return printed;
        const string blitz = "0.666667 ball 0 65535\nafter free 0 1";
        Assert.Contains(blitz, printed);
        return printed.Replace(blitz, "0.666667 0 0 65535\nafter free 0 0");
    }

    [Theory]
    [MemberData(nameof(Scenarios))]
    public void The_recorded_collide_loop_programs_print_what_Blitz3D_printed(string name)
    {
        var (body, printed, library) = Scenario(name);
        var source = Header + "\n" + (library ? Library + "\n" : "") + body + "\nEnd\n";
        Printed.Assert(BoltPrinted(name, printed), GraphicsRun.Run(source).Output, "Bolt");
        if (Printed.UseOracle) Printed.Assert(printed.Replace("\r\n", "\n"), Blitz3DOracle.Run(source, drawText: true), "Blitz3D");
    }

    // ---------------------------------------------------------------- UpdateWorld runs the collisions

    /// <summary>A sphere falling onto a cube, colliding by polygons and sliding, comes to rest on the cube's top face
    /// (y 1 plus its radius) and records the hit; <c>EntityCollided</c> and <c>CollisionEntity</c> give back the cube's
    /// own handle and <c>CollisionSurface</c> the handle <c>GetSurface</c> gives.</summary>
    [Fact]
    public void A_falling_sphere_stops_on_a_cube() => Printed.Check("""
        Graphics3D 320,240,0,2
        cube=CreateCube() : PositionEntity cube,0.3,0,0.1 : EntityType cube,2
        ball=CreateSphere() : PositionEntity ball,0,5,0 : EntityType ball,1
        Collisions 1,2,2,2
        For i=1 To 20
            TranslateEntity ball,0,-0.5,0
            UpdateWorld
        Next
        Print EntityY(ball)+" "+CountCollisions(ball)+" "+(EntityCollided(ball,2)=cube)+" "+(CollisionEntity(ball,1)=cube)
        Print CollisionX(ball,1)+" "+CollisionY(ball,1)+" "+CollisionZ(ball,1)+" "+CollisionNY(ball,1)+" "+CollisionTime(ball,1)
        Print (CollisionSurface(ball,1)=GetSurface(cube,1))+" "+CollisionTriangle(ball,1)+" "+GetEntityType(ball)+" "+GetEntityType(cube)
        Print CountCollisions(cube)+" "+(CollisionEntity(cube,1)=ball)+" "+(EntityCollided(cube,1)=ball)+" "+(CollisionSurface(cube,1)=GetSurface(cube,1))
        End
        """, """
        2.001 1 1 1
        0.0 1.0 0.0 1.0 0.00199986
        1 9 1 2
        1 1 1 1
        """);

    // ---------------------------------------------------------------- settings through commands

    /// <summary>EntityType with its recursive flag and GetEntityType; EntityRadius with the y radius 0 meaning the x one;
    /// EntityBox; ResetEntity forgetting the records and the move; ClearCollisions removing the rules. The box hit's
    /// CollisionTriangle is 0, not 65535: the wall's polygon test ran first in the same step and found triangle 0, and a
    /// nearer box hit does not reset the triangle (Blitz3D's shared Collision, as the scene layer's s14).</summary>
    [Fact]
    public void Types_radii_boxes_resets_and_rules() => Printed.Check("""
        Graphics3D 320,240,0,2
        p=CreatePivot() : c=CreatePivot(p) : g=CreatePivot(c)
        EntityType p,5,True : Print GetEntityType(p)+" "+GetEntityType(c)+" "+GetEntityType(g)
        EntityType c,7 : Print GetEntityType(p)+" "+GetEntityType(c)+" "+GetEntityType(g)
        EntityType p,0,1 : Print GetEntityType(p)+" "+GetEntityType(c)+" "+GetEntityType(g)
        EntityType p,999 : Print GetEntityType(p)
        wall=CreateCube() : PositionEntity wall,-0.3,-0.1,5 : EntityType wall,2
        b=CreatePivot() : EntityType b,1 : EntityRadius b,0.5,0
        Collisions 1,2,2,1
        MoveEntity b,0,0,10 : UpdateWorld
        Print EntityZ(b)+" "+CountCollisions(b)
        ResetEntity b : Print CountCollisions(b)
        PositionEntity b,0,0,0 : ResetEntity b
        EntityRadius b,0.5,2 : MoveEntity b,0,0,10 : UpdateWorld
        Print EntityZ(b)+" "+CountCollisions(b)
        PositionEntity b,0,0,0 : ResetEntity b
        Collisions 1,3,3,1
        bx=CreatePivot() : PositionEntity bx,0,0,3 : EntityType bx,3 : EntityBox bx,-1,-1,-1,2,2,1.5
        EntityRadius b,0.5 : MoveEntity b,0,0,10 : UpdateWorld
        Print EntityZ(b)+" "+CountCollisions(b)+" "+(CollisionEntity(b,1)=bx)+" "+CollisionTriangle(b,1)
        ClearCollisions
        PositionEntity b,0,0,0 : ResetEntity b
        MoveEntity b,0,0,10 : UpdateWorld
        Print EntityZ(b)+" "+CountCollisions(b)
        End
        """, """
        5 5 5
        5 7 5
        0 0 0
        999
        3.499 1
        0
        3.499 1
        1.499 1 1 0
        10.0 0
        """);

    // ---------------------------------------------------------------- Review Focus 2: freeing in the middle of things

    /// <summary>A destination freed after the update that recorded the hit: the source's record keeps its values,
    /// <c>CollisionEntity</c> gives 0 and <c>CollisionSurface</c> 0 (the freed mesh's surface), <c>EntityCollided</c>
    /// finds nothing (real Blitz3D returns the freed entity's old handle from <c>CollisionEntity</c> and a dangling
    /// surface pointer: a memory accident Bolt does not imitate). The freed entity's own handle is "Entity does not
    /// exist" for <c>CountCollisions</c> and <c>CollisionX</c>. Bolt-only (Blitz3D's values here are dangling
    /// pointers).</summary>
    [Fact]
    public void A_collided_with_entity_freed_after_the_update()
    {
        var output = GraphicsRun.Run("""
            Graphics3D 320,240,0,2
            wall=CreateCube() : PositionEntity wall,-0.3,-0.1,5 : EntityType wall,2
            b=CreatePivot() : EntityType b,1
            Collisions 1,2,2,1
            MoveEntity b,0,0,10 : UpdateWorld
            Print CountCollisions(b)+" "+(CollisionEntity(b,1)=wall)+" "+(CollisionSurface(b,1)<>0)+" "+(EntityCollided(b,2)=wall)
            FreeEntity wall
            Print CountCollisions(b)+" "+CollisionEntity(b,1)+" "+CollisionSurface(b,1)+" "+EntityCollided(b,2)
            Print CollisionX(b,1)+" "+CollisionY(b,1)+" "+CollisionZ(b,1)+" "+CollisionNZ(b,1)+" "+CollisionTime(b,1)+" "+CollisionTriangle(b,1)
            UpdateWorld
            Print CountCollisions(b)
            """).Output;
        Assert.Equal("1 1 1 1\n1 0 0 0\n0.0 0.0 4.0 -1.0 0.3 0\n0\n", output);

        Assert.Equal("Entity does not exist", Error("""
            Graphics3D 320,240,0,2
            wall=CreateCube() : EntityType wall,2
            FreeEntity wall
            n=CountCollisions(wall)
            """));
        Assert.Equal("Entity does not exist", Error("""
            Graphics3D 320,240,0,2
            wall=CreateCube() : EntityType wall,2
            b=CreatePivot() : EntityType b,1 : PositionEntity b,0,0,-5
            Collisions 1,2,2,1
            MoveEntity b,0,0,10 : UpdateWorld
            FreeEntity wall
            x#=CollisionX(wall,1)
            """));
    }

    /// <summary>The source freed: its handle is gone; the destination keeps the record, which names no entity.</summary>
    [Fact]
    public void A_source_freed_after_the_update_leaves_the_destinations_record_without_an_entity()
    {
        var output = GraphicsRun.Run("""
            Graphics3D 320,240,0,2
            wall=CreateCube() : PositionEntity wall,-0.3,-0.1,5 : EntityType wall,2
            b=CreatePivot() : EntityType b,1
            Collisions 1,2,2,1
            MoveEntity b,0,0,10 : UpdateWorld
            Print CountCollisions(wall)+" "+(CollisionEntity(wall,1)=b)+" "+(CollisionSurface(wall,1)=GetSurface(wall,1))
            FreeEntity b
            Print CountCollisions(wall)+" "+CollisionEntity(wall,1)+" "+EntityCollided(wall,1)+" "+CollisionZ(wall,1)
            """).Output;
        Assert.Equal("1 1 1\n1 0 0 4.0\n", output);
    }

    // ---------------------------------------------------------------- errors

    static string Error(string source) => GraphicsRun.Fails(source).BlitzMessage;

    const string Setup = """
        Graphics3D 320,240,0,2
        wall=CreateCube() : PositionEntity wall,-0.3,-0.1,5 : EntityType wall,2
        b=CreatePivot() : EntityType b,1
        Collisions 1,2,2,1
        MoveEntity b,0,0,10 : UpdateWorld

        """;

    /// <summary>debugColl: the index counts from 1 to CountCollisions, else "Collision index out of range", for every
    /// command that takes one; an entity with no collisions has no valid index.</summary>
    [Theory]
    [InlineData("x#=CollisionX(b,{0})")]
    [InlineData("x#=CollisionY(b,{0})")]
    [InlineData("x#=CollisionZ(b,{0})")]
    [InlineData("x#=CollisionNX(b,{0})")]
    [InlineData("x#=CollisionNY(b,{0})")]
    [InlineData("x#=CollisionNZ(b,{0})")]
    [InlineData("x#=CollisionTime(b,{0})")]
    [InlineData("x=CollisionEntity(b,{0})")]
    [InlineData("x=CollisionSurface(b,{0})")]
    [InlineData("x=CollisionTriangle(b,{0})")]
    public void A_collision_index_outside_1_to_the_count_is_out_of_range(string call)
    {
        foreach (var index in new[] { "0", "2", "-1" })
            Assert.Equal("Collision index out of range", Error(Setup + string.Format(CultureInfo.InvariantCulture, call, index)));
        Assert.Equal("Collision index out of range",
            Error(Setup + "q=CreatePivot()\n" + string.Format(CultureInfo.InvariantCulture, call.Replace("(b,", "(q,"), "1")));
    }

    /// <summary>debugObject: every command taking an entity says "Entity does not exist" for a handle that is not one
    /// (checked before the index).</summary>
    [Theory]
    [InlineData("EntityType 999,1")]
    [InlineData("x=GetEntityType(999)")]
    [InlineData("EntityRadius 999,1")]
    [InlineData("EntityBox 999,0,0,0,1,1,1")]
    [InlineData("ResetEntity 999")]
    [InlineData("x=EntityCollided(999,1)")]
    [InlineData("x=CountCollisions(999)")]
    [InlineData("x#=CollisionX(999,0)")]
    [InlineData("x#=CollisionY(999,1)")]
    [InlineData("x#=CollisionZ(999,1)")]
    [InlineData("x#=CollisionNX(999,1)")]
    [InlineData("x#=CollisionNY(999,1)")]
    [InlineData("x#=CollisionNZ(999,1)")]
    [InlineData("x#=CollisionTime(999,1)")]
    [InlineData("x=CollisionEntity(999,1)")]
    [InlineData("x=CollisionSurface(999,1)")]
    [InlineData("x=CollisionTriangle(999,1)")]
    public void A_bad_entity_handle_does_not_exist(string call) =>
        Assert.Equal("Entity does not exist", Error(Setup + call));

    /// <summary>bbEntityType: "EntityType ID must be in the range 0...999", after the entity check; with the recursive
    /// flag too.</summary>
    [Theory]
    [InlineData("EntityType b,-1")]
    [InlineData("EntityType b,1000")]
    [InlineData("EntityType b,1000,1")]
    public void An_entity_type_outside_0_to_999_is_refused(string call) =>
        Assert.Equal("EntityType ID must be in the range 0...999", Error(Setup + call));

    /// <summary>Collisions with a type outside 0..999: Blitz3D has no check (it writes outside its table of 1000 rule
    /// lists); Bolt raises its own "Collisions type must be in the range 0...999". Method and response are not
    /// checked (any other method never hits, any other response slides, as in Blitz3D).</summary>
    [Theory]
    [InlineData("Collisions -1,2,2,1")]
    [InlineData("Collisions 1000,2,2,1")]
    [InlineData("Collisions 1,-1,2,1")]
    [InlineData("Collisions 1,1000,2,1")]
    public void A_collision_rule_with_a_type_outside_0_to_999_is_refused(string call) =>
        Assert.Equal("Collisions type must be in the range 0...999", Error(Setup + call));

    /// <summary>Collisions and ClearCollisions need the 3D mode (debug3d).</summary>
    [Theory]
    [InlineData("Collisions 1,2,2,1")]
    [InlineData("ClearCollisions")]
    public void The_rule_commands_need_Graphics3D(string call) =>
        Assert.Equal("3D Graphics mode not set", Error("Graphics 320,240,0,2\n" + call));

    /// <summary>Method and response values Blitz3D does not know are kept: an unknown method never hits.</summary>
    [Fact]
    public void An_unknown_method_never_hits() => Printed.Check("""
        Graphics3D 320,240,0,2
        wall=CreateCube() : PositionEntity wall,-0.3,-0.1,5 : EntityType wall,2
        b=CreatePivot() : EntityType b,1
        Collisions 1,2,7,9
        MoveEntity b,0,0,10 : UpdateWorld
        Print EntityZ(b)+" "+CountCollisions(b)
        End
        """, """
        10.0 0
        """);
}

/// <summary>The comparison of a printed transcript with the recorded one, for the collision and pick tests.</summary>
static class Printed
{
    public static bool UseOracle
    {
        get
        {
            if (Environment.GetEnvironmentVariable("BOLT_ORACLE") != "1") return false;
            global::Xunit.Assert.True(Blitz3DOracle.IsAvailable, "BOLT_ORACLE=1 but real Blitz3D was not found.");
            return true;
        }
    }

    /// <summary>Runs <paramref name="source"/> in Bolt, and on real Blitz3D with BOLT_ORACLE=1, and checks each output
    /// against <paramref name="expected"/>.</summary>
    public static void Check(string source, string expected)
    {
        Assert(expected, GraphicsRun.Run(source).Output, "Bolt");
        if (UseOracle) Assert(expected, Blitz3DOracle.Run(source, drawText: true), "Blitz3D");
    }

    public static void Assert(string expected, string actual, string who)
    {
        var e = Lines(expected);
        var a = Lines(actual);
        var mismatches = new List<string>();
        for (var n = 0; n < Math.Max(e.Length, a.Length); n++)
        {
            var el = n < e.Length ? e[n] : "<none>";
            var al = n < a.Length ? a[n] : "<none>";
            if (!LineMatches(el, al)) mismatches.Add($"line {n + 1}: expected [{el}], {who} printed [{al}]");
        }
        global::Xunit.Assert.True(mismatches.Count == 0, string.Join("\n", mismatches.Take(200)));
    }

    static string[] Lines(string text) =>
        text.Replace("\r\n", "\n").Split('\n').Select(l => l.Trim()).Where(l => l.Length > 0).ToArray();

    static bool LineMatches(string expected, string actual)
    {
        var e = expected.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var a = actual.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        if (e.Length != a.Length) return false;
        for (var n = 0; n < e.Length; n++)
        {
            // Off Windows x64 every number gets the tolerance of the ~ values: the C library's sines and ARM64's vector
            // instructions round the last digit differently (docs/testing.md).
            if (!e[n].StartsWith('~') && (Recordings.ReferenceMaths || e[n] == a[n]))
            {
                if (e[n] != a[n]) return false;
                continue;
            }
            if (!float.TryParse(e[n].TrimStart('~'), NumberStyles.Float, CultureInfo.InvariantCulture, out var ev) ||
                !float.TryParse(a[n], NumberStyles.Float, CultureInfo.InvariantCulture, out var av))
                return false;
            if (MathF.Abs(av - ev) > 1e-4f * MathF.Max(1, MathF.Abs(ev))) return false;
        }
        return true;
    }
}

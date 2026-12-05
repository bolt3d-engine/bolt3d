using System.Globalization;

namespace Bolt.Blitz.SmokeTests;

/// <summary>
/// <c>MoveEntity entity, x#, y#, z# [, origin]</c> (Milestone 5, Bolt's extension; Blitz3D has no fifth argument, so there
/// is no oracle): with an origin, the entity lands at (x, y, z) measured from the origin's world position along its world
/// axes, its scale ignored, the entity's rotation left alone. Origin 0 or the entity itself is the four-argument command,
/// whose Blitz3D numbers <see cref="World3DEntityTests"/> checks. The maths in detail is in Bolt.Tests' MoveWithOriginTests;
/// these tests need Graphics3D to create entities, hence a window.
/// </summary>
[Collection(WindowCollection.Name)]
[Trait("Category", "Gpu")]
public sealed class World3DEntityMoveOriginTests
{
    /// <summary>The program of World3DEntityTests' transform test that moves a turned child of a turned, scaled parent,
    /// with <c>{0}</c> after its MoveEntity's arguments.</summary>
    const string MoveUnderAParent = """
        Graphics3D 320,240,0,2
        p=CreatePivot()
        PositionEntity p,3,-2,5 : RotateEntity p,30,45,60 : ScaleEntity p,2,0.5,1.5
        m=CreatePivot(p) : RotateEntity m,10,20,30
        MoveEntity m,1,2,3{0}
        MoveEntity m,-0.5,0.25,7{0}
        Print EntityX(m)+" "+EntityY(m)+" "+EntityZ(m)
        Print EntityX(m,1)+" "+EntityY(m,1)+" "+EntityZ(m,1)
        Print EntityPitch(m)+" "+EntityYaw(m)+" "+EntityRoll(m)
        """;

    static string Output(string source) => GraphicsRun.Run(source).Output;

    /// <summary>Each line of <paramref name="actual"/> holds the numbers of the same line of
    /// <paramref name="expected"/>, within 1e-5 (relative above 1).</summary>
    static void Numbers(string expected, string actual)
    {
        var e = expected.Trim().Split('\n');
        var a = actual.Replace("\r\n", "\n").Trim().Split('\n');
        Assert.True(e.Length == a.Length, $"expected {e.Length} lines, got:\n{actual}");
        for (var n = 0; n < e.Length; n++)
        {
            var ev = e[n].Trim().Split(' ').Select(s => float.Parse(s, CultureInfo.InvariantCulture)).ToArray();
            var av = a[n].Trim().Split(' ').Select(s => float.Parse(s, CultureInfo.InvariantCulture)).ToArray();
            Assert.True(ev.Length == av.Length, $"line {n + 1}: expected [{e[n]}], got [{a[n]}]");
            for (var i = 0; i < ev.Length; i++)
                Assert.True(MathF.Abs(ev[i] - av[i]) <= 1e-5f * MathF.Max(1, MathF.Abs(ev[i])),
                    $"line {n + 1}: expected [{e[n]}], got [{a[n]}]");
        }
    }

    [Fact]
    public void Origin_0_and_the_entity_itself_print_what_the_four_argument_command_prints()
    {
        var four = Output(string.Format(CultureInfo.InvariantCulture, MoveUnderAParent, ""));
        Assert.Equal(four, Output(string.Format(CultureInfo.InvariantCulture, MoveUnderAParent, ",0")));
        Assert.Equal(four, Output(string.Format(CultureInfo.InvariantCulture, MoveUnderAParent, ",m")));
    }

    /// <summary>Yaw 90 turns the origin's X axis to +Z and its Z axis to -X; its scale changes nothing; the moved entity's
    /// rotation stays.</summary>
    [Fact]
    public void An_origin_turned_90_degrees_measures_along_its_axes_without_its_scale() => Numbers("""
        -1 0 1
        -1 0 1
        10 20 30
        """, Output("""
        Graphics3D 320,240,0,2
        o=CreatePivot() : PositionEntity o,1,0,0 : RotateEntity o,0,90,0
        e=CreatePivot() : RotateEntity e,10,20,30
        MoveEntity e,1,0,2,o
        Print EntityX(e,1)+" "+EntityY(e,1)+" "+EntityZ(e,1)
        ScaleEntity o,2,3,4
        PositionEntity e,5,5,5
        MoveEntity e,1,0,2,o
        Print EntityX(e,1)+" "+EntityY(e,1)+" "+EntityZ(e,1)
        Print EntityPitch(e)+" "+EntityYaw(e)+" "+EntityRoll(e)
        """));

    /// <summary>The entity under a turned, scaled parent lands at the world point (its local position is what the parent
    /// makes of it); its local and global rotation stay.</summary>
    [Fact]
    public void A_parented_entity_lands_at_the_world_point() => Numbers("""
        -1 0 1
        10 20 30
        """, Output("""
        Graphics3D 320,240,0,2
        p=CreatePivot() : PositionEntity p,-4,1,2 : RotateEntity p,-20,100,5 : ScaleEntity p,1,3,0.25
        e=CreatePivot(p) : PositionEntity e,1,2,3 : RotateEntity e,10,20,30
        o=CreatePivot() : PositionEntity o,1,0,0 : RotateEntity o,0,90,0
        MoveEntity e,1,0,2,o
        Print EntityX(e,1)+" "+EntityY(e,1)+" "+EntityZ(e,1)
        Print EntityPitch(e)+" "+EntityYaw(e)+" "+EntityRoll(e)
        """));

    [Theory]
    [InlineData("MoveEntity e,1,2,3,99")]
    [InlineData("o=CreatePivot() : FreeEntity o : MoveEntity e,1,2,3,o")]
    public void An_origin_that_does_not_exist_is_Entity_does_not_exist(string line)
    {
        var source = "Graphics3D 320,240,0,2\ne=CreatePivot()\n" + line;
        Assert.Equal("Entity does not exist", GraphicsRun.Fails(source).BlitzMessage);
        var release = Assert.Throws<BlitzRuntimeException>(() => GraphicsRun.RunWithOptions(o => o.Debug = false, source));
        Assert.Equal("Entity does not exist", release.BlitzMessage);
    }

    /// <summary>Under a parent scaled to 0 on an axis the local position is NaN, kept, and warned about once, as the
    /// four-argument command does.</summary>
    [Fact]
    public void NaN_is_kept_and_warned_about_once_in_debug_mode()
    {
        var log = new StringWriter { NewLine = "\n" };
        var previous = Console.Error;
        GraphicsRun.OnGpu(() => Console.SetError(log));
        try
        {
            Assert.Equal("NaN\n", Output("""
                Graphics3D 320,240,0,2
                z=CreatePivot() : ScaleEntity z,0,1,1
                k=CreatePivot(z)
                o=CreatePivot() : PositionEntity o,1,2,3
                MoveEntity k,1,0,0,o
                MoveEntity k,1,0,0,o
                Print EntityX(k)
                """));
        }
        finally
        {
            GraphicsRun.OnGpu(() => Console.SetError(previous));
        }
        var lines = log.ToString().Split('\n');
        Assert.Single(lines, l => l.StartsWith("MoveEntity", StringComparison.Ordinal));
        Assert.Contains("MoveEntity produced NaN: an entity above it is scaled to 0 on an axis", lines);
    }
}

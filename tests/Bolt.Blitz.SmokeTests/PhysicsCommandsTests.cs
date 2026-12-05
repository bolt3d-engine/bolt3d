using System.Globalization;
using Bolt.Blitz.Tests.Conformance;

namespace Bolt.Blitz.SmokeTests;

/// <summary>
/// The physics commands (Bolt's own: real Blitz3D has none of them, so nothing here is sent to the oracle) as Blitz
/// programs after <c>Graphics3D 320,240,0,2</c>: bodies falling, resting and being pushed, the contacts read through
/// Blitz's own collision commands, what Graphics3D again frees, and every runtime error with its exact message.
/// </summary>
[Collection(WindowCollection.Name)]
[Trait("Category", "Gpu")]
public sealed class PhysicsCommandsTests
{
    const string Header = "Graphics3D 320,240,0,2\n";

    /// <summary>What the program (after the header) prints; never compared with real Blitz3D.</summary>
    static string Output(string program) => GraphicsRun.Run(Header + program).Output;

    /// <summary>The printed lines of the program, without the empty one after the last line end.</summary>
    static string[] Lines(string program) => Output(program).TrimEnd('\n').Split('\n');

    static float Number(string text) => float.Parse(text, CultureInfo.InvariantCulture);

    /// <summary>A ground (a cube scaled 20 x 0.5 x 20, so its top is at 0.5) with a static body, and gravity 0,-20,0.</summary>
    const string Ground = """
        WorldGravity 0,-20,0
        ground = CreateCube() : ScaleEntity ground,20,0.5,20
        EntityBody ground,0

        """;

    [Fact]
    public void The_design_example_runs_and_the_crates_come_to_rest()
    {
        var lines = Lines("""
            cam = CreateCamera() : PositionEntity cam,0,6,-14
            light = CreateLight()
            WorldGravity 0,-20,0
            ground = CreateCube() : ScaleEntity ground,20,0.5,20
            EntityBody ground,0
            Dim crates(5)
            For i = 1 To 5
              crate = CreateCube() : PositionEntity crate,0,i*2.1,0
              EntityBody crate,10
              crates(i) = crate
            Next
            For k = 1 To 300
              UpdateWorld : RenderWorld : Flip
            Next
            Print Int(EntityY(crates(1))*10)
            Print EntityAsleep(crates(1))
            """);
        Assert.Equal(["15", "1"], lines);
    }

    [Fact]
    public void Without_WorldGravity_nothing_falls() =>
        Assert.Equal("5.0\n5.0\n", Output("""
            c = CreateCube() : PositionEntity c,0,5,0
            EntityBody c,1
            Print EntityY(c)
            For k = 1 To 60 : UpdateWorld : Next
            Print EntityY(c)
            """));

    [Fact]
    public void PushEntity_sets_the_velocity_that_EntityVelocityX_reads() =>
        Assert.Equal("2.0\n", Output("""
            e = CreateCube()
            EntityBody e,4
            PushEntity e,8,0,0
            Print EntityVelocityX(e)
            """));

    [Fact]
    public void EntityVelocity_round_trips() =>
        Assert.Equal("1.0 2.0 3.0\n", Output("""
            e = CreateCube()
            EntityBody e,1
            EntityVelocity e,1,2,3
            Print EntityVelocityX(e)+" "+EntityVelocityY(e)+" "+EntityVelocityZ(e)
            """));

    // ----- each command does what it says to the right axis (a swapped argument or a command doing nothing fails) -----

    /// <summary>The velocity components, then the pitch, yaw and roll, of the entity <c>e</c>, one per line.</summary>
    const string PrintMotion = """
        Print EntityVelocityX(e) : Print EntityVelocityY(e) : Print EntityVelocityZ(e)
        Print EntityPitch(e) : Print EntityYaw(e) : Print EntityRoll(e)
        """;

    static float[] Numbers(string program) => Lines(program).Select(Number).ToArray();

    [Fact]
    public void ForceEntity_for_one_update_gives_force_over_mass_times_the_update()
    {
        // 120 / mass 2 for 1/60 s: velocity 1 along z (less 3% damping a second)
        var n = Numbers("e = CreateCube() : EntityBody e,2\nForceEntity e,0,0,120\nUpdateWorld\n" + PrintMotion);
        Assert.Equal(0f, n[0], 1e-4f);
        Assert.Equal(0f, n[1], 1e-4f);
        Assert.Equal(1f, n[2], 0.01f);
    }

    [Fact]
    public void EntitySpin_yaw_turns_the_yaw_only()
    {
        // 90 degrees a second for 15 updates of 1/60 s: 22.5 degrees of yaw
        var n = Numbers("e = CreateSphere() : EntityBody e,1\nEntitySpin e,0,90,0\nFor k = 1 To 15 : UpdateWorld : Next\n" + PrintMotion);
        Assert.Equal(0f, n[3], 0.5f);
        Assert.Equal(22.5f, n[4], 1f);
        Assert.Equal(0f, n[5], 0.5f);
    }

    [Fact]
    public void TwistEntity_yaw_turns_the_way_a_positive_EntitySpin_yaw_does()
    {
        var n = Numbers("e = CreateSphere() : EntityBody e,1\nTwistEntity e,0,1,0\nFor k = 1 To 15 : UpdateWorld : Next\n" + PrintMotion);
        Assert.Equal(0f, n[3], 0.5f);
        Assert.True(n[4] > 5, $"the yaw is {n[4]}");
        Assert.Equal(0f, n[5], 0.5f);
        Assert.Equal(0f, n[0], 1e-4f);
        Assert.Equal(0f, n[1], 1e-4f);
        Assert.Equal(0f, n[2], 1e-4f);
    }

    /// <summary>Two boxes on a 20 degree slope of the default friction 0.5: the pair uses sqrt(0.5 x the box's), so the
    /// box with friction 0 slides and the box with 1 stays (tan 20 = 0.36).</summary>
    [Fact]
    public void EntityFriction_0_slides_down_a_slope_and_1_stays() =>
        Assert.Equal("1\n1\n", Output("""
            WorldGravity 0,-20,0
            slope = CreateCube() : ScaleEntity slope,20,0.5,20 : RotateEntity slope,0,0,20
            EntityBody slope,0
            TFormNormal 0,1,0,slope,0
            nx# = TFormedX() : ny# = TFormedY()
            a = CreateCube() : RotateEntity a,0,0,20 : PositionEntity a,nx*1.51,ny*1.51,-5
            EntityBody a,1 : EntityFriction a,0
            b = CreateCube() : RotateEntity b,0,0,20 : PositionEntity b,nx*1.51,ny*1.51,5
            EntityBody b,1 : EntityFriction b,1
            ax# = EntityX(a) : bx# = EntityX(b)
            For k = 1 To 60 : UpdateWorld : Next
            Print Abs(EntityX(a)-ax) > 1
            Print Abs(EntityX(b)-bx) < 0.1
            """));

    /// <summary>Two balls dropped 3.5 units onto the ground under gravity 20 (about 11.8 units per second at impact):
    /// the one with EntityBounce 0.8 goes back up at more than 6, the other does not.</summary>
    [Fact]
    public void EntityBounce_gives_a_rebound_a_ball_without_it_does_not_have() =>
        Assert.Equal("1\n0\n", Output(Ground + """
            a = CreateSphere() : PositionEntity a,-5,5,0 : EntityBody a,1 : EntityBounce a,0.8
            b = CreateSphere() : PositionEntity b,5,5,0 : EntityBody b,1
            upa# = 0 : upb# = 0
            For k = 1 To 90
              UpdateWorld
              If EntityVelocityY(a) > upa Then upa = EntityVelocityY(a)
              If EntityVelocityY(b) > upb Then upb = EntityVelocityY(b)
            Next
            Print upa > 6
            Print upb > 6
            """));

    [Fact]
    public void WakeEntity_wakes_a_body_that_fell_asleep() =>
        Assert.Equal("1\n0\n", Output(Ground + """
            crate = CreateCube() : PositionEntity crate,0,1.51,0
            EntityBody crate,1
            For k = 1 To 180 : UpdateWorld : Next
            Print EntityAsleep(crate)
            WakeEntity crate
            Print EntityAsleep(crate)
            """));

    /// <summary>A replaced body keeps its bounce, and its velocity when both bodies are dynamic.</summary>
    [Fact]
    public void EntityBody_again_keeps_the_bounce_and_the_velocity() =>
        Assert.Equal("3.0\n1\n", Output(Ground + """
            a = CreateSphere() : PositionEntity a,0,5,0
            EntityBody a,1 : EntityBounce a,0.8 : EntityVelocity a,3,0,0
            EntityBody a,2
            Print EntityVelocityX(a)
            up# = 0
            For k = 1 To 90
              UpdateWorld
              If EntityVelocityY(a) > up Then up = EntityVelocityY(a)
            Next
            Print up > 6
            """));

    /// <summary>A point given as not-a-number on all of px, py, pz counts as no point given.</summary>
    [Fact]
    public void A_point_that_is_not_a_number_throughout_counts_as_no_point() =>
        Assert.Equal("2.0\n1.0\n", Output("""
            x# = 0
            e = CreateCube() : EntityBody e,4
            PushEntity e,8,0,0,x/x,x/x,x/x
            Print EntityVelocityX(e)
            f = CreateCube() : PositionEntity f,10,0,0 : EntityBody f,2
            ForceEntity f,120,0,0,x/x,x/x,x/x
            UpdateWorld
            Print Int(EntityVelocityX(f)*10+0.5)/10.0
            """));

    [Fact]
    public void A_resting_crate_reports_the_ground_through_the_Blitz_commands()
    {
        var lines = Lines(Ground + """
            crate = CreateCube() : PositionEntity crate,0,1.5,0
            EntityBody crate,10
            For k = 1 To 30 : UpdateWorld : Next
            Print CountCollisions(crate)
            Print CollisionEntity(crate,1) = ground
            Print CollisionNY(crate,1)
            Print CollisionForce(crate,1)
            Print CollisionTime(crate,1)
            Print CollisionSurface(crate,1)
            Print CollisionTriangle(crate,1)
            """);
        Assert.Equal("1", lines[0]);
        Assert.Equal("1", lines[1]);
        Assert.True(Number(lines[2]) > 0.99f, $"CollisionNY was {lines[2]}");
        Assert.InRange(Number(lines[3]), 10 * 20 * 0.85f, 10 * 20 * 1.15f);
        Assert.Equal("0.0", lines[4]);
        Assert.Equal("0", lines[5]);
        Assert.Equal("0", lines[6]);
    }

    [Fact]
    public void EntityCollided_works_for_a_body() =>
        Assert.Equal("1\n", Output(Ground + """
            EntityType ground,7
            crate = CreateCube() : PositionEntity crate,0,1.5,0
            EntityBody crate,10
            For k = 1 To 30 : UpdateWorld : Next
            Print EntityCollided(crate,7) = ground
            """));

    [Fact]
    public void FreeEntityBody_twice_is_harmless_and_the_entity_stays() =>
        Assert.Equal("5.0\n5.0\n", Output("""
            WorldGravity 0,-20,0
            c = CreateCube() : PositionEntity c,0,5,0
            EntityBody c,1
            FreeEntityBody c
            FreeEntityBody c
            Print EntityY(c)
            For k = 1 To 30 : UpdateWorld : Next
            Print EntityY(c)
            """));

    /// <summary>Review Focus 5: Graphics3D frees the physics with the world.</summary>
    [Fact]
    public void Graphics3D_again_starts_with_no_bodies_and_no_gravity() =>
        Assert.Equal("5.0\n", Output(Ground + """
            a = CreateCube() : PositionEntity a,0,3,0
            EntityBody a,1
            For k = 1 To 10 : UpdateWorld : Next
            Graphics3D 320,240,0,2
            c = CreateCube() : PositionEntity c,0,5,0
            EntityBody c,1
            For k = 1 To 60 : UpdateWorld : Next
            Print EntityY(c)
            """));

    /// <summary>A program that makes a body, keeps the world (<see cref="WorldProbe.ProbeKeepWorld"/>), then leaves the 3D
    /// mode by <paramref name="path"/> (an empty path: the end of the run): the kept world's physics is disposed, which
    /// <see cref="Bolt.Physics.PhysicsWorld.Find"/> shows as null.</summary>
    [Theory]
    [InlineData("Graphics3D 320,240,0,2")]
    [InlineData("Graphics 320,240,0,2")]
    [InlineData("EndGraphics")]
    [InlineData("")]
    public void The_physics_world_is_disposed_with_its_3D_world(string path)
    {
        WorldProbe.Kept = null;
        var output = GraphicsRun.Run(Header + "c = CreateCube() : EntityBody c,1\nProbeKeepWorld\nPrint ProbePhysicsAlive()\n" + path,
            null, typeof(WorldProbe)).Output;
        Assert.Equal("1\n", output);   // alive before the path
        Assert.NotNull(WorldProbe.Kept);
        Assert.Null(Bolt.Physics.PhysicsWorld.Find(WorldProbe.Kept));
    }

    /// <summary>Review Focus 3: one update takes at most 10 steps of 1/60 s, however long it is; a body falling from rest
    /// under gravity 20 goes at most 20 x (1 + 2 + ... + 10) / 60² in them.</summary>
    [Fact]
    public void UpdateWorld_with_a_huge_step_returns()
    {
        var lines = Lines("""
            WorldGravity 0,-20,0
            c = CreateCube() : PositionEntity c,0,100,0
            EntityBody c,1
            UpdateWorld 1000000
            Print EntityY(c)
            """);
        var fell = 100 - Number(lines[0]);
        Assert.InRange(fell, 0.01f, 20f * 55 / 3600 + 1e-3f);
    }

    [Theory]
    [InlineData("c=CreateCube() : EntityBody c,-1", "EntityBody: mass must be 0 or more")]
    [InlineData("c=CreateCube() : EntityBody c,1,6", "EntityBody: shape must be 0 to 5")]
    [InlineData("c=CreateCube() : EntityBody c,1,-1", "EntityBody: shape must be 0 to 5")]
    [InlineData("c=CreateCube() : EntityBody c,1,2", "EntityBody: polygons and terrain cannot move; give it mass 0 or shape 5")]
    [InlineData("p=CreatePivot() : EntityBody p,1,5", "EntityBody: shapes 2 (polygons) and 5 (hull) need an entity with a mesh")]
    [InlineData("c=CreateCube() : ScaleEntity c,0,1,1 : EntityBody c,1", "EntityBody: the entity has no size")]
    [InlineData("c=CreateCube() : x#=0 : EntityBody c,x/x", "EntityBody: every number must be finite")]
    [InlineData("c=CreateCube() : PushEntity c,1,0,0", "PushEntity: this entity has no body; call EntityBody first")]
    [InlineData("c=CreateCube() : EntityBody c,1 : PushEntity c,1,0,0,5", "PushEntity: give all of px, py, pz or none")]
    [InlineData("c=CreateCube() : EntityBody c,1 : PushEntity c,1,0,0,5,5", "PushEntity: give all of px, py, pz or none")]
    [InlineData("c=CreateCube() : EntityBody c,0 : PushEntity c,1,0,0", "PushEntity: a static body (mass 0) cannot be moved this way")]
    [InlineData("c=CreateCube() : EntityBody c,1 : EntityFriction c,-0.1", "EntityFriction: friction must be 0 or more")]
    [InlineData("c=CreateCube() : EntityBody c,1 : EntityBounce c,1.5", "EntityBounce: bounce must be between 0 and 1")]
    [InlineData("c=CreateCube() : EntityBody c,1 : EntityBounce c,-0.5", "EntityBounce: bounce must be between 0 and 1")]
    [InlineData("PhysicsRate 0", "PhysicsRate: the rate must be more than 0")]
    [InlineData("PhysicsRate -1", "PhysicsRate: the rate must be more than 0")]
    [InlineData("p=CreateCube() : c=CreateCube(p) : EntityBody p,1 : EntityBody c,1", "EntityBody: a parent of this entity already has a body")]
    [InlineData("p=CreateCube() : c=CreateCube(p) : EntityBody p,1 : EntityBody c,0", "EntityBody: a parent of this entity already has a body")]
    [InlineData("EntityBody 7,1", "Entity does not exist")]
    // the finite check, per command and argument
    [InlineData("x#=0 : WorldGravity 0,1/x,0", "WorldGravity: every number must be finite")]
    [InlineData("x#=0 : PhysicsRate x/x", "PhysicsRate: every number must be finite")]
    [InlineData("c=CreateCube() : EntityBody c,1 : x#=0 : PushEntity c,1,0,0,0,0,1/x", "PushEntity: every number must be finite")]
    [InlineData("c=CreateCube() : EntityBody c,1 : x#=0 : ForceEntity c,x/x,0,0", "ForceEntity: every number must be finite")]
    [InlineData("c=CreateCube() : EntityBody c,1 : x#=0 : TwistEntity c,0,0,1/x", "TwistEntity: every number must be finite")]
    [InlineData("c=CreateCube() : EntityBody c,1 : x#=0 : EntityVelocity c,0,x/x,0", "EntityVelocity: every number must be finite")]
    [InlineData("c=CreateCube() : EntityBody c,1 : x#=0 : EntitySpin c,0,0,-1/x", "EntitySpin: every number must be finite")]
    [InlineData("c=CreateCube() : EntityBody c,1 : x#=0 : EntityFriction c,1/x", "EntityFriction: every number must be finite")]
    [InlineData("c=CreateCube() : EntityBody c,1 : x#=0 : EntityBounce c,x/x", "EntityBounce: every number must be finite")]
    // the point given in part, and the static and no-body checks of every command that has them
    [InlineData("c=CreateCube() : EntityBody c,1 : ForceEntity c,1,0,0,5", "ForceEntity: give all of px, py, pz or none")]
    [InlineData("c=CreateCube() : ForceEntity c,1,0,0", "ForceEntity: this entity has no body; call EntityBody first")]
    [InlineData("c=CreateCube() : TwistEntity c,1,0,0", "TwistEntity: this entity has no body; call EntityBody first")]
    [InlineData("c=CreateCube() : EntityVelocity c,1,0,0", "EntityVelocity: this entity has no body; call EntityBody first")]
    [InlineData("c=CreateCube() : Print EntityVelocityX(c)", "EntityVelocityX: this entity has no body; call EntityBody first")]
    [InlineData("c=CreateCube() : Print EntityVelocityY(c)", "EntityVelocityY: this entity has no body; call EntityBody first")]
    [InlineData("c=CreateCube() : Print EntityVelocityZ(c)", "EntityVelocityZ: this entity has no body; call EntityBody first")]
    [InlineData("c=CreateCube() : EntitySpin c,1,0,0", "EntitySpin: this entity has no body; call EntityBody first")]
    [InlineData("c=CreateCube() : EntityFriction c,1", "EntityFriction: this entity has no body; call EntityBody first")]
    [InlineData("c=CreateCube() : EntityBounce c,1", "EntityBounce: this entity has no body; call EntityBody first")]
    [InlineData("c=CreateCube() : Print EntityAsleep(c)", "EntityAsleep: this entity has no body; call EntityBody first")]
    [InlineData("c=CreateCube() : WakeEntity c", "WakeEntity: this entity has no body; call EntityBody first")]
    [InlineData("c=CreateCube() : EntityBody c,0 : ForceEntity c,1,0,0", "ForceEntity: a static body (mass 0) cannot be moved this way")]
    [InlineData("c=CreateCube() : EntityBody c,0 : TwistEntity c,1,0,0", "TwistEntity: a static body (mass 0) cannot be moved this way")]
    [InlineData("c=CreateCube() : EntityBody c,0 : EntityVelocity c,1,0,0", "EntityVelocity: a static body (mass 0) cannot be moved this way")]
    [InlineData("c=CreateCube() : EntityBody c,0 : EntitySpin c,1,0,0", "EntitySpin: a static body (mass 0) cannot be moved this way")]
    [InlineData("c=CreateCube() : Print CollisionForce(c,1)", "Collision index out of range")]
    public void Errors(string program, string message) =>
        Assert.Equal(message, GraphicsRun.Fails(Header + program).BlitzMessage);

    /// <summary>The 3D mode comes first, for every physics command.</summary>
    [Theory]
    [InlineData("EntityBody 1,1")]
    [InlineData("FreeEntityBody 1")]
    [InlineData("WorldGravity 0,-1,0")]
    [InlineData("PhysicsRate 30")]
    [InlineData("PushEntity 1,1,0,0")]
    [InlineData("ForceEntity 1,1,0,0")]
    [InlineData("TwistEntity 1,1,0,0")]
    [InlineData("EntityVelocity 1,1,0,0")]
    [InlineData("Print EntityVelocityX(1)")]
    [InlineData("EntitySpin 1,1,0,0")]
    [InlineData("EntityFriction 1,1")]
    [InlineData("EntityBounce 1,1")]
    [InlineData("Print EntityAsleep(1)")]
    [InlineData("WakeEntity 1")]
    public void Every_physics_command_needs_the_3D_mode(string program) =>
        Assert.Equal("3D Graphics mode not set", GraphicsRun.Fails("Graphics 320,240,0,2\n" + program).BlitzMessage);

    /// <summary>Review Focus 4: an entity without a mesh is sized by its collision box.</summary>
    [Fact]
    public void A_pivot_a_camera_and_a_light_can_have_bodies() =>
        Assert.Equal("1 1 1\n", Output("""
            WorldGravity 0,-20,0
            p = CreatePivot() : PositionEntity p,0,10,0 : EntityBody p,1
            c = CreateCamera() : PositionEntity c,5,10,0 : EntityBody c,1
            l = CreateLight() : PositionEntity l,-5,10,0 : EntityBody l,1
            For k = 1 To 10 : UpdateWorld : Next
            Print (EntityY(p) < 10)+" "+(EntityY(c) < 10)+" "+(EntityY(l) < 10)
            """));

    /// <summary>The 3D half of PhysicsNamesTests' check (Bolt.Blitz.Tests has no window): a Graphics3D program that uses
    /// no physics command, run in a child process, loads none of the physics assemblies; the same program with one
    /// EntityBody does, which shows the check can see them.</summary>
    [Fact]
    public void A_3D_program_without_physics_commands_does_not_load_the_physics_assemblies()
    {
        using var runner = new LoadedAssembliesRunner();
        const string scene = "Graphics3D 320,240,0,2\nc = CreateCube()\nUpdateWorld\nRenderWorld\nFlip\n";
        var without = runner.Run(scene, window: true);
        Assert.Equal("ENDED", without.Result);
        Assert.Contains("Bolt.Blitz", without.Loaded);
        Assert.Empty(without.Loaded.Intersect(LoadedAssembliesRunner.PhysicsAssemblies));
        var with = runner.Run(scene + "EntityBody c,1\nUpdateWorld\n", window: true);
        Assert.Equal("ENDED", with.Result);
        Assert.Subset(with.Loaded.ToHashSet(), LoadedAssembliesRunner.PhysicsAssemblies.ToHashSet());
    }
}

/// <summary>Commands that let a test hold the run's 3D world and look at its physics.</summary>
public static class WorldProbe
{
    /// <summary>The world kept by the last <see cref="ProbeKeepWorld"/>.</summary>
    internal static Bolt.Scene.World? Kept;

    /// <summary>Keeps the run's current 3D world.</summary>
    [BlitzCommand] public static void ProbeKeepWorld(BlitzRuntime runtime) => Kept = Blitz3DState.Of(runtime).World;

    /// <summary>1 while the kept world still has its physics.</summary>
    [BlitzCommand] public static int ProbePhysicsAlive(BlitzRuntime runtime) =>
        Kept is not null && Bolt.Physics.PhysicsWorld.Find(Kept) is not null ? 1 : 0;
}

using System.Globalization;
using Bolt.Blitz.Tests.Conformance;

namespace Bolt.Blitz.SmokeTests;

/// <summary>
/// Physics Part 2 as Blitz programs after <c>Graphics3D 320,240,0,2</c>: hull and terrain bodies, the joint commands
/// (CreateBallJoint, CreateHingeJoint, CreateFixedJoint, CreateSpringJoint, JointLimits, FreeJoint), what hiding, freeing
/// and Graphics3D again do to joints, and every runtime error with its exact message. Bolt's own commands: nothing here is
/// sent to the oracle.
/// </summary>
[Collection(WindowCollection.Name)]
[Trait("Category", "Gpu")]
public sealed class PhysicsShapeJointCommandsTests(Xunit.Abstractions.ITestOutputHelper output)
{
    const string Header = "Graphics3D 320,240,0,2\n";

    /// <summary>The printed lines of the program (after the header), without the empty one after the last line end.</summary>
    string[] Lines(string program)
    {
        var text = GraphicsRun.Run(Header + program).Output;
        output.WriteLine(text);
        return text.TrimEnd('\n').Split('\n');
    }

    static float Number(string text) => float.Parse(text, CultureInfo.InvariantCulture);

    float[] Numbers(string program) => Lines(program).Select(Number).ToArray();

    /// <summary>A ground (a cube scaled 20 x 0.5 x 20, so its top is at 0.5) with a static body, and gravity 0,-20,0.</summary>
    const string Ground = """
        WorldGravity 0,-20,0
        ground = CreateCube() : ScaleEntity ground,20,0.5,20
        EntityBody ground,0

        """;

    /// <summary>A door 2 wide, 4 high and 0.2 thick centred at (1, 2, 0), mass 1, hinged to the world at its left edge
    /// (0, 2, 0) on the axis <c>0,ay,0</c> (the handle in <c>h</c>).</summary>
    static string Door(int ay) => $"""
        door = CreateCube() : ScaleEntity door,1,2,0.1 : PositionEntity door,1,2,0
        EntityBody door,1
        h = CreateHingeJoint(door,0, 0,2,0, 0,{ay},0)

        """;

    /// <summary>Where the door's hinge edge (its cube point -1,0,0) is in the world, as three lines.</summary>
    const string PrintEdge = """
        TFormPoint -1,0,0,door,0
        Print TFormedX() : Print TFormedY() : Print TFormedZ()

        """;

    // ----- shapes -----

    [Fact]
    public void A_hull_rock_falls_and_rests()
    {
        // a sphere of radius 0.5 as a hull of 64 of its points rests on the ground's top (0.5), its centre a radius
        // (a little less: the hull is inside the round mesh) above it
        var y = Numbers(Ground + """
            rock = CreateSphere(16) : ScaleEntity rock,0.5,0.5,0.5 : PositionEntity rock,0,4,0
            EntityBody rock,1,5
            For k = 1 To 200 : UpdateWorld : Next
            Print EntityY(rock)
            """)[0];
        Assert.InRange(y, 0.96f, 1.01f);
    }

    [Fact]
    public void A_terrain_holds_a_ball_and_follows_ModifyTerrain()
    {
        // every height set to 0.5 after the body was made (stored as 127/255), times the scale 4: the surface is at
        // 1.992 and a ball of radius 0.5 rests with its centre at 2.492
        var y = Numbers("""
            WorldGravity 0,-20,0
            t = CreateTerrain(32)
            EntityBody t,0
            ScaleEntity t,1,4,1 : PositionEntity t,-16,0,-16
            For x = 0 To 32 : For z = 0 To 32 : ModifyTerrain t,x,z,0.5 : Next : Next
            ball = CreateSphere() : ScaleEntity ball,0.5,0.5,0.5 : PositionEntity ball,0,8,0
            EntityBody ball,1
            For k = 1 To 200 : UpdateWorld : Next
            Print EntityY(ball)
            """)[0];
        Assert.InRange(y, 2.47f, 2.51f);
    }

    // ----- joints -----

    /// <summary>The door struck once at its free edge, then pressed the same way before every update (a door struck
    /// once bounces off its limit and swings back): the least and greatest yaw read after any update, then the final
    /// yaw.</summary>
    static string PressedDoor(int ay, int push) => Door(ay) + $"""
        JointLimits h,0,45
        PushEntity door,0,0,{push}, 2,2,0
        lo# = 999 : hi# = -999
        For k = 1 To 120
          ForceEntity door,0,0,{push}
          UpdateWorld
          If EntityYaw(door) < lo Then lo = EntityYaw(door)
          If EntityYaw(door) > hi Then hi = EntityYaw(door)
        Next
        Print lo : Print hi : Print EntityYaw(door)
        """;

    [Fact]
    public void A_door_on_a_hinge_stops_at_its_limit()
    {
        // pushed along -z at and beside its free edge, the door turns positively about +Y, which is a negative yaw
        var n = Numbers(PressedDoor(1, -5));
        Assert.True(n[0] >= -47, $"the yaw went to {n[0]}, past the limit");
        Assert.True(n[0] < -43, $"the yaw only reached {n[0]}");
        Assert.InRange(n[2], -47f, -43f);
        // on the axis 0,-1,0 the same limits open it the way TurnEntity's yaw goes
        n = Numbers(PressedDoor(-1, 5));
        Assert.True(n[1] <= 47, $"the yaw went to {n[1]}, past the limit");
        Assert.True(n[1] > 43, $"the yaw only reached {n[1]}");
        Assert.InRange(n[2], 43f, 47f);
    }

    [Fact]
    public void A_ball_joint_holds_and_FreeJoint_lets_go()
    {
        // a ball hanging 3 below a ball joint to the world: it stays there under gravity until the joint is freed
        var n = Numbers("""
            WorldGravity 0,-20,0
            ball = CreateSphere() : ScaleEntity ball,0.5,0.5,0.5 : PositionEntity ball,0,2,0
            EntityBody ball,1
            j = CreateBallJoint(ball,0, 0,5,0)
            Print j > 0
            For k = 1 To 60 : UpdateWorld : Next
            Print EntityY(ball)
            FreeJoint j
            For k = 1 To 30 : UpdateWorld : Next
            Print EntityY(ball)
            """);
        Assert.Equal(1, n[0]);
        Assert.InRange(n[1], 1.95f, 2.05f);
        Assert.True(n[1] - n[2] > 1, $"the ball went from {n[1]} to {n[2]}");
    }

    [Fact]
    public void A_fixed_joint_carries_one_body_with_the_other()
    {
        var n = Numbers(Ground + """
            a = CreateCube() : PositionEntity a,0,1.5,0 : EntityBody a,1
            b = CreateCube() : PositionEntity b,0,3.5,0 : RotateEntity b,0,30,0 : EntityBody b,1
            d# = EntityDistance(a,b)
            CreateFixedJoint b,a
            PushEntity a,10,0,0
            worst# = 0
            For k = 1 To 60
              UpdateWorld
              If Abs(EntityDistance(a,b)-d) > worst Then worst = Abs(EntityDistance(a,b)-d)
            Next
            Print worst
            Print EntityX(a) : Print EntityX(b)
            """);
        Assert.InRange(n[0], 0f, 0.02f);
        Assert.True(n[1] > 1, $"the lower crate moved to x {n[1]}");
        Assert.True(n[2] > 1, $"the upper crate moved to x {n[2]}");
    }

    [Fact]
    public void A_spring_joint_settles_at_its_length()
    {
        var d = Numbers("""
            a = CreateSphere() : EntityBody a,1
            b = CreateSphere() : PositionEntity b,5,0,0 : EntityBody b,1
            CreateSpringJoint a,b,3,2,1
            For k = 1 To 180 : UpdateWorld : Next
            Print EntityDistance(a,b)
            """)[0];
        Assert.InRange(d, 2.98f, 3.02f);
    }

    [Fact]
    public void A_hidden_door_keeps_its_hinge()
    {
        // under gravity, a door that lost its hinge would fall away from the hinge point (0, 2, 0)
        var n = Numbers("WorldGravity 0,-20,0\n" + Door(1) + """
            HideEntity door
            For k = 1 To 30 : UpdateWorld : Next
            ShowEntity door
            For k = 1 To 60 : UpdateWorld : Next
            """ + "\n" + PrintEdge);
        Assert.InRange(n[0], -0.02f, 0.02f);
        Assert.InRange(n[1], 1.98f, 2.02f);
        Assert.InRange(n[2], -0.02f, 0.02f);
    }

    /// <summary>A hinged door freed with FreeEntity, then its joint freed, then "1" printed.</summary>
    const string FreedDoor = "door = CreateCube() : PositionEntity door,1,2,0 : EntityBody door,1\n"
        +"h = CreateHingeJoint(door,0, 0,2,0, 0,1,0)\nFreeEntity door\nFreeJoint h\nPrint 1\n";

    [Fact]
    public void FreeEntity_removes_the_joint_and_FreeJoint_then_does_nothing()
    {
        Assert.Equal(["1"], Lines(FreedDoor));
        Assert.Equal("Joint does not exist", GraphicsRun.Fails(Header + FreedDoor + "FreeJoint h\n").BlitzMessage);
    }

    [Fact]
    public void Graphics3D_again_forgets_joint_handles() =>
        Assert.Equal("Joint does not exist", GraphicsRun.Fails(Header + """
            c = CreateCube() : EntityBody c,1
            h = CreateBallJoint(c,0, 0,0,0)
            Graphics3D 320,240,0,2
            FreeJoint h
            """).BlitzMessage);

    /// <summary>A static mesh whose only triangle has no area: shape 0 chooses its triangles, and none is left when the
    /// shape is built.</summary>
    const string NoAreaMesh = "m=CreateMesh() : s=CreateSurface(m) : AddVertex s,0,0,0 : AddVertex s,1,0,0 : AddVertex s,2,0,0 : AddTriangle s,0,1,2";

    [Theory]
    // a handle that is not a joint
    [InlineData("FreeJoint 99", "Joint does not exist")]
    [InlineData("JointLimits 99,0,10", "Joint does not exist")]
    [InlineData("c=CreateCube() : FreeJoint c", "Joint does not exist")]
    // the entities
    [InlineData("CreateFixedJoint 7,0", "Entity does not exist")]
    [InlineData("c=CreateCube() : EntityBody c,1 : CreateFixedJoint c,7", "Entity does not exist")]
    [InlineData("c=CreateCube() : EntityBody c,1 : CreateBallJoint c,c,0,0,0", "CreateBallJoint: an entity cannot be joined to itself")]
    [InlineData("c=CreateCube() : CreateFixedJoint c,c", "CreateFixedJoint: an entity cannot be joined to itself")]
    [InlineData("c=CreateCube() : CreateBallJoint c,0,0,0,0", "CreateBallJoint: this entity has no body; call EntityBody first")]
    [InlineData("c=CreateCube() : d=CreateCube() : EntityBody c,1 : CreateSpringJoint c,d,1,1,1", "CreateSpringJoint: this entity has no body; call EntityBody first")]
    [InlineData("c=CreateCube() : EntityBody c,0 : CreateFixedJoint c,0", "CreateFixedJoint: two static bodies (mass 0) cannot be joined; the world (0) counts as static")]
    [InlineData("c=CreateCube() : d=CreateCube() : EntityBody c,0 : EntityBody d,0 : CreateHingeJoint c,d,0,0,0,0,1,0", "CreateHingeJoint: two static bodies (mass 0) cannot be joined; the world (0) counts as static")]
    // the numbers
    [InlineData("c=CreateCube() : EntityBody c,1 : x#=0 : CreateHingeJoint c,0,0,0,0,x/x,1,0", "CreateHingeJoint: every number must be finite")]
    [InlineData("c=CreateCube() : EntityBody c,1 : x#=0 : CreateBallJoint c,0,0,1/x,0", "CreateBallJoint: every number must be finite")]
    [InlineData("c=CreateCube() : EntityBody c,1 : x#=0 : CreateSpringJoint c,0,2,1,x/x", "CreateSpringJoint: every number must be finite")]
    [InlineData("c=CreateCube() : EntityBody c,1 : CreateHingeJoint c,0,0,0,0,0,0,0", "CreateHingeJoint: the axis must not be 0,0,0")]
    [InlineData("c=CreateCube() : EntityBody c,1 : CreateHingeJoint c,0,0,0,0,0,0.0000001,0", "CreateHingeJoint: the axis must not be 0,0,0")]
    [InlineData("c=CreateCube() : EntityBody c,1 : big#=100000 : CreateHingeJoint c,0,0,0,0,big*big*big*big,0,0", "CreateHingeJoint: the axis must not be 0,0,0")]
    [InlineData("c=CreateCube() : EntityBody c,1 : CreateSpringJoint c,0,-1,1,1", "CreateSpringJoint: length must be 0 or more")]
    [InlineData("c=CreateCube() : EntityBody c,1 : CreateSpringJoint c,0,2,0,1", "CreateSpringJoint: frequency must be more than 0")]
    [InlineData("c=CreateCube() : EntityBody c,1 : CreateSpringJoint c,0,2,-1,1", "CreateSpringJoint: frequency must be more than 0")]
    [InlineData("c=CreateCube() : EntityBody c,1 : CreateSpringJoint c,0,2,1,-1", "CreateSpringJoint: damping must be 0 or more")]
    [InlineData("c=CreateCube() : EntityBody c,1 : CreateSpringJoint c,0,100001,1,1", "CreateSpringJoint: length must be 100000 or less")]
    [InlineData("c=CreateCube() : EntityBody c,1 : big#=1000000 : CreateSpringJoint c,0,big*big,0,1", "CreateSpringJoint: length must be 100000 or less")]
    [InlineData("c=CreateCube() : EntityBody c,1 : CreateBallJoint c,0,100001,0,0", "CreateBallJoint: the point is too far from the entity")]
    [InlineData("c=CreateCube() : d=CreateCube() : PositionEntity d,0,200000,0 : EntityBody c,1 : EntityBody d,0 : CreateBallJoint c,d,0,0,0", "CreateBallJoint: the point is too far from the entity")]
    [InlineData("c=CreateCube() : EntityBody c,1 : CreateHingeJoint c,0,0,0,-100001,0,1,0", "CreateHingeJoint: the point is too far from the entity")]
    [InlineData("c=CreateCube() : d=CreateCube() : PositionEntity d,200000,0,0 : EntityBody c,1 : EntityBody d,1 : CreateHingeJoint c,d,0,0,0,0,1,0", "CreateHingeJoint: the point is too far from the entity")]
    // the command's own checks come before the bodies'
    [InlineData("c=CreateCube() : CreateSpringJoint c,0,2,0,1", "CreateSpringJoint: frequency must be more than 0")]
    [InlineData("c=CreateCube() : CreateSpringJoint c,0,100001,1,1", "CreateSpringJoint: length must be 100000 or less")]
    // and the bodies' before the point's distance
    [InlineData("c=CreateCube() : CreateBallJoint c,0,100001,0,0", "CreateBallJoint: this entity has no body; call EntityBody first")]
    [InlineData("c=CreateCube() : EntityBody c,0 : CreateHingeJoint c,0,0,0,-100001,0,1,0", "CreateHingeJoint: two static bodies (mass 0) cannot be joined; the world (0) counts as static")]
    // JointLimits, in its order
    [InlineData("c=CreateCube() : EntityBody c,1 : j=CreateBallJoint(c,0,0,0,0) : x#=0 : JointLimits j,x/x,10", "JointLimits: every number must be finite")]
    [InlineData("c=CreateCube() : EntityBody c,1 : j=CreateBallJoint(c,0,0,0,0) : JointLimits j,0,10", "JointLimits: only a hinge joint has limits")]
    [InlineData("c=CreateCube() : EntityBody c,1 : j=CreateFixedJoint(c,0) : JointLimits j,0,10", "JointLimits: only a hinge joint has limits")]
    [InlineData("c=CreateCube() : EntityBody c,1 : j=CreateSpringJoint(c,0,1,1,1) : JointLimits j,0,10", "JointLimits: only a hinge joint has limits")]
    [InlineData("c=CreateCube() : EntityBody c,1 : j=CreateHingeJoint(c,0,0,0,0,0,1,0) : FreeEntityBody c : JointLimits j,0,10", "JointLimits: the joint was removed with one of its bodies")]
    [InlineData("c=CreateCube() : EntityBody c,1 : j=CreateHingeJoint(c,0,0,0,0,0,1,0) : FreeEntity c : JointLimits j,200,100", "JointLimits: the joint was removed with one of its bodies")]
    [InlineData("c=CreateCube() : EntityBody c,1 : j=CreateHingeJoint(c,0,0,0,0,0,1,0) : JointLimits j,-181,0", "JointLimits: min and max must be between -180 and 180")]
    [InlineData("c=CreateCube() : EntityBody c,1 : j=CreateHingeJoint(c,0,0,0,0,0,1,0) : JointLimits j,10,181", "JointLimits: min and max must be between -180 and 180")]
    [InlineData("c=CreateCube() : EntityBody c,1 : j=CreateHingeJoint(c,0,0,0,0,0,1,0) : JointLimits j,10,0", "JointLimits: min must not be above max")]
    [InlineData("c=CreateCube() : EntityBody c,1 : j=CreateHingeJoint(c,0,0,0,0,0,1,0) : FreeJoint j : JointLimits j,0,10", "Joint does not exist")]
    // every refusal of a body, by its reason
    [InlineData("c=CreateCube() : EntityBody c,1,2", "EntityBody: polygons and terrain cannot move; give it mass 0 or shape 5")]
    [InlineData("t=CreateTerrain(32) : EntityBody t,1", "EntityBody: polygons and terrain cannot move; give it mass 0 or shape 5")]
    [InlineData("p=CreatePivot() : EntityBody p,0,5", "EntityBody: shapes 2 (polygons) and 5 (hull) need an entity with a mesh")]
    [InlineData("p=CreatePivot() : EntityBody p,0,2", "EntityBody: shapes 2 (polygons) and 5 (hull) need an entity with a mesh")]
    [InlineData(NoAreaMesh + " : EntityBody m,0", "EntityBody: shapes 2 (polygons) and 5 (hull) need an entity with a mesh")]
    [InlineData(NoAreaMesh + " : EntityBody m,0,2", "EntityBody: shapes 2 (polygons) and 5 (hull) need an entity with a mesh")]
    [InlineData("m=CreateMesh() : s=CreateSurface(m) : AddVertex s,0,0,0 : AddVertex s,1,0,0 : AddVertex s,0,0,1 : AddVertex s,1,0,1 : EntityBody m,1,5", "EntityBody: a hull needs a mesh with volume, not one that is flat or in a line")]
    [InlineData("t=CreateTerrain(2048) : EntityBody t,0", "EntityBody: a terrain larger than 1024 x 1024 cannot have a body")]
    [InlineData("t=CreateTerrain(2048) : EntityBody t,0,1", "EntityBody: a terrain larger than 1024 x 1024 cannot have a body")]
    [InlineData("t=CreateTerrain(2048) : EntityBody t,0,2", "EntityBody: a terrain larger than 1024 x 1024 cannot have a body")]
    [InlineData("t=CreateTerrain(2048) : EntityBody t,0,3", "EntityBody: a terrain larger than 1024 x 1024 cannot have a body")]
    [InlineData("t=CreateTerrain(2048) : EntityBody t,0,4", "EntityBody: a terrain larger than 1024 x 1024 cannot have a body")]
    [InlineData("t=CreateTerrain(2048) : EntityBody t,0,5", "EntityBody: a terrain larger than 1024 x 1024 cannot have a body")]
    [InlineData("c=CreateCube() : EntityBody c,1 : CreateBallJoint c,0,0,0,0 : EntityBody c,0", "EntityBody: this entity is joined to a static body or the world; free the joint before giving it mass 0")]
    [InlineData("c=CreateCube() : d=CreateCube() : EntityBody d,0 : EntityBody c,1 : CreateFixedJoint c,d : EntityBody c,0", "EntityBody: this entity is joined to a static body or the world; free the joint before giving it mass 0")]
    public void Errors(string program, string message) =>
        Assert.Equal(message, GraphicsRun.Fails(Header + program).BlitzMessage);

    /// <summary>The 3D mode comes first, for every joint command.</summary>
    [Theory]
    [InlineData("CreateBallJoint 1,0,0,0,0")]
    [InlineData("CreateHingeJoint 1,0,0,0,0,0,1,0")]
    [InlineData("CreateFixedJoint 1,0")]
    [InlineData("CreateSpringJoint 1,0,1,1,1")]
    [InlineData("JointLimits 1,0,10")]
    [InlineData("FreeJoint 1")]
    public void Joint_commands_need_the_3D_mode(string program) =>
        Assert.Equal("3D Graphics mode not set", GraphicsRun.Fails("Graphics 320,240,0,2\n" + program).BlitzMessage);
}

using System.Numerics;
using Bolt.Scene;
using static Bolt.Physics.Tests.TestScene;

namespace Bolt.Physics.Tests;

/// <summary>Ball and fixed joints between two bodies or a body and the world, and what happens to them when their
/// bodies leave the simulation, change or go.</summary>
public class JointTests(Xunit.Abstractions.ITestOutputHelper output)
{
    const float G = 9.81f;

    /// <summary>Where the pendulum bar hangs from.</summary>
    static readonly Vector3 Pivot = new(0, 10, 0);

    static (World World, PhysicsWorld Physics) Scene(float gravity = G)
    {
        var world = new World();
        var physics = PhysicsWorld.For(world);
        physics.Gravity = new Vector3(0, -gravity, 0);
        return (world, physics);
    }

    /// <summary>The bar of a pendulum: a cube scaled (0.5, 2, 0.5) (1 x 4 x 1), centre (0, 8, 0), mass 1,
    /// ball-jointed to the world at its top centre <see cref="Pivot"/> and spun at 360 degrees per second about Z.</summary>
    static (Model Bar, Joint Joint) Pendulum(World world, PhysicsWorld physics)
    {
        var bar = Cube(world, new Vector3(1, 4, 1), new Vector3(0, 8, 0));
        var body = physics.SetBody(bar, 1);
        var joint = physics.CreateBallJoint(bar, null, Pivot);
        body.Spin = new Vector3(0, 0, 360);
        return (bar, joint);
    }

    /// <summary>How far the bar's top centre (cube point (0, 1, 0)) is from <see cref="Pivot"/>.</summary>
    static float Gap(Entity bar) => (Vector3.Transform(Vector3.UnitY, bar.WorldMatrix) - Pivot).Length();

    /// <summary>A static beam 4 x 0.5 x 0.5 at (0, 10, 0) and a unit cube weight of mass 1 at (0, 9, 0), 1 below it,
    /// ball-jointed at the beam's centre.</summary>
    static (Model Beam, Model Weight, Joint Joint) Beam(World world, PhysicsWorld physics)
    {
        var beam = Cube(world, new Vector3(4, 0.5f, 0.5f), new Vector3(0, 10, 0));
        physics.SetBody(beam, 0);
        var weight = Cube(world, Vector3.One, new Vector3(0, 9, 0));
        physics.SetBody(weight, 1);
        var joint = physics.CreateBallJoint(weight, beam, new Vector3(0, 10, 0));
        return (beam, weight, joint);
    }

    /// <summary><paramref name="world"/> (a world position) in <paramref name="entity"/>'s own space now.</summary>
    static Vector3 Local(Entity entity, Vector3 world)
    {
        Assert.True(Matrix4x4.Invert(entity.WorldMatrix, out var inverse));
        return Vector3.Transform(world, inverse);
    }

    /// <summary>How far the weight's anchor (taken at the start) is from the beam's centre.</summary>
    static float BeamGap(Entity beam, Entity weight, Vector3 weightAnchor) =>
        (Vector3.Transform(weightAnchor, weight.WorldMatrix) - beam.GetPosition(true)).Length();

    /// <summary>The rotation of an entity, its scale divided out.</summary>
    static Quaternion Rotation(Entity entity) => BodySync.RotationOf(entity.WorldMatrix, entity.GetScale(true));

    /// <summary>The angle in degrees between two rotations.</summary>
    static float Degrees(Quaternion a, Quaternion b)
    {
        var dot = MathF.Min(1, MathF.Abs(Quaternion.Dot(a, b)));
        return 2 * MathF.Acos(dot) * 180 / MathF.PI;
    }

    [Fact]
    public void A_ball_joint_holds_its_point()
    {
        var (world, physics) = Scene();
        var (bar, joint) = Pendulum(world, physics);

        Assert.Equal(1, physics.JointCount);
        Assert.True(joint.Connected);
        Assert.Equal(JointKind.Ball, joint.Kind);
        Assert.Same(bar, joint.Entity1);
        Assert.Null(joint.Entity2);
        Assert.Equal(1, physics.BodyCount);   // the world body is not counted
        var worst = 0f;
        var swing = 0f;
        for (var i = 0; i < 600; i++)
        {
            world.Update();
            worst = MathF.Max(worst, Gap(bar));
            swing = MathF.Max(swing, MathF.Abs(bar.GetX(true)));
        }

        Assert.True(worst <= 0.01f, $"the bar's top moved {worst} from its point");
        Assert.True(swing > 0.5f, $"the bar swung only {swing} to the side");
        Assert.Equal(1, physics.JointCount);
        Assert.True(joint.Connected);
        Assert.False(joint.Removed);
    }

    /// <summary>A light part a (mass 1) hung by a ball joint from the world at its top, and a part b of
    /// <paramref name="mass"/> 1.5 to its side, both turned 30 yaw first, b fixed to a; 10 s. The largest drift of b's
    /// centre from where a's pose puts it, and of their relative turn in degrees; how far b swung from y 10; whether
    /// every position stayed finite.</summary>
    static (float Drift, float Twist, float Swung, bool Finite) HeavyOnLight(float mass)
    {
        var (world, physics) = Scene();
        var a = Cube(world, Vector3.One, new Vector3(0, 10, 0));
        a.SetRotation(0, 30, 0);
        var side = Vector3.Transform(new Vector3(1.5f, 0, 0), Rotation(a));
        var b = Cube(world, Vector3.One, new Vector3(0, 10, 0) + side);
        b.SetRotation(0, 30, 0);
        physics.SetBody(a, 1);
        physics.SetBody(b, mass);
        physics.CreateBallJoint(a, null, new Vector3(0, 10.5f, 0));
        var held = Local(a, b.GetPosition(true));
        var turn = Quaternion.Conjugate(Rotation(a)) * Rotation(b);

        var joint = physics.CreateFixedJoint(b, a);

        Assert.Equal(JointKind.Fixed, joint.Kind);
        Assert.True(joint.Connected);
        Assert.Equal(2, physics.JointCount);
        var (drift, twist, swung, finite) = (0f, 0f, 0f, true);
        for (var i = 0; i < 600; i++)
        {
            world.Update();
            var (pa, pb) = (a.GetPosition(true), b.GetPosition(true));
            finite &= float.IsFinite(pa.X + pa.Y + pa.Z) && float.IsFinite(pb.X + pb.Y + pb.Z);
            drift = MathF.Max(drift, (pb - Vector3.Transform(held, a.WorldMatrix)).Length());
            twist = MathF.Max(twist, Degrees(Quaternion.Conjugate(Rotation(a)) * Rotation(b), turn));
            swung = MathF.Max(swung, MathF.Abs(b.GetY(true) - 10));
        }
        return (drift, twist, swung, finite);
    }

    [Fact]
    public void A_fixed_joint_holds_a_heavy_part_on_a_light_one()
    {
        var (drift, twist, swung, _) = HeavyOnLight(10);

        Assert.True(drift <= 0.02f, $"b drifted {drift} from where a's pose puts it");
        Assert.True(twist <= 0.5f, $"b turned {twist} degrees against a");
        Assert.True(swung > 1, "the pair never swung");
    }

    [Fact]
    public void A_fixed_joint_holds_a_part_100_times_heavier()
    {
        var (drift, twist, swung, finite) = HeavyOnLight(100);

        Assert.True(finite, "a position became infinite or NaN");
        Assert.True(drift < 0.05f, $"b drifted {drift} from where a's pose puts it");
        Assert.True(twist < 2, $"b turned {twist} degrees against a");
        Assert.True(swung > 1, "the pair never swung");
    }

    [Fact]
    public void A_chain_of_10_ball_jointed_links_holds()
    {
        // links 1 x 0.25 x 0.25 along X from the pivot, each joined to the next at their shared end; the chain falls
        // from level and swings for 10 s
        var (world, physics) = Scene();
        var links = new Model[10];
        for (var i = 0; i < links.Length; i++)
        {
            links[i] = Cube(world, new Vector3(1, 0.25f, 0.25f), new Vector3(i + 0.5f, 10, 0));
            physics.SetBody(links[i], 1);
            physics.CreateBallJoint(links[i], i == 0 ? null : links[i - 1], new Vector3(i, 10, 0));
        }
        var ends = links.Select(l => (Left: Local(l, l.GetPosition(true) - new Vector3(0.5f, 0, 0)),
            Right: Local(l, l.GetPosition(true) + new Vector3(0.5f, 0, 0)))).ToArray();

        var worst = 0f;
        for (var step = 0; step < 600; step++)
        {
            world.Update();
            worst = MathF.Max(worst, (Vector3.Transform(ends[0].Left, links[0].WorldMatrix) - Pivot).Length());
            for (var i = 1; i < links.Length; i++)
                worst = MathF.Max(worst, (Vector3.Transform(ends[i].Left, links[i].WorldMatrix)
                                          - Vector3.Transform(ends[i - 1].Right, links[i - 1].WorldMatrix)).Length());
        }

        Assert.True(worst <= 0.05f, $"a joint of the chain opened by {worst}");
        Assert.True(links[^1].GetY(true) < 5, $"the chain's end hangs at {links[^1].GetY(true)}");
        Assert.Equal(10, physics.JointCount);
    }

    [Fact]
    public void Jointed_bodies_do_not_collide_with_each_other()
    {
        var (world, physics) = Scene(0);
        var left = Cube(world, Vector3.One, Vector3.Zero);
        var right = Cube(world, Vector3.One, new Vector3(0.5f, 0, 0));
        var first = physics.SetBody(left, 1);
        var second = physics.SetBody(right, 1);
        physics.CreateBallJoint(left, right, new Vector3(0.25f, 0, 0));

        // every update, not only the last: once the pair falls asleep its contacts are no longer reported
        var (fastest, touches) = (0f, 0);
        for (var i = 0; i < 60; i++)
        {
            world.Update();
            fastest = MathF.Max(fastest, MathF.Max(first.Velocity.Length(), second.Velocity.Length()));
            touches += left.Collisions.Count;
        }

        Assert.True(first.Velocity.Length() < 0.01f, $"the left cube moves at {first.Velocity}");
        Assert.True(second.Velocity.Length() < 0.01f, $"the right cube moves at {second.Velocity}");
        Assert.Empty(left.Collisions);
        Assert.True(fastest < 0.01f, $"a cube moved at {fastest}");
        Assert.Equal(0, touches);
    }

    [Fact]
    public void A_joint_to_a_static_body_follows_it_when_it_moves()
    {
        var (world, physics) = Scene();
        var (beam, weight, _) = Beam(world, physics);
        var anchor = Local(weight, new Vector3(0, 10, 0));
        Assert.True(physics.BodyOf(beam)!.Kinematic);   // at once, before it moves

        var worst = 0f;
        for (var i = 0; i < 60; i++)
        {
            beam.Move(0.05f, 0, 0);
            world.Update();
            worst = MathF.Max(worst, BeamGap(beam, weight, anchor));
        }

        Assert.True(worst <= 0.05f, $"the weight's joint point was {worst} from the beam's anchor");
        Assert.True(weight.GetX(true) > 2, $"the weight stayed at x {weight.GetX(true)}");
        Assert.True(physics.BodyOf(beam)!.Kinematic);
    }

    [Fact]
    public void Hiding_either_body_suspends_the_joint_and_showing_restores_it()
    {
        var (world, physics) = Scene();
        var (bar, joint) = Pendulum(world, physics);
        Run(world, 0.5f);

        bar.Hidden = true;
        world.Update();
        Assert.False(joint.Connected);
        Assert.Equal(1, physics.JointCount);
        for (var i = 1; i < 30; i++) world.Update();
        bar.Hidden = false;
        Run(world, 1);

        Assert.True(Gap(bar) <= 0.01f, $"the bar's top is {Gap(bar)} from its point");
        Assert.True(joint.Connected);

        // the static side hidden: the weight falls meanwhile, and is pulled back when the beam returns
        var (world2, physics2) = Scene();
        var (beam, weight, beamJoint) = Beam(world2, physics2);
        var anchor = Local(weight, new Vector3(0, 10, 0));
        beam.Hidden = true;
        world2.Update();
        Assert.False(beamJoint.Connected);
        Assert.Equal(1, physics2.JointCount);
        for (var i = 1; i < 30; i++) world2.Update();
        Assert.True(weight.GetY(true) < 8, $"the weight did not fall while the beam was hidden ({weight.GetY(true)})");
        beam.Hidden = false;
        Run(world2, 1);

        Assert.True(BeamGap(beam, weight, anchor) <= 0.01f, $"the weight's point is {BeamGap(beam, weight, anchor)} from the beam");
        Assert.True(beamJoint.Connected);
        Assert.True(physics2.BodyOf(beam)!.Kinematic);
    }

    [Fact]
    public void A_static_out_of_the_simulation_is_joined_as_a_kinematic_body()
    {
        var (world, physics) = Scene();
        var beam = Cube(world, new Vector3(4, 0.5f, 0.5f), new Vector3(0, 10, 0));
        var beamBody = physics.SetBody(beam, 0);
        var weight = Cube(world, Vector3.One, new Vector3(0, 9, 0));
        physics.SetBody(weight, 1);
        beam.Hidden = true;
        world.Update();

        var joint = physics.CreateBallJoint(weight, beam, new Vector3(0, 10, 0));

        Assert.True(beamBody.Kinematic);
        Assert.False(joint.Connected);
        beam.Hidden = false;
        world.Update();
        Assert.True(joint.Connected);
        Run(world, 1);
        Assert.Equal(9, weight.GetY(true), 0.01f);
    }

    [Fact]
    public void ScaleEntity_on_a_jointed_body_keeps_the_joint()
    {
        var (world, physics) = Scene();
        var (bar, joint) = Pendulum(world, physics);

        bar.SetScale(0.5f, 4, 0.5f);
        Run(world, 2);

        Assert.Equal(8, physics.BodyOf(bar)!.Size.Y, 0.001f);
        Assert.True(Gap(bar) <= 0.02f, $"the bar's new top is {Gap(bar)} from its point");
        Assert.True(joint.Connected);
    }

    [Fact]
    public void EntityBody_again_keeps_the_joint_and_refuses_two_statics()
    {
        var (world, physics) = Scene();
        var (bar, joint) = Pendulum(world, physics);
        Run(world, 0.5f);

        var heavier = physics.SetBody(bar, 5);

        Assert.False(joint.Removed);
        Assert.True(joint.Connected);
        Assert.Same(heavier, joint.Body1);
        Assert.Single(heavier.Joints);
        var worst = 0f;
        for (var i = 0; i < 120; i++)
        {
            world.Update();
            worst = MathF.Max(worst, Gap(bar));
        }
        Assert.True(worst <= 0.01f, $"the bar's top moved {worst} from its point");

        var refused = Assert.Throws<BodyRefusedException>(() => physics.SetBody(bar, 0));
        Assert.Equal(BodyRefusal.JointToStatic, refused.Reason);
        Assert.Same(heavier, physics.BodyOf(bar));
        Assert.Equal(5, heavier.Mass);
        Assert.False(heavier.IsStatic);
        Assert.True(joint.Connected);
        Run(world, 0.5f);
        Assert.True(Gap(bar) <= 0.01f, $"the bar's top is {Gap(bar)} from its point");
    }

    [Fact]
    public void A_body_made_static_again_beside_a_dynamic_one_is_joined_as_a_kinematic_body()
    {
        var (world, physics) = Scene(0);
        var left = Cube(world, Vector3.One, Vector3.Zero);
        var right = Cube(world, Vector3.One, new Vector3(2, 0, 0));
        physics.SetBody(left, 1);
        physics.SetBody(right, 1);
        var joint = physics.CreateBallJoint(left, right, new Vector3(1, 0, 0));

        var made = physics.SetBody(right, 0);

        Assert.True(made.Kinematic);
        Assert.True(joint.Connected);
        Assert.Same(made, joint.Body2);
    }

    [Fact]
    public void Freeing_or_removing_either_body_removes_the_joint()
    {
        var (world, physics) = Scene();
        var (bar, joint) = Pendulum(world, physics);
        bar.Free();

        Assert.True(joint.Removed);
        Assert.False(joint.Connected);
        Assert.Equal(0, physics.JointCount);
        Run(world, 0.1f);
        physics.FreeJoint(joint);   // nothing

        foreach (var remove in new Action<PhysicsWorld, Entity>[] { (_, e) => e.Free(), (p, e) => p.RemoveBody(e) })
        {
            var (world2, physics2) = Scene();
            var (beam, weight, beamJoint) = Beam(world2, physics2);
            var weightBody = physics2.BodyOf(weight)!;

            remove(physics2, beam);

            Assert.True(beamJoint.Removed);
            Assert.Equal(0, physics2.JointCount);
            Assert.Empty(weightBody.Joints);
            Run(world2, 1);
            Assert.Equal(4.9f, 9 - weight.GetY(true), 4.9f * 0.05f);
            physics2.FreeJoint(beamJoint);
            Assert.Equal(0, physics2.JointCount);
        }
    }

    [Fact]
    public void FreeJoint_lets_go()
    {
        var (world, physics) = Scene();
        var (beam, weight, joint) = Beam(world, physics);
        Run(world, 0.5f);
        Assert.Equal(9, weight.GetY(true), 0.01f);

        physics.FreeJoint(joint);

        Assert.True(joint.Removed);
        Assert.False(joint.Connected);
        Assert.Equal(0, physics.JointCount);
        Assert.Empty(physics.BodyOf(beam)!.Joints);
        Run(world, 1);
        Assert.Equal(4.9f, 9 - weight.GetY(true), 4.9f * 0.05f);
        physics.FreeJoint(joint);   // nothing
        Assert.Equal(0, physics.JointCount);
    }

    [Fact]
    public void A_resting_jointed_body_falls_asleep()
    {
        var (world, physics) = Scene();
        var (_, weight, joint) = Beam(world, physics);
        var body = physics.BodyOf(weight)!;

        var updates = 0;
        while (!body.Asleep && updates < 180)
        {
            world.Update();
            updates++;
        }

        Assert.True(body.Asleep, "the weight never fell asleep");
        Assert.True(joint.Connected);
        Assert.Equal(9, weight.GetY(true), 0.01f);
    }

    [Fact]
    public void A_sleeping_jointed_body_follows_its_static_when_it_moves()
    {
        var (world, physics) = Scene();
        var (beam, weight, _) = Beam(world, physics);
        var anchor = Local(weight, new Vector3(0, 10, 0));
        Run(world, 3);
        Assert.True(physics.BodyOf(weight)!.Asleep);

        for (var i = 0; i < 60; i++)
        {
            beam.Move(0.05f, 0, 0);
            world.Update();
        }

        Assert.True(BeamGap(beam, weight, anchor) <= 0.05f, $"the weight's joint point is {BeamGap(beam, weight, anchor)} from the beam");
    }

    [Fact]
    public void Joint_arguments_are_checked()
    {
        var (world, physics) = Scene();
        var other = new World();
        var stranger = Cube(other, Vector3.One, Vector3.Zero);
        PhysicsWorld.For(other).SetBody(stranger, 1);
        var a = Cube(world, Vector3.One, Vector3.Zero);
        var b = Cube(world, Vector3.One, new Vector3(2, 0, 0));
        var bare = Cube(world, Vector3.One, new Vector3(4, 0, 0));
        var s1 = Cube(world, Vector3.One, new Vector3(0, 4, 0));
        var s2 = Cube(world, Vector3.One, new Vector3(2, 4, 0));
        physics.SetBody(a, 1);
        physics.SetBody(b, 1);
        physics.SetBody(s1, 0);
        physics.SetBody(s2, 0);
        var nan = new Vector3(float.NaN, 0, 0);

        Assert.Throws<ArgumentException>(() => physics.CreateBallJoint(stranger, a, Vector3.Zero));
        Assert.Throws<ArgumentException>(() => physics.CreateBallJoint(a, stranger, Vector3.Zero));
        Assert.Throws<ArgumentException>(() => physics.CreateFixedJoint(a, stranger));
        Assert.Throws<ArgumentException>(() => physics.CreateBallJoint(bare, stranger, nan));
        AssertRefused("this entity has no body", () => physics.CreateBallJoint(bare, a, Vector3.Zero));
        AssertRefused("this entity has no body", () => physics.CreateBallJoint(a, bare, Vector3.Zero));
        AssertRefused("this entity has no body", () => physics.CreateFixedJoint(bare, bare));
        AssertRefused("this entity has no body", () => physics.CreateBallJoint(s1, bare, nan));
        AssertRefused("an entity cannot be joined to itself", () => physics.CreateBallJoint(a, a, Vector3.Zero));
        AssertRefused("an entity cannot be joined to itself", () => physics.CreateFixedJoint(s1, s1));
        AssertRefused("two static bodies cannot be joined", () => physics.CreateBallJoint(s1, s2, Vector3.Zero));
        AssertRefused("two static bodies cannot be joined", () => physics.CreateBallJoint(s1, null, nan));
        AssertRefused("two static bodies cannot be joined", () => physics.CreateFixedJoint(s1, null));
        Assert.Throws<ArgumentOutOfRangeException>(() => physics.CreateBallJoint(a, b, nan));
        Assert.Throws<ArgumentOutOfRangeException>(() => physics.CreateBallJoint(a, null, new Vector3(0, float.PositiveInfinity, 0)));

        Assert.Equal(0, physics.JointCount);
        foreach (var entity in new[] { a, b, s1, s2 })
        {
            Assert.Empty(physics.BodyOf(entity)!.Joints);
            Assert.False(physics.BodyOf(entity)!.Kinematic);
        }
        Assert.Equal(4, physics.BodyCount);

        static void AssertRefused(string message, Action create) =>
            Assert.Equal(message, Assert.Throws<InvalidOperationException>(create).Message);
    }

    [Fact]
    public void Dispose_removes_every_joint()
    {
        var (world, physics) = Scene();
        var (_, first) = Pendulum(world, physics);
        var a = Cube(world, Vector3.One, new Vector3(5, 0, 0));
        var b = Cube(world, Vector3.One, new Vector3(7, 0, 0));
        physics.SetBody(a, 1);
        physics.SetBody(b, 1);
        var second = physics.CreateFixedJoint(a, b);
        Run(world, 0.1f);

        physics.Dispose();

        Assert.True(first.Removed);
        Assert.True(second.Removed);
        Assert.False(first.Connected);
        Assert.Equal(0, physics.JointCount);
        physics.FreeJoint(second);   // nothing
        world.Update();
    }

    [Fact]
    public void Making_and_freeing_joints_returns_their_memory()
    {
        var (world, physics) = Scene();
        var (beam, weight, first) = Beam(world, physics);
        physics.FreeJoint(first);
        var other = Cube(world, Vector3.One, new Vector3(3, 9, 0));
        physics.SetBody(other, 1);

        var afterThird = 0UL;
        for (var i = 1; i <= 200; i++)
        {
            var ball = physics.CreateBallJoint(weight, beam, new Vector3(0, 10, 0));
            var toWorld = physics.CreateBallJoint(other, null, new Vector3(3, 10, 0));
            var weld = physics.CreateFixedJoint(other, weight);
            world.Update();
            physics.FreeJoint(ball);
            physics.FreeJoint(weld);
            physics.FreeJoint(toWorld);
            world.Update();
            if (i == 3) afterThird = physics.PoolBytes;
        }

        Assert.Equal(0, physics.JointCount);
        Assert.Equal(afterThird, physics.PoolBytes);
    }

    /// <summary>A tetrahedron mesh (0,0,0), (4,0,0), (0,4,0), (0,0,4) at (0, 0, 0): its box's centre is (2, 2, 2) and
    /// its hull's centre of mass (1, 1, 1), so its body's centre moves when its shape changes from one to the
    /// other.</summary>
    static Model Tetrahedron(World world)
    {
        var model = world.CreateModel();
        var s = model.CreateSurface();
        s.AddVertex(0, 0, 0);
        s.AddVertex(4, 0, 0);
        s.AddVertex(0, 4, 0);
        s.AddVertex(0, 0, 4);
        s.AddTriangle(0, 2, 1);
        s.AddTriangle(0, 1, 3);
        s.AddTriangle(0, 3, 2);
        s.AddTriangle(1, 2, 3);
        return model;
    }

    [Fact]
    public void A_weld_to_the_world_keeps_its_entity_when_the_body_centre_changes()
    {
        var (world, physics) = Scene();
        var mesh = Tetrahedron(world);
        Assert.Equal(new Vector3(2, 2, 2), physics.SetBody(mesh, 1, BodyShape.Box).Centre);
        var joint = physics.CreateFixedJoint(mesh, null);
        var (position, rotation) = (mesh.GetPosition(true), Rotation(mesh));
        Run(world, 0.5f);

        var hullCentre = physics.SetBody(mesh, 1, BodyShape.Hull).Centre;
        Assert.True((hullCentre - Vector3.One).Length() < 0.01f, $"the hull's centre is {hullCentre}");
        var (moved, turned) = (0f, 0f);
        for (var i = 0; i < 60; i++)
        {
            world.Update();
            moved = MathF.Max(moved, (mesh.GetPosition(true) - position).Length());
            turned = MathF.Max(turned, Degrees(Rotation(mesh), rotation));
        }

        output.WriteLine($"moved {moved}, turned {turned} degrees");
        Assert.True(joint.Connected);
        Assert.True(moved <= 0.01f, $"the welded entity moved {moved}");
        Assert.True(turned <= 0.5f, $"the welded entity turned {turned} degrees");
    }

    [Fact]
    public void A_weld_to_a_free_cube_keeps_the_entities_together_when_a_body_centre_changes()
    {
        var (world, physics) = Scene(0);
        var cube = Cube(world, new Vector3(2, 2, 2), new Vector3(-5, 0, 0));
        physics.SetBody(cube, 1);
        var mesh = Tetrahedron(world);
        physics.SetBody(mesh, 1, BodyShape.Box);
        physics.CreateFixedJoint(mesh, cube);
        var (held, turn) = (Local(cube, mesh.GetPosition(true)), Quaternion.Conjugate(Rotation(cube)) * Rotation(mesh));
        Run(world, 0.5f);

        physics.SetBody(mesh, 1, BodyShape.Hull);
        physics.BodyOf(cube)!.Push(new Vector3(0, 0, 2), new Vector3(-5, 1, 0));   // set the pair moving and turning
        var (drift, twist) = (0f, 0f);
        for (var i = 0; i < 120; i++)
        {
            world.Update();
            drift = MathF.Max(drift, (mesh.GetPosition(true) - Vector3.Transform(held, cube.WorldMatrix)).Length());
            twist = MathF.Max(twist, Degrees(Quaternion.Conjugate(Rotation(cube)) * Rotation(mesh), turn));
        }

        output.WriteLine($"drift {drift}, twist {twist} degrees");
        Assert.True(drift <= 0.02f, $"the mesh drifted {drift} from where the cube's pose puts it");
        Assert.True(twist <= 0.5f, $"the mesh turned {twist} degrees against the cube");
    }

    /// <summary>How far apart a joint's point is on two entities now, from where it was on each (in each one's own
    /// space) when made.</summary>
    static float PointGap(Entity a, Vector3 onA, Entity b, Vector3 onB) =>
        (Vector3.Transform(onA, a.WorldMatrix) - Vector3.Transform(onB, b.WorldMatrix)).Length();

    [Fact]
    public void A_ball_joint_to_a_static_polygon_mesh_holds_its_point()
    {
        var (world, physics) = Scene();
        var floor = ShapeScene.Floor(world, 2);
        floor.SetPosition(0, 10, 0);
        Assert.Equal(BodyShape.Polygons, physics.SetBody(floor, 0).Shape);
        var weight = Cube(world, Vector3.One, new Vector3(1, 8, 0));
        physics.SetBody(weight, 1);
        var point = new Vector3(0, 10, 0);
        var joint = physics.CreateBallJoint(weight, floor, point);
        var (onWeight, onFloor) = (Local(weight, point), Local(floor, point));

        var (gap, swing) = (0f, 0f);
        for (var i = 0; i < 300; i++)
        {
            world.Update();
            gap = MathF.Max(gap, PointGap(weight, onWeight, floor, onFloor));
            swing = MathF.Max(swing, MathF.Abs(weight.GetX(true)));
        }

        output.WriteLine($"gap {gap}, swing {swing}");
        Assert.True(joint.Connected);
        Assert.True(physics.BodyOf(floor)!.Kinematic);
        Assert.True(gap <= 0.02f, $"the joint point opened by {gap}");
        Assert.True(swing > 0.5f, $"the weight swung only {swing}");
    }

    [Fact]
    public void A_ball_joint_to_a_terrain_holds_its_point()
    {
        var (world, physics) = Scene();
        var terrain = ShapeScene.Terrain(world, 32, 0.5f);
        Assert.Equal(BodyShape.Polygons, physics.SetBody(terrain, 0).Shape);
        var weight = Cube(world, Vector3.One, new Vector3(17, 3, 16));
        physics.SetBody(weight, 1);
        var point = new Vector3(16, 5, 16);
        var joint = physics.CreateBallJoint(weight, terrain, point);
        var (onWeight, onTerrain) = (Local(weight, point), Local(terrain, point));

        var (gap, swing) = (0f, 0f);
        for (var i = 0; i < 300; i++)
        {
            world.Update();
            gap = MathF.Max(gap, PointGap(weight, onWeight, terrain, onTerrain));
            swing = MathF.Max(swing, MathF.Abs(weight.GetX(true) - 16));
        }

        output.WriteLine($"gap {gap}, swing {swing}");
        Assert.True(joint.Connected);
        Assert.True(gap <= 0.02f, $"the joint point opened by {gap}");
        Assert.True(swing > 0.5f, $"the weight swung only {swing}");
    }

    [Fact]
    public void A_hinge_on_an_off_centre_hull_body_holds_its_point()
    {
        // a door 2 x 4 x 0.2 whose mesh lies right of its origin (x 0 to 2), a hull of mass 1, hinged to the world at
        // its origin on (0, 1, 0) and pushed at its free edge
        var (world, physics) = Scene(0);
        var door = world.CreateCube();
        MeshOps.Scale(door, 1, 2, 0.1f);
        MeshOps.Position(door, 1, 0, 0);
        Assert.Equal(BodyShape.Hull, physics.SetBody(door, 1, BodyShape.Hull).Shape);
        var joint = physics.CreateHingeJoint(door, null, Vector3.Zero, Vector3.UnitY);
        physics.BodyOf(door)!.Push(new Vector3(0, 0, 4), new Vector3(2, 0, 0));

        var gap = 0f;
        for (var i = 0; i < 120; i++)
        {
            world.Update();
            gap = MathF.Max(gap, door.GetPosition(true).Length());
        }

        output.WriteLine($"gap {gap}, yaw {door.Yaw(true)}");
        Assert.True(joint.Connected);
        Assert.True(gap <= 0.02f, $"the hinge point moved {gap}");
        Assert.True(MathF.Abs(door.Yaw(true)) > 30, $"the door turned only to yaw {door.Yaw(true)}");
    }

    /// <summary>A pendulum far from everything else (x 50), so that the world has a joint.</summary>
    static Joint FarPendulum(World world, PhysicsWorld physics)
    {
        var bar = Cube(world, new Vector3(1, 4, 1), new Vector3(50, 8, 0));
        physics.SetBody(bar, 1);
        return physics.CreateBallJoint(bar, null, new Vector3(50, 10, 0));
    }

    [Fact]
    public void A_stack_beside_a_joint_stands_and_sleeps()
    {
        // StackTests' stack at s 1, g 9.81 (10 boxes, as its AssertStands expects), with a pendulum in the world
        var (world, physics) = Scene();
        FarPendulum(world, physics);
        physics.SetBody(Cube(world, new Vector3(20, 1, 20), new Vector3(0, -0.5f, 0)), 0);
        var boxes = new Model[10];
        for (var i = 0; i < boxes.Length; i++)
        {
            boxes[i] = Cube(world, Vector3.One, new Vector3(0, 0.5f + i * 1.01f + 0.01f, 0));
            physics.SetBody(boxes[i], 1);
        }

        Run(world, 10);

        StackTests.AssertStands(1, physics, boxes);
    }

    /// <summary>The first rebound height over the drop height of a ball of diameter 1 and bounce 0.8 dropped from 2
    /// above a static ground, with or without a pendulum in the world.</summary>
    static float Rebound(bool withJoint)
    {
        var (world, physics) = Scene();
        if (withJoint) FarPendulum(world, physics);
        physics.SetBody(Cube(world, new Vector3(40, 1, 40), new Vector3(0, -0.5f, 0)), 0);
        var ball = Sphere(world, 1, new Vector3(0, 2.5f, 0));
        var body = physics.SetBody(ball, 1);
        body.Bounce = 0.8f;
        var previous = 0f;
        for (var i = 0; i < 180; i++)
        {
            world.Update();
            var gap = ball.GetY(true) - 0.5f;
            var vy = body.Velocity.Y;
            if (previous > 0 && vy <= 0 && gap > 0.002f) return gap / 2;
            previous = vy;
        }
        Assert.Fail("no rebound within 3 s");
        return 0;
    }

    [Fact]
    public void A_bounce_beside_a_joint_rises_as_high_as_without_it()
    {
        var (without, with) = (Rebound(false), Rebound(true));

        output.WriteLine($"rebound / drop: {without:0.0000} without a joint, {with:0.0000} with one");
        // half the width of Part 1's range for a drop (BounceTests: 0.19 to 0.25)
        Assert.Equal(without, with, 0.03f);
    }

    /// <summary>The force reported after 0.5 s for ContactTests' box of mass 3 resting on a static ground, with or
    /// without a pendulum in the world.</summary>
    static float RestingForce(bool withJoint)
    {
        var (world, physics) = Scene();
        if (withJoint) FarPendulum(world, physics);
        physics.SetBody(Cube(world, new Vector3(40, 1, 40), new Vector3(0, -0.5f, 0)), 0);
        var box = Cube(world, Vector3.One, new Vector3(0, 0.51f, 0));
        physics.SetBody(box, 3);

        Run(world, 0.5f);

        return Assert.Single(box.Collisions).Force;
    }

    [Fact]
    public void The_resting_force_beside_a_joint_is_the_weight()
    {
        var (without, with) = (RestingForce(false), RestingForce(true));

        output.WriteLine($"force {without} without a joint, {with} with one");
        Assert.Equal(3 * G, with, 0.15f * 3 * G);
        // measured 29.415 without and 29.426 with: the joint's substeps change it by about 0.04%
        Assert.Equal(without, with, 0.05f);
    }

    [Fact]
    public void Joints_raise_the_substeps_only_while_one_exists()
    {
        var (world, physics) = Scene();
        var box = Cube(world, Vector3.One, new Vector3(5, 0, 0));
        physics.SetBody(box, 1);
        world.Update();
        Assert.Equal(1, physics.Simulation!.Solver.SubstepCount);   // Part 1's count for a unit box under 9.81

        var joint = FarPendulum(world, physics);
        world.Update();
        Assert.Equal(JointSet.Substeps, physics.Simulation.Solver.SubstepCount);

        physics.FreeJoint(joint);
        world.Update();
        Assert.Equal(1, physics.Simulation.Solver.SubstepCount);

        // the joint also goes with RemoveBody and with freeing the entity of a jointed body
        foreach (var remove in new Action<Entity>[] { e => physics.RemoveBody(e), e => e.Free() })
        {
            var bar = FarPendulum(world, physics).Entity1;
            world.Update();
            Assert.Equal(JointSet.Substeps, physics.Simulation.Solver.SubstepCount);

            remove(bar);
            world.Update();
            Assert.Equal(0, physics.JointCount);
            Assert.Equal(1, physics.Simulation.Solver.SubstepCount);
        }

        // Part 1's own count is kept when it is higher: a box of 0.01 under 9.81 gets 8
        var (small, smallPhysics) = Scene();
        smallPhysics.SetBody(Cube(small, new Vector3(0.01f, 0.01f, 0.01f), Vector3.Zero), 1);
        FarPendulum(small, smallPhysics);
        small.Update();
        Assert.Equal(Math.Max(8, JointSet.Substeps), smallPhysics.Simulation!.Solver.SubstepCount);
    }
}

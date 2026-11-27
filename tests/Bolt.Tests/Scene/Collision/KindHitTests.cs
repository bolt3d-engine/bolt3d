using System.Globalization;
using System.Numerics;
using System.Text;
using Bolt.Scene;

namespace Bolt.Tests.Scene.Collision;

/// <summary>
/// Collisions and picks against the entity kinds that are not mesh models: terrain (terrain.cpp <c>collide</c>), planes
/// (planemodel.cpp <c>collide</c>), sprites (no <c>collide</c>: never hit by the polygon method) and a terrain's copy
/// (a plain object). The sphere and box methods use the destination's radius or box whatever its kind (world.cpp
/// <c>hitTest</c>). Each test runs a Blitz program's steps through the scene layer, prints the same lines and compares
/// them with what real Blitz3D printed, confirmed on Blitz3D 1.98 (tools/BlitzOracle, 2026-11-27).
/// </summary>
/// <remarks>
/// Comparison: numbers are rounded to 6 significant digits and compared as digits (a printed 0.0 demands exactly zero);
/// <c>~v</c> is a known x87 last-digit difference, within 2e-6 relative; <c>~a</c> is within 1e-6 absolute (the
/// collision time of a sphere resting on a surface, about 0.001: the epsilon over the length of the move, where a
/// last-bit difference in the resting position shows directly). Other tokens compare exactly.
/// </remarks>
public sealed class KindHitTests
{
    /// <summary>The Blitz program of <see cref="Collisions_against_terrain_and_planes_by_each_method"/>.</summary>
    const string CollideProgram = """
        Graphics3D 320,240,0,2
        Function Show(s)
        	Print "  "+EntityX(s)+" "+EntityY(s)+" "+EntityZ(s)+" "+CountCollisions(s)
        	For i=1 To CountCollisions(s)
        		Print "    "+CollisionX(s,i)+" "+CollisionY(s,i)+" "+CollisionZ(s,i)+" "+CollisionNX(s,i)+" "+CollisionNY(s,i)+" "+CollisionNZ(s,i)+" "+CollisionTime(s,i)+" "+CollisionSurface(s,i)+" "+CollisionTriangle(s,i)
        	Next
        End Function
        Function Drop(label$,x#,y#,z#,r#,dx#,dy#,dz#,n)
        	Print label
        	s=CreatePivot() : EntityType s,1 : EntityRadius s,r : PositionEntity s,x,y,z
        	For f=1 To n
        		TranslateEntity s,dx,dy,dz
        		UpdateWorld
        		Show(s)
        	Next
        	FreeEntity s
        End Function

        cam=CreateCamera()
        t=CreateTerrain(16)
        For gz=0 To 15 : For gx=0 To 15 : ModifyTerrain t,gx,gz,(16-gx)/20.0 : Next : Next
        ScaleEntity t,1,8,1
        PositionEntity t,-8,-2,5 : Print "iv1 "+EntityInView(t,cam)
        PositionEntity t,-8,-2,-5 : Print "iv2 "+EntityInView(t,cam)
        PositionEntity t,0.5,0,10 : Print "iv3 "+EntityInView(t,cam)
        PositionEntity t,20,0,10 : Print "iv4 "+EntityInView(t,cam)
        PositionEntity t,0,0,0
        EntityType t,2

        ; terrain, polygon, slide
        Collisions 1,2,2,2
        Drop("tA",3,8,5,0.5,0.2,-1,0.1,5)
        ; terrain, sphere method (its EntityRadius), stop
        ClearCollisions : Collisions 1,2,1,1 : EntityRadius t,2
        Drop("tS",0.5,5,0.3,0.5,0,-1,0,5)
        ; terrain, box method (its EntityBox), stop
        ClearCollisions : Collisions 1,2,3,1 : EntityBox t,0,0,0,16,2,16
        Drop("tB",4,5,4,0.5,0.1,-1,0,5)
        HideEntity t

        p=CreatePlane() : EntityType p,2
        RotateEntity p,0,0,30
        ClearCollisions : Collisions 1,2,2,2
        Drop("pA",0,5,0,1,0,-1,0,5)
        RotateEntity p,0,0,0
        ClearCollisions : Collisions 1,2,1,1 : EntityRadius p,1.5
        Drop("pS",0.3,5,0.2,0.5,0,-1,0,5)
        ClearCollisions : Collisions 1,2,3,1 : EntityBox p,-10,-1,-10,20,1,20
        Drop("pB",2,5,3,0.5,0,-1,0,5)
        End
        """;

    /// <summary>What <see cref="CollideProgram"/> printed on Blitz3D 1.98. iv1/iv2: a terrain whose grid reaches
    /// into view but whose position is outside it is not in view (tested by position, as bbEntityInView for a model
    /// that is not a mesh model).</summary>
    const string CollidePrinted = """
        iv1 0
        iv2 0
        iv3 1
        iv4 0
        tA
          3.2 7.0 5.1 0
          3.4 6.0 5.2 0
          3.76022 5.42559 5.3 1
            3.31897 5.05639 5.24757 0.35233 0.935876 0.0 0.475675 0 65535
          4.26513 5.23551 5.4 1
            3.58429 4.9565 5.30012 0.35233 0.935876 0.0 0.00115489 0 65535
          4.78539 5.02075 5.5 1
            4.07711 4.76855 5.4004 0.377643 0.925951 0.0 0.00398494 0 65535
        tS
          0.5 4.0 0.3 0
          0.5 3.0 0.3 0
          0.5 2.43208 0.3 1
            0.4 1.94484 0.24 0.2 0.97242 0.12 0.568951 0 65535
          0.5 2.43208 0.3 1
            0.4 1.94484 0.24 0.2 0.97242 0.12 0.0010283 0 65535
          0.5 2.43208 0.3 1
            0.4 1.94484 0.24 0.2 0.97242 0.12 0.0010283 0 65535
        tB
          4.1 4.0 4.0 0
          4.2 3.0 4.0 0
          4.2499 2.501 4.0 1
            4.25 2.0 4.0 0.0 1.0 0.0 0.5 0 65535
          4.2499 2.501 4.0 1
            4.25 2.0 4.0 0.0 1.0 0.0 9.99928e-004 0 65535
          4.2499 2.501 4.0 1
            4.25 2.0 4.0 0.0 1.0 0.0 9.99928e-004 0 65535
        pA
          0.0 4.0 0.0 0
          0.0 3.0 0.0 0
          0.0 2.0 0.0 0
          -0.0674873 1.11689 0.0 1
            0.5 0.288675 0.0 -0.5 0.866025 0.0 0.845299 0 65535
          -0.5005 0.866891 0.0 1
            0.432513 0.249711 0.0 -0.5 0.866025 0.0 0.00115462 0 65535
        pS
          0.3 4.0 0.2 0
          0.3 3.0 0.2 0
          0.3 2.0 0.2 0
          0.3 1.96825 0.2 1
            0.225 1.47542 0.15 0.15 0.983616 0.1 0.0327685 0 65535
          0.3 1.96825 0.2 1
            0.225 1.47542 0.15 0.15 0.983616 0.1 0.0010165 0 65535
        pB
          2.0 4.0 3.0 0
          2.0 3.0 3.0 0
          2.0 2.0 3.0 0
          2.0 1.0 3.0 0
          2.0 0.501 3.0 1
            2.0 0.0 3.0 0.0 1.0 0.0 0.5 0 65535
        """;

    /// <summary>The Blitz program of <see cref="Picks_of_terrain_planes_sprites_and_a_terrain_copy"/>. <c>P</c> prints
    /// the label, whether the pick returned the expected entity, whether <c>PickedEntity</c> is it, then the pick
    /// state.</summary>
    const string PickProgram = """
        Graphics3D 320,240,0,2
        Function P(label$,e,want)
        	Print label+" "+(e=want)+" "+(PickedEntity()=want)+" "+PickedX()+" "+PickedY()+" "+PickedZ()+" "+PickedNX()+" "+PickedNY()+" "+PickedNZ()+" "+PickedTime()+" "+PickedSurface()+" "+PickedTriangle()
        End Function

        cam=CreateCamera()
        t=CreateTerrain(16)
        For gz=0 To 15 : For gx=0 To 15 : ModifyTerrain t,gx,gz,(16-gx)/20.0 : Next : Next
        ScaleEntity t,1,8,1
        EntityPickMode t,2
        P("tl0",LinePick(5,20,6,0,-30,0),t)
        P("tl1",LinePick(5.3,20,6.7,1,-30,0.5,0.5),t)
        PositionEntity cam,8,15,-5 : RotateEntity cam,45,0,0
        P("tc0",CameraPick(cam,170,113),t)
        P("tc1",CameraPick(cam,100,150),t)
        c=CopyEntity(t) : EntityPickMode c,2 : HideEntity t
        P("tcopy",LinePick(5,20,6,0,-30,0),c)
        FreeEntity c
        HideEntity t

        p=CreatePlane() : EntityPickMode p,2
        PositionEntity p,1,-1,2 : RotateEntity p,0,0,30
        P("pl0",LinePick(0,5,0,0,-20,0),p)
        P("pl1",LinePick(0.5,5,0.5,1,-20,2,0.75),p)
        PositionEntity cam,0,6,-8 : RotateEntity cam,30,10,0
        P("pc0",CameraPick(cam,160,120),p)
        P("pc1",CameraPick(cam,40,200),p)
        HideEntity p

        PositionEntity cam,0,0,0 : RotateEntity cam,0,0,0
        s=CreateSprite() : PositionEntity s,0,0,10 : EntityPickMode s,1 : EntityRadius s,0.7
        P("s1l",LinePick(0.5,0,0,0,0,20),s)
        P("s1c",CameraPick(cam,165,125),s)
        EntityPickMode s,2
        P("s2l",LinePick(0,0,0,0,0,20),s)
        P("s2c",CameraPick(cam,160,120),s)
        End
        """;

    /// <summary>What <see cref="PickProgram"/> printed on Blitz3D 1.98: terrain and plane hits leave the surface 0 and
    /// the triangle 65535 (their collide does not set them); a terrain's copy and a sprite in polygon mode are never
    /// hit; a sprite in sphere mode is hit by its radius. pc1's z (0.115856 here, 8e-7 away) is a small coordinate of
    /// a far hit (x about -14), so its last bit is absolute: <c>~a</c>. (tc0 first picked pixel 160,120, which lands
    /// exactly on a grid line between two cells of different slope: a tie that the last bit decides, so it was moved
    /// off the line.)</summary>
    const string PickPrinted = """
        tl0 1 1 5.0 4.39216 6.0 0.377643 0.925951 0.0 0.520261 0 65535
        tl1 1 1 5.6245 4.13746 6.95666 0.377643 0.925951 0.0 0.513319 0 65535
        tc0 1 1 9.13343 2.73774 8.3843 0.377643 0.925951 0.0 0.0181349 0 65535
        tc1 1 1 3.52466 4.97895 1.85651 0.35233 0.935876 0.0 0.0119342 0 65535
        tcopy 0 0 3.52466 4.97895 1.85651 0.35233 0.935876 0.0 1.0 0 65535
        pl0 1 1 0.0 -1.57735 0.0 -0.5 0.866025 0.0 0.328868 0 65535
        pl1 1 1 1.13853 -0.920023 1.02705 -0.5 0.866025 0.0 0.263525 0 65535
        pc0 1 1 -2.75793 -3.16964 7.641 -0.5 0.866025 0.0 0.0183393 0 65535
        pc1 1 1 -14.4042 -9.8936 ~a0.115857 -0.5 0.866025 0.0 0.0170347 0 65535
        s1l 1 1 0.5 0.0 9.5101 0.714286 0.0 -0.699854 0.475505 0 65535
        s1c 1 1 0.294932 -0.294932 9.43784 0.421334 -0.421334 -0.803091 0.00943784 0 65535
        s2l 0 0 0.294932 -0.294932 9.43784 0.421334 -0.421334 -0.803091 1.0 0 65535
        s2c 0 0 0.294932 -0.294932 9.43784 0.421334 -0.421334 -0.803091 1.0 0 65535
        """;

    // ---------------------------------------------------------------- the programs in C#

    sealed class Printer
    {
        readonly StringBuilder _out = new();

        public void Print(params object[] tokens) =>
            _out.Append(string.Join(' ', tokens.Select(t => t is float f ? f.ToString("R", CultureInfo.InvariantCulture) : t.ToString()))).Append('\n');

        public string Output => _out.ToString();
    }

    static Terrain Slope(World w)
    {
        var t = w.CreateTerrain(16);
        for (var gz = 0; gz <= 15; gz++)
            for (var gx = 0; gx <= 15; gx++)
                t.SetHeight(gx, gz, (16 - gx) / 20.0f);
        t.SetScale(1, 8, 1);
        return t;
    }

    static void Show(Printer o, Entity s)
    {
        var p = s.GetPosition(true);
        o.Print("", p.X, p.Y, p.Z, s.Collisions.Count);
        foreach (var c in s.Collisions)
            o.Print("", c.Position.X, c.Position.Y, c.Position.Z, c.Normal.X, c.Normal.Y, c.Normal.Z, c.Time,
                c.Surface is null ? 0 : -1, c.Triangle);
    }

    static void Drop(Printer o, World w, string label, float x, float y, float z, float r, float dx, float dy, float dz, int n)
    {
        o.Print(label);
        var s = w.CreatePivot();
        s.CollisionType = 1;
        s.SetRadius(r);
        s.SetPosition(x, y, z);
        for (var f = 1; f <= n; f++)
        {
            s.Translate(dx, dy, dz);
            w.Update();
            Show(o, s);
        }
        s.Free();
    }

    [Fact]
    public void Collisions_against_terrain_and_planes_by_each_method()
    {
        var o = new Printer();
        using var w = new World();
        w.SetDefaultViewport(0, 0, 320, 240);
        var cam = w.CreateCamera();
        var t = Slope(w);
        foreach (var (label, at) in new[] { ("iv1", new Vector3(-8, -2, 5)), ("iv2", new Vector3(-8, -2, -5)),
                     ("iv3", new Vector3(0.5f, 0, 10)), ("iv4", new Vector3(20, 0, 10)) })
        {
            t.SetPosition(at.X, at.Y, at.Z);
            o.Print(label, cam.IsInView(t) ? 1 : 0);
        }
        t.SetPosition(0, 0, 0);
        t.CollisionType = 2;

        w.Collisions(1, 2, 2, 2);
        Drop(o, w, "tA", 3, 8, 5, 0.5f, 0.2f, -1, 0.1f, 5);
        w.ClearCollisions(); w.Collisions(1, 2, 1, 1); t.SetRadius(2);
        Drop(o, w, "tS", 0.5f, 5, 0.3f, 0.5f, 0, -1, 0, 5);
        w.ClearCollisions(); w.Collisions(1, 2, 3, 1); t.SetBox(0, 0, 0, 16, 2, 16);
        Drop(o, w, "tB", 4, 5, 4, 0.5f, 0.1f, -1, 0, 5);
        t.Hidden = true;

        var p = w.CreatePlane();
        p.CollisionType = 2;
        p.SetRotation(0, 0, 30);
        w.ClearCollisions(); w.Collisions(1, 2, 2, 2);
        Drop(o, w, "pA", 0, 5, 0, 1, 0, -1, 0, 5);
        p.SetRotation(0, 0, 0);
        w.ClearCollisions(); w.Collisions(1, 2, 1, 1); p.SetRadius(1.5f);
        Drop(o, w, "pS", 0.3f, 5, 0.2f, 0.5f, 0, -1, 0, 5);
        w.ClearCollisions(); w.Collisions(1, 2, 3, 1); p.SetBox(-10, -1, -10, 20, 1, 20);
        Drop(o, w, "pB", 2, 5, 3, 0.5f, 0, -1, 0, 5);

        AssertSame(CollidePrinted, o.Output);
    }

    [Fact]
    public void Picks_of_terrain_planes_sprites_and_a_terrain_copy()
    {
        var o = new Printer();
        using var w = new World();
        w.SetDefaultViewport(0, 0, 320, 240);
        var cam = w.CreateCamera();
        void P(string label, PickResult? e, Entity want)
        {
            var s = w.LastPick;
            o.Print(label, e?.Entity == want ? 1 : 0, s.Entity == want ? 1 : 0, s.Position.X, s.Position.Y, s.Position.Z,
                s.Normal.X, s.Normal.Y, s.Normal.Z, s.Time, s.Surface is null ? 0 : -1, s.Triangle);
        }

        var t = Slope(w);
        t.SetPickMode(2);
        P("tl0", w.LinePick(new(5, 20, 6), new(0, -30, 0)), t);
        P("tl1", w.LinePick(new(5.3f, 20, 6.7f), new(1, -30, 0.5f), 0.5f), t);
        cam.SetPosition(8, 15, -5); cam.SetRotation(45, 0, 0);
        P("tc0", cam.Pick(170, 113), t);
        P("tc1", cam.Pick(100, 150), t);
        var c = t.Copy();
        c.SetPickMode(2);
        t.Hidden = true;
        P("tcopy", w.LinePick(new(5, 20, 6), new(0, -30, 0)), c);
        c.Free();

        var p = w.CreatePlane();
        p.SetPickMode(2);
        p.SetPosition(1, -1, 2); p.SetRotation(0, 0, 30);
        P("pl0", w.LinePick(new(0, 5, 0), new(0, -20, 0)), p);
        P("pl1", w.LinePick(new(0.5f, 5, 0.5f), new(1, -20, 2), 0.75f), p);
        cam.SetPosition(0, 6, -8); cam.SetRotation(30, 10, 0);
        P("pc0", cam.Pick(160, 120), p);
        P("pc1", cam.Pick(40, 200), p);
        p.Hidden = true;

        cam.SetPosition(0, 0, 0); cam.SetRotation(0, 0, 0);
        var s = w.CreateSprite();
        s.SetPosition(0, 0, 10); s.SetPickMode(1); s.SetRadius(0.7f);
        P("s1l", w.LinePick(new(0.5f, 0, 0), new(0, 0, 20)), s);
        P("s1c", cam.Pick(165, 125), s);
        s.SetPickMode(2);
        P("s2l", w.LinePick(new(0, 0, 0), new(0, 0, 20)), s);
        P("s2c", cam.Pick(160, 120), s);

        AssertSame(PickPrinted, o.Output);
    }

    /// <summary>A terrain's copy is a plain object in Blitz3D (<c>Object::collide</c>: never hit). Here it is a
    /// model, so the engine could give it surfaces; they must not make it answer the polygon method, while the sphere
    /// method still hits it by its radius (world.cpp <c>hitTest</c>).</summary>
    [Fact]
    public void Surfaces_given_to_a_kind_that_is_not_a_mesh_model_are_not_hit()
    {
        using var w = new World();
        var copy = w.CreateTerrain(4).Copy();
        var s = copy.CreateSurface();
        var (a, b, c) = (s.AddVertex(-5, 0, -5), s.AddVertex(-5, 0, 5), s.AddVertex(5, 0, 5));
        s.AddTriangle(a, b, c);
        s.AddTriangle(a, c, s.AddVertex(5, 0, -5));
        copy.SetPickMode(2);
        Assert.Null(w.LinePick(new(0.5f, 5, 0.2f), new(0, -10, 0)));
        copy.SetPickMode(1);
        copy.SetRadius(1);
        Assert.Same(copy, w.LinePick(new(0.5f, 5, 0.2f), new(0, -10, 0))?.Entity);
    }

    /// <summary>MD2 models, mirrors and listeners have no shape of their own in Blitz3D (md2model.h, mirror.h and
    /// listener.h declare no <c>collide</c>, so they keep <c>Object::collide</c>: never hit). As a collision
    /// destination and as a pick target the polygon method therefore never hits them, while the sphere and box
    /// methods use their radius and box as any entity's (world.cpp <c>hitTest</c>). Expectations from the C++; not
    /// run on the oracle.</summary>
    [Theory]
    [InlineData("md2")]
    [InlineData("mirror")]
    [InlineData("listener")]
    public void Kinds_without_a_shape_are_hit_by_sphere_and_box_and_never_by_polygon(string kind)
    {
        var dir = Directory.CreateTempSubdirectory("bolt-kind-").FullName;
        try
        {
            using var w = new World();
            Entity e;
            if (kind == "md2")
            {
                var path = Path.Combine(dir, "t.md2");
                File.WriteAllBytes(path, new Loading.Md2Builder().Build());
                e = w.LoadMd2(path)!;
            }
            else
            {
                e = kind == "mirror" ? w.CreateMirror() : w.CreateListener();
            }
            e.SetRadius(1);
            e.SetBox(-2, -1, -2, 4, 2, 4);

            // pick target: a ray straight down through the entity's position
            foreach (var mode in new[] { 1, 3 })
            {
                e.SetPickMode(mode);
                var hit = w.LinePick(new(0.25f, 5, 0), new(0, -10, 0));
                Assert.Same(e, hit?.Entity);
                Assert.Equal(mode == 1 ? MathF.Sqrt(1 - 0.25f * 0.25f) : 1, hit!.Value.Position.Y, 1e-5f);
            }
            e.SetPickMode(2);
            Assert.Null(w.LinePick(new(0.25f, 5, 0), new(0, -10, 0)));
            e.SetPickMode(0);

            // collision destination: a ball of radius 0.5 dropped from above, stopping where it touches
            e.CollisionType = 2;
            foreach (var method in new[] { 1, 3, 2 })
            {
                w.ClearCollisions();
                w.Collisions(1, 2, method, 1);
                var ball = w.CreatePivot();
                ball.SetRadius(0.5f);
                ball.SetPosition(0, 5, 0);
                ball.CollisionType = 1;
                ball.SetPosition(0, -5, 0);
                w.Update();
                if (method == 2)
                {
                    Assert.Empty(ball.Collisions);
                    Assert.Equal(-5, ball.GetY(true));
                }
                else
                {
                    Assert.Same(e, Assert.Single(ball.Collisions).Entity);
                    Assert.Same(e, ball.Collided(2));
                    Assert.Equal(1.5f, ball.GetY(true), 0.01f);
                }
                ball.Free();
            }
        }
        finally
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    // ---------------------------------------------------------------- comparison

    static void AssertSame(string printed, string output)
    {
        var expected = printed.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var actual = output.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var wrong = new List<string>();
        for (var i = 0; i < Math.Max(expected.Length, actual.Length); i++)
        {
            var e = i < expected.Length ? expected[i].Split(' ') : [];
            var a = i < actual.Length ? actual[i].Split(' ') : [];
            if (e.Length != a.Length)
            {
                wrong.Add($"line {i + 1}: expected '{string.Join(' ', e)}', got '{string.Join(' ', a)}'");
                continue;
            }
            for (var k = 0; k < e.Length; k++)
                if (!Same(e[k], a[k])) wrong.Add($"line {i + 1} ({e[0]})[{k}]: expected {e[k]}, got {a[k]}");
        }
        Assert.True(wrong.Count == 0, string.Join("\n", wrong));
    }

    static bool Same(string expected, string actual)
    {
        var mark = expected.StartsWith("~a") ? 2 : expected.StartsWith('~') ? 1 : 0;
        var text = expected[mark..];
        if (!float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var e)
            || !float.TryParse(actual, NumberStyles.Float, CultureInfo.InvariantCulture, out var a))
            return text == actual;
        if (mark == 2) return MathF.Abs(a - e) <= 1e-6f;
        if (mark == 1) return MathF.Abs(a - e) <= 2e-6f * MathF.Abs(e);
        if (e == 0) return a == 0;
        return e.ToString("E5", CultureInfo.InvariantCulture) == a.ToString("E5", CultureInfo.InvariantCulture);
    }
}

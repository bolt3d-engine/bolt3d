using Bolt.Scene.Geom;

namespace Bolt.Scene.Collision;

/// <summary>
/// The world's collide step (<see cref="World.Collider"/>): a line-by-line port of blitz3d/world.cpp
/// <c>World::collide</c> (the "NEW VERSION" that 1.98 compiles), <c>hitTest</c> and <c>collided</c>, with the
/// per-type lists of <c>World::update</c>. Single precision, same operations in the same order.
/// </summary>
/// <remarks>
/// <para>A source moves from its previous world position (<see cref="Entity.PreviousWorldTform"/>) towards its current
/// one. Each pass of the loop tests the swept sphere against every enabled destination of every rule of the source's
/// type (no broad phase, as Blitz3D) placed by its previous world transform, takes the nearest hit, records it in
/// both entities, and stops or slides; after 10 hits (<c>MAX_HITS</c>, confirmed on Blitz3D 1.98: 9 records, then the
/// source goes back to where it started) or when squeezed between two parallel planes, the source is put back where
/// it started.</para>
/// <para>An ellipsoid (y radius not equal to the x radius) is swept as a sphere of the x radius in a space scaled in y
/// by x/y: the line, and each destination's transform through <c>y_tform</c>.</para>
/// <para>Nothing is allocated per test: the lists are reused from update to update.</para>
/// </remarks>
internal sealed class CollideLoop(World world) : ICollider
{
    /// <summary>world.cpp <c>MAX_HITS</c> of the NEW VERSION (the OLD one had 100).</summary>
    const int MaxHits = 10;

    const int MethodSphere = 1, MethodPolygon = 2, MethodBox = 3;
    const int ResponseStop = 1, ResponseSlide = 2, ResponseSlideXZ = 3;

    // world.h _objsByType: the enabled entities per collision type, in tree order, during an update
    readonly List<Entity>?[] _byType = new List<Entity>?[World.MaxCollisionType + 1];
    readonly List<int> _filled = [];

    /// <summary>The world it collides in.</summary>
    public World World { get; } = world;

    public void Begin(IReadOnlyList<Entity> enabled)
    {
        for (var i = 0; i < enabled.Count; i++)
        {
            var o = enabled[i];
            var n = o.CollisionTypeValue;
            if (n == 0) continue;
            var list = _byType[n] ??= [];
            if (list.Count == 0) _filled.Add(n);
            list.Add(o);
        }
    }

    public void End()
    {
        foreach (var n in _filled) _byType[n]!.Clear();
        _filled.Clear();
    }

    public void Collide(Entity entity, float elapsed)
    {
        if (entity.CollisionTypeValue != 0 && !entity.PhysicsDriven) Collide(entity);
    }

    /// <summary>world.cpp <c>World::collide(Object *src)</c>.</summary>
    void Collide(Entity src)
    {
        var dv = src.WorldTform.V;
        var sv = src.PreviousWorldTform.V;

        // C++ Vector ==: within EPSILON on each axis. A NaN move is not "equal" (x2 nanW: an entity moved by NaN in z
        // stays at NaN, it is not put back to sv), so the IEEE comparison is right here.
        if (sv.EpsilonEquals(dv))
        {
            if (dv.X != sv.X || dv.Y != sv.Y || dv.Z != sv.Z)
                src.MoveToWorldPosition(sv);
            return;
        }

        var panic = sv;

        // static Transform y_tform (only m.j.y is ever changed, and it is set here every time)
        var yTform = new BTransform();

        var radii = src.CollisionRadii;

        float radius = radii.X, invYScale;
        float yScale = invYScale = yTform.M.J.Y = 1;

        if (radii.X != radii.Y)
        {
            yScale = yTform.M.J.Y = radius / radii.Y;
            invYScale = 1 / yScale;
            sv.Y *= yScale;
            dv.Y *= yScale;
        }

        var nHit = 0;
        BPlane plane0 = default, plane1 = default;   // Plane planes[2]
        var collLine = new BLine(sv, dv - sv);
        var dir = collLine.D;

        var td = collLine.D.Length();
        var tdXZ = new BVector(collLine.D.X, 0, collLine.D.Z).Length();

        var collinfos = World.RulesFor(src.CollisionTypeValue);
        var ruleCount = collinfos?.Count ?? 0;

        var hits = 0;
        for (;;)
        {
            var coll = new HitResult();
            Entity? collObj = null;
            CollisionRule collInfo = default;

            for (var r = 0; r < ruleCount; r++)
            {
                var rule = collinfos![r];
                var dstObjs = _byType[rule.DestinationType];
                if (dstObjs is null) continue;

                for (var k = 0; k < dstObjs.Count; k++)
                {
                    var dst = dstObjs[k];

                    if (src == dst) continue;

                    var dstTform = dst.PreviousWorldTform;

                    if (yScale == 1)
                    {
                        if (HitTest(collLine, radius, dst, dstTform, rule.Method, ref coll))
                        {
                            collObj = dst;
                            collInfo = rule;
                        }
                    }
                    else
                    {
                        if (HitTest(collLine, radius, dst, yTform * dstTform, rule.Method, ref coll))
                        {
                            collObj = dst;
                            collInfo = rule;
                        }
                    }
                }
            }
            if (collObj is null) break;

            // register collision
            if (++hits == MaxHits) break;

            Collided(src, collObj, collLine, coll, invYScale);

            var collPlane = new BPlane(collLine * coll.Time, coll.Normal);

            collPlane.D -= HitResult.Epsilon;
            coll.Time = collPlane.TIntersect(collLine);

            if (coll.Time > 0)
            {
                // update source position - ONLY IF AHEAD!
                sv = collLine * coll.Time;
                td *= 1 - coll.Time;
                tdXZ *= 1 - coll.Time;
            }

            if (collInfo.Response == ResponseStop)
            {
                dv = sv;
                break;
            }

            // find nearest point on plane to dest
            var nv = collPlane.Nearest(dv);

            if (nHit == 0)
            {
                dv = nv;
            }
            else if (nHit == 1)
            {
                if (plane0.Distance(nv) >= 0)
                {
                    dv = nv;
                    nHit = 0;
                }
                else if (MathF.Abs(plane0.N.Dot(collPlane.N)) < 1 - BGeom.Epsilon)
                {
                    dv = collPlane.Intersect(plane0).Nearest(dv);
                }
                else
                {
                    // SQUISHED!
                    hits = MaxHits;
                    break;
                }
            }
            else if (plane0.Distance(nv) >= 0 && plane1.Distance(nv) >= 0)
            {
                dv = nv;
                nHit = 0;
            }
            else
            {
                dv = sv;
                break;
            }

            var dd = dv - sv;

            // going behind initial direction? really necessary?
            if (dd.Dot(dir) <= 0)
            {
                dv = sv;
                break;
            }

            if (collInfo.Response == ResponseSlide)
            {
                var d = dd.Length();
                if (d <= BGeom.Epsilon)
                {
                    dv = sv;
                    break;
                }
                if (d > td) dd *= td / d;
            }
            else if (collInfo.Response == ResponseSlideXZ)
            {
                var d = new BVector(dd.X, 0, dd.Z).Length();
                if (d <= BGeom.Epsilon)
                {
                    dv = sv;
                    break;
                }
                if (d > tdXZ) dd *= tdXZ / d;
            }

            collLine = new BLine(sv, dd);
            dv = sv + dd;
            if (nHit++ == 0) plane0 = collPlane;
            else plane1 = collPlane;
        }

        if (hits != 0)
        {
            if (hits < MaxHits)
            {
                dv.Y *= invYScale;
                src.MoveToWorldPosition(dv);
            }
            else
            {
                src.MoveToWorldPosition(panic);
            }
        }
    }

    /// <summary>world.cpp <c>World::hitTest</c>: the swept sphere against <paramref name="obj"/> placed by
    /// <paramref name="tf"/>, by <paramref name="method"/>; replaces <paramref name="currColl"/> only with a nearer
    /// hit.</summary>
    internal static bool HitTest(in BLine line, float radius, Entity obj, in BTransform tf, int method, ref HitResult currColl)
    {
        switch (method)
        {
            case MethodSphere:
                return currColl.SphereCollide(line, radius, tf.V, obj.CollisionRadii.X);
            case MethodPolygon:
                return obj.TestHit(new HitQuery(line, radius, tf), ref currColl);
            case MethodBox:
                var t = tf;
                t.M.I.Normalize();
                t.M.J.Normalize();
                t.M.K.Normalize();
                if (currColl.BoxCollide(t.OrthoInverse() * line, radius, obj.CollisionBox))
                {
                    currColl.Normal = t.M * currColl.Normal;
                    return true;
                }
                break;
        }
        return false;
    }

    /// <summary>world.cpp <c>collided</c>: one record for each of the two entities, at the sphere's contact point
    /// (y scaled back by <paramref name="yScale"/>, the inverse y scale).</summary>
    static void Collided(Entity src, Entity dest, in BLine line, in HitResult coll, float yScale)
    {
        var coords = line * coll.Time - coll.Normal * src.CollisionRadii.X;
        coords.Y *= yScale;
        var position = coords.ToNumerics();
        var normal = coll.Normal.ToNumerics();

        src.AddCollision(new CollisionInfo(position, normal, coll.Time, dest, coll.Surface, coll.Index));
        dest.AddCollision(new CollisionInfo(position, normal, coll.Time, src, coll.Surface, coll.Index));
    }
}

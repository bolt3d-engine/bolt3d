using System.Numerics;
using System.Runtime.InteropServices;
using BepuPhysics;
using BepuPhysics.Collidables;
using BepuUtilities.Memory;
using Bolt.Scene;
using BepuMesh = BepuPhysics.Collidables.Mesh;

namespace Bolt.Physics;

/// <summary>Chooses, sizes and makes the Bepu shape of a body from its entity's own geometry, in three steps:
/// <see cref="Refusal"/> (whether the body can be made at all), <see cref="TryMeasure"/> (the shape and its size) and
/// <see cref="Build"/> (the Bepu shape).</summary>
/// <remarks><see cref="BodyShape.Auto"/> resolves the same way in each: a box for a model made by
/// <see cref="World.CreateCube"/> and not edited since, a sphere for one made by <see cref="World.CreateSphere"/>, the
/// model's own triangles (<see cref="BodyShape.Polygons"/>) for any other static mesh model with at least one triangle,
/// a terrain's height grid (also <see cref="BodyShape.Polygons"/>) for a terrain, and otherwise Part 1's rule (a box
/// of the mesh's box, or of the entity's collision box).</remarks>
internal static class ShapeBuilder
{
    /// <summary>What <see cref="TryMeasure"/> found: the shape to use (never <see cref="BodyShape.Auto"/>), its size
    /// in the world, its centre in the entity's own space, and whether it is a terrain's.</summary>
    internal readonly record struct Measured(BodyShape Shape, Vector3 Size, Vector3 Centre, bool Terrain);

    /// <summary>What <see cref="Build"/> made: the shape in the simulation's shape set, its inertia at the mass (default
    /// for a static body), its centre in the entity's own space, the version of the source it was built from (a
    /// terrain's height changes; 0 otherwise) and the number of triangles kept in a mesh or of points in a hull (0 for
    /// other shapes).</summary>
    internal readonly record struct Built(TypedIndex Shape, BodyInertia Inertia, Vector3 Centre, int Version, int Count);

    /// <summary>The largest <see cref="Terrain.Size"/> that can have a body, whatever its shape.</summary>
    internal const int MaxTerrainSize = 1024;

    /// <summary>Why a body of <paramref name="shape"/> and <paramref name="mass"/> cannot be made for
    /// <paramref name="entity"/>, in the order <see cref="BodyRefusal.MustBeStatic"/>,
    /// <see cref="BodyRefusal.TerrainTooLarge"/>, <see cref="BodyRefusal.NoMesh"/>; null when it can. A terrain's grid
    /// (<see cref="BodyShape.Auto"/> or <see cref="BodyShape.Polygons"/>) must be static, and a terrain larger than
    /// <see cref="MaxTerrainSize"/> is refused whatever the shape. A hull of anything else, at any mass, needs a mesh
    /// model with at least one vertex. Never throws.</summary>
    internal static BodyRefusal? Refusal(Entity entity, BodyShape shape, float mass)
    {
        if (entity is Terrain terrain)
        {
            if (shape is BodyShape.Auto or BodyShape.Polygons && mass > 0) return BodyRefusal.MustBeStatic;
            return !terrain.IsFreed && terrain.Size > MaxTerrainSize ? BodyRefusal.TerrainTooLarge : null;
        }
        if (shape == BodyShape.Hull) return HasVertices(entity) ? null : BodyRefusal.NoMesh;   // at any mass
        if (shape != BodyShape.Polygons) return null;
        if (mass > 0) return BodyRefusal.MustBeStatic;
        return HasTriangles(entity) ? null : BodyRefusal.NoMesh;
    }

    /// <summary>The shape and size of a body of <paramref name="shape"/> and <paramref name="mass"/> for
    /// <paramref name="entity"/>; null only when it has no size. Polygons are measured by the mesh's box times the
    /// entity's world scale (absolute values), which may be 0 on an axis (a flat floor): null only when a component of
    /// the scale is 0 or not finite. Every other shape, as before: a model with at least one vertex is measured by its
    /// mesh's box, anything else by its collision radii (sphere, capsule) or collision box (box), all times the world
    /// scale, and null when the size has a zero or non-finite extent. A terrain's grid (<see cref="BodyShape.Auto"/> or
    /// <see cref="BodyShape.Polygons"/>, at any mass) and its hull are measured by the terrain's own box: centre
    /// (Size / 2, 0.5, Size / 2), size (Size, 1, Size) times the world scale (absolute values); null as for
    /// polygons.</summary>
    internal static Measured? TryMeasure(Entity entity, BodyShape shape, float mass)
    {
        var scale = Vector3.Abs(entity.GetScale(true));
        var terrain = entity is Terrain { IsFreed: false } t && shape is BodyShape.Auto or BodyShape.Polygons or BodyShape.Hull ? t : null;
        shape = terrain is not null ? shape == BodyShape.Hull ? BodyShape.Hull : BodyShape.Polygons : Resolve(entity, shape, mass);
        if (shape is BodyShape.Polygons or BodyShape.Hull)
        {
            if (!(scale.X > 0 && scale.Y > 0 && scale.Z > 0) || !float.IsFinite(scale.X) || !float.IsFinite(scale.Y) || !float.IsFinite(scale.Z))
                return null;
            if (terrain is not null)
            {
                var n = terrain.Size;
                return new Measured(shape, new Vector3(n, 1, n) * scale, new Vector3(n / 2f, 0.5f, n / 2f), true);
            }
            return entity is Model mesh && !mesh.IsFreed && mesh.IsMesh && mesh.Mesh.Box is { Empty: false } meshBox
                ? new Measured(shape, (meshBox.B - meshBox.A).ToNumerics() * scale, meshBox.Centre.ToNumerics(), false)
                : new Measured(shape, Vector3.Zero, Vector3.Zero, false);
        }

        Vector3 extents, centre;
        if (entity is Model model && model.Mesh.Box is { Empty: false } box)
        {
            if (shape == BodyShape.Auto) shape = model.MadeAsSphere ? BodyShape.Sphere : BodyShape.Box;
            extents = (box.B - box.A).ToNumerics() * scale;
            centre = box.Centre.ToNumerics();
        }
        else if (shape is BodyShape.Box or BodyShape.Auto)
        {
            shape = BodyShape.Box;
            var (min, max) = (entity.CollisionBoxMin, entity.CollisionBoxMax);
            extents = (max - min) * scale;
            centre = (min + max) * 0.5f;
        }
        else
        {
            var (rx, ry) = (entity.RadiusX, shape == BodyShape.Capsule ? entity.RadiusY : entity.RadiusX);
            extents = new Vector3(2 * rx, 2 * ry, 2 * rx) * scale;
            centre = Vector3.Zero;
        }

        var measured = shape switch
        {
            BodyShape.Box => new Measured(BodyShape.Box, extents, centre, false),
            BodyShape.Sphere => SphereOf(MathF.Max(extents.X, MathF.Max(extents.Y, extents.Z)), centre),
            _ => CapsuleOf(MathF.Max(extents.X, extents.Z), extents.Y, centre),
        };
        var size = measured.Size;
        if (!(size.X > 0 && size.Y > 0 && size.Z > 0) || !float.IsFinite(size.X) || !float.IsFinite(size.Y) || !float.IsFinite(size.Z))
            return null;
        return measured;
    }

    /// <summary><paramref name="shape"/>, or for <see cref="BodyShape.Auto"/> on a static mesh model with triangles
    /// that was made neither by <see cref="World.CreateCube"/> (unedited) nor by <see cref="World.CreateSphere"/>,
    /// <see cref="BodyShape.Polygons"/>. Any other <see cref="BodyShape.Auto"/> is left to Part 1's rule.</summary>
    static BodyShape Resolve(Entity entity, BodyShape shape, float mass) =>
        shape == BodyShape.Auto && mass == 0 && HasTriangles(entity) && entity is Model model && !model.MadeAsCube && !model.MadeAsSphere
            ? BodyShape.Polygons
            : shape;

    /// <summary>Whether <paramref name="entity"/> is a mesh model with at least one triangle whose three corners
    /// exist.</summary>
    static bool HasTriangles(Entity entity)
    {
        if (entity is not Model model || model.IsFreed || !model.IsMesh) return false;
        foreach (var surface in model.Mesh.Surfaces)
            foreach (var t in surface.Triangles)
                if (surface.IsValidTriangle(t)) return true;
        return false;
    }

    /// <summary>Whether <paramref name="entity"/> is a mesh model with at least one vertex.</summary>
    static bool HasVertices(Entity entity)
    {
        if (entity is not Model model || model.IsFreed || !model.IsMesh) return false;
        foreach (var surface in model.Mesh.Surfaces)
            if (surface.Vertices.Length > 0) return true;
        return false;
    }

    static Measured SphereOf(float diameter, Vector3 centre) =>
        new(BodyShape.Sphere, new Vector3(diameter), centre, false);

    /// <summary>A capsule of <paramref name="diameter"/> and total <paramref name="height"/>; a sphere when it is no
    /// taller than wide.</summary>
    static Measured CapsuleOf(float diameter, float height, Vector3 centre) =>
        height <= diameter ? SphereOf(diameter, centre) : new(BodyShape.Capsule, new Vector3(diameter, height, diameter), centre, false);

    /// <summary>Adds the Bepu shape for <paramref name="measured"/> to the simulation's shape set, on this thread; for a
    /// <paramref name="mass"/> above 0 also gives the shape's own inertia. Polygons are the mesh's triangles placed in
    /// the shape's space (see <see cref="ToShape"/>), each turned to the side Bepu collides with, leaving out any
    /// whose corners are not finite or that has no area. A hull is that of at most <see cref="MaxHullPoints"/> of the
    /// mesh's vertices (see <see cref="Hull"/>); <see cref="Built.Count"/> is then the number of its points. A
    /// terrain's shapes are made from its height grid (<see cref="TerrainGrid"/>, <see cref="TerrainHull"/>), with
    /// <see cref="Built.Version"/> its <see cref="Terrain.HeightChanges"/>.</summary>
    /// <exception cref="BodyRefusedException"><see cref="BodyRefusal.NoMesh"/>: no triangle is left, or a hull of an
    /// entity that is not a mesh model. <see cref="BodyRefusal.FlatHull"/>: a hull's points have no volume.</exception>
    internal static Built Build(Simulation simulation, BufferPool pool, Entity entity, in Measured measured, float mass)
    {
        var size = measured.Size;
        return measured.Shape switch
        {
            BodyShape.Box => Convex(simulation.Shapes, new Box(size.X, size.Y, size.Z), mass, measured.Centre),
            BodyShape.Sphere => Convex(simulation.Shapes, new Sphere(size.X / 2), mass, measured.Centre),
            BodyShape.Capsule => Convex(simulation.Shapes, new Capsule(size.X / 2, size.Y - size.X), mass, measured.Centre),
            BodyShape.Polygons when measured.Terrain => TerrainGrid(simulation.Shapes, pool, (Terrain)entity, measured.Centre),
            BodyShape.Polygons => Polygons(simulation.Shapes, pool, (Model)entity, measured.Centre),
            BodyShape.Hull when measured.Terrain => TerrainHull(simulation.Shapes, pool, (Terrain)entity, measured.Centre, mass),
            BodyShape.Hull when entity is Model model && !model.IsFreed && model.IsMesh => Hull(simulation.Shapes, pool, model, measured.Centre, mass),
            BodyShape.Hull => throw new BodyRefusedException(BodyRefusal.NoMesh),
            _ => throw new ArgumentOutOfRangeException(nameof(measured), measured.Shape, null),
        };
    }

    /// <summary>Whether <paramref name="body"/> is made from a terrain's heights (its grid or its hull) and the
    /// terrain's <see cref="Terrain.HeightChanges"/> is no longer the one its shape was built at
    /// (<see cref="EntityBody.SourceVersion"/>): the shape is then rebuilt at the next update, as for a new
    /// scale.</summary>
    internal static bool IsStale(EntityBody body) =>
        body.Entity is Terrain { IsFreed: false } terrain && body.Shape is BodyShape.Polygons or BodyShape.Hull
                                                           && terrain.HeightChanges != body.SourceVersion;

    /// <summary>The current version of what <paramref name="body"/>'s shape is made from: for a body made from a
    /// terrain's heights (its grid or its hull), the terrain's <see cref="Terrain.HeightChanges"/>; 0 for every other
    /// body (a mesh body does not follow mesh edits until it is rebuilt for another reason).</summary>
    internal static int SourceVersionOf(EntityBody body) =>
        body.Entity is Terrain { IsFreed: false } terrain && body.Shape is BodyShape.Polygons or BodyShape.Hull
            ? terrain.HeightChanges
            : 0;

    /// <summary>The grid of <paramref name="terrain"/> as a Bepu <see cref="BepuMesh"/>: every cell, two triangles each,
    /// exactly those Bolt draws and Blitz collides with, taken chunk by chunk from <see cref="Terrain.BuildChunk"/>
    /// and placed in the shape's space (see <see cref="ToShape"/>) around <paramref name="centre"/>. Each index triple
    /// (i0, i1, i2), Blitz's front order, becomes the triangle (i0, i2, i1), solid on the side the terrain is drawn
    /// from (the top, in its own +Y); a triangle whose corners are not finite or that has no area is left out. Built
    /// on this thread.</summary>
    /// <exception cref="BodyRefusedException"><see cref="BodyRefusal.NoMesh"/>: no triangle is left.</exception>
    static Built TerrainGrid(Shapes shapes, BufferPool pool, Terrain terrain, Vector3 centre)
    {
        var m = terrain.WorldMatrix;
        var origin = Vector3.Transform(centre, m);
        var toShape = Quaternion.Conjugate(BodySync.RotationOf(m, terrain.GetScale(true)));
        var perSide = terrain.ChunksPerSide;
        var vertices = new Vertex3D[terrain.ChunkVertexCount];
        var indices = new uint[terrain.ChunkTriangleCount * 3];
        var placed = new Vector3[vertices.Length];
        var total = terrain.ChunkTriangleCount * perSide * perSide;
        pool.Take<Triangle>(total, out var buffer);
        var count = 0;
        for (var cz = 0; cz < perSide; cz++)
            for (var cx = 0; cx < perSide; cx++)
            {
                terrain.BuildChunk(cx, cz, vertices, indices);
                for (var i = 0; i < vertices.Length; i++) placed[i] = ToShape(vertices[i].Position, m, origin, toShape);
                for (var k = 0; k < indices.Length; k += 3)
                {
                    var (s0, s1, s2) = (placed[indices[k]], placed[indices[k + 1]], placed[indices[k + 2]]);
                    if (!Finite(s0) || !Finite(s1) || !Finite(s2)) continue;
                    if (!(Vector3.Cross(s1 - s0, s2 - s0).LengthSquared() > 0)) continue;
                    buffer[count++] = new Triangle(s0, s2, s1);   // Blitz's front, as in Polygons
                }
            }
        if (count == 0)
        {
            pool.Return(ref buffer);
            throw new BodyRefusedException(BodyRefusal.NoMesh);
        }
        if (count < total)
        {
            // some left out (a scale too small for their area): a buffer of the triangles kept
            pool.Take<Triangle>(count, out var kept);
            buffer.CopyTo(0, kept, 0, count);
            pool.Return(ref buffer);
            buffer = kept;
        }
        var mesh = new BepuMesh(buffer, Vector3.One, pool);   // no dispatcher: a threaded build is not repeatable
        return new Built(shapes.Add(mesh), default, centre, terrain.HeightChanges, count);
    }

    /// <summary>A hull (see <see cref="Hull(Shapes, BufferPool, Entity, List{Vector3}, Vector3, float, int)"/>) of the
    /// grid points (x, height, z) of <paramref name="terrain"/>, z then x from 0 to its size.</summary>
    /// <exception cref="BodyRefusedException"><see cref="BodyRefusal.FlatHull"/>: the heights are all equal.</exception>
    static Built TerrainHull(Shapes shapes, BufferPool pool, Terrain terrain, Vector3 centre, float mass)
    {
        var n = terrain.Size;
        var points = new List<Vector3>((n + 1) * (n + 1));
        for (var z = 0; z <= n; z++)
            for (var x = 0; x <= n; x++)
                points.Add(new Vector3(x, terrain.GetHeight(x, z), z));
        return Hull(shapes, pool, terrain, points, centre, mass, terrain.HeightChanges);
    }

    /// <summary>The most points a hull is built from (see <see cref="ReduceHullPoints"/>).</summary>
    internal const int MaxHullPoints = 64;

    /// <summary>At most <see cref="MaxHullPoints"/> of <paramref name="points"/> to build a hull from, the same every
    /// run. Exact duplicates are dropped (the first kept); if no more than <see cref="MaxHullPoints"/> remain they are
    /// returned in order. Otherwise the points are normalised to their box (centre <c>c</c>, half extents <c>h</c>, a
    /// zero component of <c>h</c> taken as 1) and, for each of <see cref="MaxHullPoints"/> directions spread evenly
    /// over the sphere (a Fibonacci lattice, golden angle apart), the point furthest along it is kept (the lowest index
    /// on a tie); the kept points are returned in direction order, each once. Each is a corner of the points' own hull,
    /// so the reduced hull lies inside it and touches it at every kept point.</summary>
    internal static Vector3[] ReduceHullPoints(ReadOnlySpan<Vector3> points)
    {
        var distinct = new List<Vector3>(points.Length);
        var seen = new HashSet<Vector3>(points.Length);
        foreach (var p in points)
            if (seen.Add(p)) distinct.Add(p);
        if (distinct.Count <= MaxHullPoints) return [.. distinct];
        var (min, max) = (distinct[0], distinct[0]);
        foreach (var p in distinct) (min, max) = (Vector3.Min(min, p), Vector3.Max(max, p));
        var c = (min + max) * 0.5f;
        var h = (max - min) * 0.5f;
        h = new Vector3(h.X == 0 ? 1 : h.X, h.Y == 0 ? 1 : h.Y, h.Z == 0 ? 1 : h.Z);
        var q = new Vector3[distinct.Count];
        for (var i = 0; i < q.Length; i++) q[i] = (distinct[i] - c) / h;

        var picked = new List<Vector3>(MaxHullPoints);
        var taken = new bool[q.Length];
        for (var k = 0; k < MaxHullPoints; k++)
        {
            var y = 1 - (2.0 * k + 1) / MaxHullPoints;
            var r = Math.Sqrt(1 - y * y);
            var phi = k * 2.399963229728653;   // the golden angle
            var d = new Vector3((float)(r * Math.Cos(phi)), (float)y, (float)(r * Math.Sin(phi)));
            var best = 0;
            var bestDot = Vector3.Dot(q[0], d);
            for (var i = 1; i < q.Length; i++)
            {
                var dot = Vector3.Dot(q[i], d);
                if (dot > bestDot) (best, bestDot) = (i, dot);
            }
            if (taken[best]) continue;
            taken[best] = true;
            picked.Add(distinct[best]);
        }
        return [.. picked];
    }

    /// <summary>A hull (see <see cref="Hull(Shapes, BufferPool, Entity, List{Vector3}, Vector3, float, int)"/>) of the
    /// vertices of every surface of <paramref name="model"/>, used by a triangle or not, those that are not finite
    /// left out.</summary>
    /// <exception cref="BodyRefusedException"><see cref="BodyRefusal.FlatHull"/>: fewer than 4 points, or no
    /// volume.</exception>
    static Built Hull(Shapes shapes, BufferPool pool, Model model, Vector3 boxCentre, float mass)
    {
        var points = new List<Vector3>();
        foreach (var surface in model.Mesh.Surfaces)
            foreach (var vertex in surface.Vertices)
                if (vertex.Coords.ToNumerics() is var v && Finite(v)) points.Add(v);
        return Hull(shapes, pool, model, points, boxCentre, mass, 0);
    }

    /// <summary>A Bepu <see cref="ConvexHull"/> of <paramref name="points"/> (in the entity's own space), reduced by
    /// <see cref="ReduceHullPoints"/> and placed in the shape's space (see <see cref="ToShape"/>) around
    /// <paramref name="boxCentre"/>; <paramref name="version"/> is passed on as <see cref="Built.Version"/>. Bepu
    /// centres the hull on its centre of mass, which becomes the body's centre (in entity space, where it stays when
    /// the entity is rescaled).</summary>
    /// <exception cref="BodyRefusedException"><see cref="BodyRefusal.FlatHull"/>: fewer than 4 points, no volume, any
    /// exception of Bepu's hull building, or a hull built with fewer than 4 faces or a face of fewer than 3 corners (a
    /// thin sliver).</exception>
    static Built Hull(Shapes shapes, BufferPool pool, Entity entity, List<Vector3> points, Vector3 boxCentre, float mass, int version)
    {
        var reduced = ReduceHullPoints(CollectionsMarshal.AsSpan(points));

        var m = entity.WorldMatrix;
        var origin = Vector3.Transform(boxCentre, m);
        var rotation = BodySync.RotationOf(m, entity.GetScale(true));
        var toShape = Quaternion.Conjugate(rotation);
        var placed = new List<Vector3>(reduced.Length);
        foreach (var v in reduced)
            if (ToShape(v, m, origin, toShape) is var s && Finite(s)) placed.Add(s);
        if (placed.Count < 4) throw new BodyRefusedException(BodyRefusal.FlatHull);

        // Bepu's hull building keeps temporary buffers taken from the pool it is given, even when it throws, so the
        // hull is built in a pool of its own, its four buffers are copied into the simulation's pool (from which
        // Shapes.RemoveAndDispose returns them), and the scratch pool is cleared whatever happens
        ConvexHull hull;
        Vector3 centreOfMass;
        var scratch = new BufferPool();
        try
        {
            ConvexHull built;
            try
            {
                built = new ConvexHull(CollectionsMarshal.AsSpan(placed), scratch, out centreOfMass);
            }
            catch (Exception)
            {
                // "is it degenerate?" (an ArgumentException): flat, in a line, or a single point; and anything else
                // Bepu throws on points it cannot hull (an IndexOutOfRangeException for coordinates near 3e38)
                throw new BodyRefusedException(BodyRefusal.FlatHull);
            }
            // Bepu may return, without throwing, a hull of a thin sliver whose face has only 2 corners; computing its
            // inertia then reads outside its points (an AccessViolation that cannot be caught)
            if (!Solid(built)) throw new BodyRefusedException(BodyRefusal.FlatHull);
            hull = built;
            hull.Points = CopyOf(built.Points, pool);
            hull.BoundingPlanes = CopyOf(built.BoundingPlanes, pool);
            hull.FaceVertexIndices = CopyOf(built.FaceVertexIndices, pool);
            hull.FaceToVertexIndicesStart = CopyOf(built.FaceToVertexIndicesStart, pool);
        }
        finally
        {
            scratch.Clear();
        }
        // the hull's centre of mass in the world, back in the entity's own space
        var world = origin + Vector3.Transform(centreOfMass, rotation);
        var centre = Matrix4x4.Invert(m, out var toEntity) ? Vector3.Transform(world, toEntity) : new Vector3(float.NaN);
        if (!Finite(centre))
        {
            hull.Dispose(pool);
            throw new BodyRefusedException(BodyRefusal.FlatHull);
        }
        var inertia = mass > 0 ? hull.ComputeInertia(mass) : default;
        return new Built(shapes.Add(hull), inertia, centre, version, placed.Count);
    }

    /// <summary>Whether <paramref name="hull"/> as Bepu built it has at least 4 faces and every face at least 3
    /// corners; one that has not has no volume Bepu can measure.</summary>
    static bool Solid(in ConvexHull hull)
    {
        var faces = hull.FaceToVertexIndicesStart.Length;
        if (faces < 4) return false;
        for (var i = 0; i < faces; i++)
        {
            var end = i + 1 < faces ? hull.FaceToVertexIndicesStart[i + 1] : hull.FaceVertexIndices.Length;
            if (end - hull.FaceToVertexIndicesStart[i] < 3) return false;
        }
        return true;
    }

    /// <summary>A copy of <paramref name="source"/> in a buffer of the same length taken from
    /// <paramref name="pool"/>.</summary>
    static Buffer<T> CopyOf<T>(in Buffer<T> source, BufferPool pool) where T : unmanaged
    {
        pool.Take<T>(source.Length, out var copy);
        source.CopyTo(0, copy, 0, source.Length);
        return copy;
    }

    static Built Convex<T>(Shapes shapes, T shape, float mass, Vector3 centre) where T : unmanaged, IConvexShape
    {
        var inertia = mass > 0 ? shape.ComputeInertia(mass) : default;
        return new Built(shapes.Add(shape), inertia, centre, 0, 0);
    }

    static Built Polygons(Shapes shapes, BufferPool pool, Model model, Vector3 centre)
    {
        var m = model.WorldMatrix;
        var origin = Vector3.Transform(centre, m);
        var toShape = Quaternion.Conjugate(BodySync.RotationOf(m, model.GetScale(true)));
        var kept = new List<Triangle>();
        foreach (var surface in model.Mesh.Surfaces)
        {
            var vertices = surface.Vertices;
            foreach (var t in surface.Triangles)
            {
                if (!surface.IsValidTriangle(t)) continue;
                var s0 = ToShape(vertices[t.V0].Coords.ToNumerics(), m, origin, toShape);
                var s1 = ToShape(vertices[t.V1].Coords.ToNumerics(), m, origin, toShape);
                var s2 = ToShape(vertices[t.V2].Coords.ToNumerics(), m, origin, toShape);
                if (!Finite(s0) || !Finite(s1) || !Finite(s2)) continue;
                if (!(Vector3.Cross(s1 - s0, s2 - s0).LengthSquared() > 0)) continue;
                // Blitz draws a triangle from the side where it is clockwise in its left-handed view; Bepu collides
                // with one seen clockwise in right-handed coordinates: the same side with the last two corners swapped
                kept.Add(new Triangle(s0, s2, s1));
            }
        }
        if (kept.Count == 0) throw new BodyRefusedException(BodyRefusal.NoMesh);
        pool.Take<Triangle>(kept.Count, out var buffer);
        for (var i = 0; i < kept.Count; i++) buffer[i] = kept[i];
        var mesh = new BepuMesh(buffer, Vector3.One, pool);   // no dispatcher: a threaded build is not repeatable
        return new Built(shapes.Add(mesh), default, centre, 0, kept.Count);
    }

    /// <summary>A vertex <paramref name="v"/> of the entity's own space in the space of a shape centred on
    /// <paramref name="origin"/> (the shape's centre placed by the world matrix <paramref name="m"/>): placed in the
    /// world by <paramref name="m"/>, taken relative to the centre, and turned back by the body's rotation
    /// (<paramref name="toShape"/>, the conjugate of <see cref="BodySync.RotationOf"/>). The body's pose then puts it
    /// exactly where the entity draws it, mirroring and shear included.</summary>
    static Vector3 ToShape(Vector3 v, in Matrix4x4 m, Vector3 origin, Quaternion toShape) =>
        Vector3.Transform(Vector3.Transform(v, m) - origin, toShape);

    static bool Finite(Vector3 v) => float.IsFinite(v.X) && float.IsFinite(v.Y) && float.IsFinite(v.Z);
}

using Bolt.Scene.Geom;

namespace Bolt.Scene;

/// <summary>
/// Blitz3D's primitive builders: <c>CreateCube</c>, <c>CreateSphere</c>, <c>CreateCylinder</c> and
/// <c>CreateCone</c>. A line-by-line port of blitz3d/meshutil.cpp (same loops, same order of vertices and
/// triangles, same single-precision expressions; the trig is geom.h's <c>cosf</c>/<c>sinf</c> through
/// <see cref="BMatrix"/>), so every vertex, normal, texture coordinate and triangle a program reads back matches
/// real Blitz3D.
/// </summary>
public sealed partial class World
{
    /// <summary>Largest segment count of a sphere, cylinder or cone.</summary>
    public const int MaxSegments = 100;

    /// <summary>Smallest segment count of a sphere.</summary>
    public const int MinSphereSegments = 2;

    /// <summary>Smallest segment count of a cylinder.</summary>
    public const int MinCylinderSegments = 3;

    /// <summary>Smallest segment count of a cone.</summary>
    public const int MinConeSegments = 3;

    /// <summary>Blitz3D's <c>CreateCube</c>: a cube of side 2 centred on the origin; one surface, 24 vertices (four
    /// per face, with the face's normal), 12 triangles.</summary>
    /// <exception cref="ObjectDisposedException"><paramref name="parent"/> has been freed.</exception>
    /// <exception cref="ArgumentException"><paramref name="parent"/> belongs to another world.</exception>
    public Model CreateCube(Entity? parent = null)
    {
        var model = CreateModel(parent);
        ReadOnlySpan<BVector> norms =
        [
            new(0, 0, -1), new(1, 0, 0), new(0, 0, 1),
            new(-1, 0, 0), new(0, 1, 0), new(0, -1, 0)
        ];
        ReadOnlySpan<BVector> texCoords = [new(0, 0, 1), new(1, 0, 1), new(1, 1, 1), new(0, 1, 1)];
        ReadOnlySpan<int> verts = [2, 3, 1, 0, 3, 7, 5, 1, 7, 6, 4, 5, 6, 2, 0, 4, 6, 7, 3, 2, 0, 1, 5, 4];
        var box = new BBox(new BVector(-1, -1, -1), new BVector(1, 1, 1));

        var s = model.CreateSurface();
        for (var k = 0; k < 24; k += 4)
        {
            var normal = norms[k / 4];
            for (var j = 0; j < 4; ++j)
            {
                var c = box.Corner(verts[k + j]);
                var i = s.AddVertex(c.X, c.Y, c.Z, texCoords[j].X, texCoords[j].Y);
                s.SetNormal(i, normal.X, normal.Y, normal.Z);
            }
            s.AddTriangle(k, k + 1, k + 2);
            s.AddTriangle(k, k + 2, k + 3);
        }
        model.Mesh.MadeAsCube = true;   // after its own vertices and triangles, which clear it
        return model;
    }

    /// <summary>Blitz3D's <c>CreateSphere</c>: radius 1, <paramref name="segments"/> latitude bands and twice as
    /// many longitude segments; one surface. Segments are clamped to 2..100 (Blitz3D's debug mode raises "Illegal
    /// number of segments" outside that range).</summary>
    /// <exception cref="ObjectDisposedException"><paramref name="parent"/> has been freed.</exception>
    /// <exception cref="ArgumentException"><paramref name="parent"/> belongs to another world.</exception>
    public Model CreateSphere(int segments = 8, Entity? parent = null)
    {
        var segs = Math.Clamp(segments, MinSphereSegments, MaxSegments);
        var model = CreateModel(parent);
        model.MadeAsSphere = true;
        int hSegs = segs * 2, vSegs = segs;
        var s = model.CreateSurface();

        int k;
        for (k = 0; k < hSegs; ++k) AddNormalled(s, new BVector(0, 1, 0), (k + .5f) / hSegs, 0);
        for (k = 1; k < vSegs; ++k)
        {
            var pitch = k * BGeom.Pi / vSegs - BGeom.HalfPi;
            for (var j = 0; j <= hSegs; ++j)
            {
                var yaw = (j % hSegs) * BGeom.TwoPi / hSegs;
                AddNormalled(s, BMatrix.Rotation(pitch, yaw, 0).K, (float)j / (float)hSegs, (float)k / (float)vSegs);
            }
        }
        for (k = 0; k < hSegs; ++k) AddNormalled(s, new BVector(0, -1, 0), (k + .5f) / hSegs, 1);

        for (k = 0; k < hSegs; ++k)
        {
            var v0 = k;
            var v1 = v0 + hSegs + 1;
            s.AddTriangle(v0, v1, v1 - 1);
        }
        for (k = 1; k < vSegs - 1; ++k)
        {
            for (var j = 0; j < hSegs; ++j)
            {
                var v0 = k * (hSegs + 1) + j - 1;
                var v1 = v0 + 1;
                var v2 = v1 + hSegs + 1;
                s.AddTriangle(v0, v1, v2);
                v1 = v2;
                v2 = v1 - 1;
                s.AddTriangle(v0, v1, v2);
            }
        }
        for (k = 0; k < hSegs; ++k)
        {
            var v0 = (hSegs + 1) * (vSegs - 1) + k - 1;
            var v1 = v0 + 1;
            var v2 = v1 + hSegs;
            s.AddTriangle(v0, v1, v2);
        }
        return model;
    }

    /// <summary>Blitz3D's <c>CreateCylinder</c>: radius 1, height 2 (y = -1..1). Surface 0 is the side; when
    /// <paramref name="solid"/> a second surface holds the two caps. Segments are clamped to 3..100 (Blitz3D's debug
    /// mode raises "Illegal number of segments" outside that range).</summary>
    /// <exception cref="ObjectDisposedException"><paramref name="parent"/> has been freed.</exception>
    /// <exception cref="ArgumentException"><paramref name="parent"/> belongs to another world.</exception>
    public Model CreateCylinder(int segments = 8, bool solid = true, Entity? parent = null)
    {
        var segs = Math.Clamp(segments, MinCylinderSegments, MaxSegments);
        var model = CreateModel(parent);
        var s = model.CreateSurface();

        int k;
        for (k = 0; k <= segs; ++k)
        {
            var yaw = (k % segs) * BGeom.TwoPi / segs;
            var c = BMatrix.Rotation(0, yaw, 0).K;
            c.Y = 1;
            var u = (float)k / segs;
            var i = s.AddVertex(c.X, c.Y, c.Z, u, 0);
            s.SetNormal(i, c.X, 0, c.Z);
            c.Y = -1;
            i = s.AddVertex(c.X, c.Y, c.Z, u, 1);
            s.SetNormal(i, c.X, 0, c.Z);
        }
        for (k = 0; k < segs; ++k)
        {
            var v0 = k * 2;
            var v1 = v0 + 2;
            var v2 = v1 + 1;
            s.AddTriangle(v0, v1, v2);
            v1 = v2;
            v2 = v1 - 2;
            s.AddTriangle(v0, v1, v2);
        }
        if (!solid) return model;

        s = model.CreateSurface();
        for (k = 0; k < segs; ++k)
        {
            var yaw = k * BGeom.TwoPi / segs;
            var c = BMatrix.Rotation(0, yaw, 0).K;
            c.Y = 1;
            var u = c.X * .5f + .5f;
            var v = c.Z * .5f + .5f;
            var i = s.AddVertex(c.X, c.Y, c.Z, u, v);
            s.SetNormal(i, 0, 1, 0);
            c.Y = -1;
            i = s.AddVertex(c.X, c.Y, c.Z, u, v);
            s.SetNormal(i, 0, -1, 0);
        }
        for (k = 2; k < segs; ++k)
        {
            s.AddTriangle(0, k * 2, (k - 1) * 2);
            s.AddTriangle(1, (k - 1) * 2 + 1, k * 2 + 1);
        }
        return model;
    }

    /// <summary>Blitz3D's <c>CreateCone</c>: base radius 1 at y = -1, apex at y = 1. Surface 0 is the side (the
    /// apex is repeated once per segment); when <paramref name="solid"/> a second surface holds the base. Segments
    /// are clamped to 3..100 (Blitz3D's debug mode raises "Illegal number of segments" outside that range).</summary>
    /// <exception cref="ObjectDisposedException"><paramref name="parent"/> has been freed.</exception>
    /// <exception cref="ArgumentException"><paramref name="parent"/> belongs to another world.</exception>
    public Model CreateCone(int segments = 8, bool solid = true, Entity? parent = null)
    {
        var segs = Math.Clamp(segments, MinConeSegments, MaxSegments);
        var model = CreateModel(parent);
        var s = model.CreateSurface();

        int k;
        for (k = 0; k < segs; ++k) AddNormalled(s, new BVector(0, 1, 0), (k + .5f) / segs, 0);
        for (k = 0; k <= segs; ++k)
        {
            var yaw = (k % segs) * BGeom.TwoPi / segs;
            var c = BMatrix.FromYaw(yaw).K;
            c.Y = -1;
            var i = s.AddVertex(c.X, c.Y, c.Z, (float)k / segs, 1);
            s.SetNormal(i, c.X, 0, c.Z);
        }
        for (k = 0; k < segs; ++k) s.AddTriangle(k, k + segs + 1, k + segs);
        if (!solid) return model;

        s = model.CreateSurface();
        for (k = 0; k < segs; ++k)
        {
            var yaw = k * BGeom.TwoPi / segs;
            var c = BMatrix.FromYaw(yaw).K;
            c.Y = -1;
            var i = s.AddVertex(c.X, c.Y, c.Z, c.X * .5f + .5f, c.Z * .5f + .5f);
            s.SetNormal(i, c.X, 0, c.Z);
        }
        for (k = 2; k < segs; ++k) s.AddTriangle(0, k - 1, k);
        return model;
    }

    /// <summary>A vertex whose normal equals its position (the sphere's and the pole vertices).</summary>
    static void AddNormalled(Surface s, BVector p, float u, float v)
    {
        var i = s.AddVertex(p.X, p.Y, p.Z, u, v);
        s.SetNormal(i, p.X, p.Y, p.Z);
    }
}

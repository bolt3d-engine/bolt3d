using System.Numerics;
using Bolt.Scene.Collision;
using Bolt.Scene.Geom;

namespace Bolt.Scene;

/// <summary>
/// A square grid of heights (Blitz3D's terrain: blitz3d/terrain.cpp, terrainrep.cpp, and the terrain commands of
/// bbruntime/bbblitz3d.cpp). In its own space it spans x and z from 0 to <see cref="Size"/>, heights 0 to 1; move,
/// scale and turn it as any entity. Heights are kept as Blitz3D keeps them, one byte per grid point, and grid indices
/// wrap: the points at <see cref="Size"/> are those at 0.
/// </summary>
/// <remarks>
/// <para>Collisions and picks test the terrain's own triangles as Blitz3D does (the triangle tree of terrainrep.cpp),
/// each cell cut along the diagonal from (x,z) to (x+1,z+1) when x+z is even and from (x+1,z) to (x,z+1) when it is
/// odd.</para>
/// <para>Copying a terrain gives no terrain: Blitz3D's terrain does not override <c>clone()</c>, so a copy is a
/// plain object with the transform (EntityClass "Pivot" on Blitz3D 1.98). Here it is a model with no surfaces.</para>
/// </remarks>
public sealed class Terrain : Model
{
    /// <summary>The largest <see cref="Size"/>: terrainrep.cpp counts the triangles of the tree (size * size * 2) in
    /// an int, which a size of 32768 overflows.</summary>
    public const int MaxSize = 1 << 14;

    // terrainrep.cpp Cell (one byte a grid point) and Error (per triangle of the tree: the largest error of its
    // subtree and the highest point of it, both in 1/255 units)
    byte[]? _cells;
    TerrainError[]? _errors;
    readonly int _cellSize, _cellShift, _cellMask, _endTriId;
    bool _errorsValid;

    internal Terrain(World world, int sizeShift) : base(world)
    {
        _cellShift = sizeShift;
        _cellSize = 1 << sizeShift;
        _cellMask = (1 << sizeShift) - 1;
        _endTriId = (1 << sizeShift) * (1 << sizeShift) * 2;
        _cells = new byte[_cellSize * _cellSize];
        _errors = new TerrainError[_endTriId];
        SetDetail(2000, false);
        _errorsValid = true;
    }

    /// <summary>Whether <paramref name="size"/> is a terrain size (bbCreateTerrain, bbLoadTerrain): a power of two
    /// from 1 to <see cref="MaxSize"/>.</summary>
    public static bool IsValidSize(int size) => size >= 1 && size <= MaxSize && (size & (size - 1)) == 0;

    /// <summary>The number of grid squares along each side (Blitz3D's <c>TerrainSize</c>).</summary>
    public int Size
    {
        get { ThrowIfFreed(); return _cellSize; }
    }

    /// <summary>The level of detail Blitz3D's renderer aims for (<c>TerrainDetail</c>), 2000 by default. Stored only:
    /// terrain is drawn at full detail here.</summary>
    public int Detail
    {
        get { ThrowIfFreed(); return field; }
        private set;
    }

    /// <summary>Whether Blitz3D's renderer morphs vertices between levels of detail (<c>TerrainDetail</c>'s third
    /// argument), false by default. Stored only.</summary>
    public bool DetailMorph
    {
        get { ThrowIfFreed(); return field; }
        private set;
    }

    /// <summary>Blitz3D's <c>TerrainDetail</c> (terrainrep.cpp <c>setDetail</c>): stores both values.</summary>
    public void SetDetail(int detail, bool morph)
    {
        ThrowIfFreed();
        DetailMorph = morph;
        if (detail == Detail) return;
        Detail = detail;
    }

    /// <summary>Whether the terrain is lit with normals worked out from its heights (Blitz3D's
    /// <c>TerrainShading</c>); false by default, when every normal points up.</summary>
    public bool Shading
    {
        get { ThrowIfFreed(); return field; }
        set { ThrowIfFreed(); field = value; }
    }

    // ------------------------------------------------------------------ heights

    /// <summary>The height at grid point <paramref name="x"/>, <paramref name="z"/>, 0 to 1 (Blitz3D's
    /// <c>TerrainHeight</c>): points at <see cref="Size"/> are those at 0; outside 0..<see cref="Size"/> it is 0.</summary>
    public float GetHeight(int x, int z)
    {
        ThrowIfFreed();
        return x >= 0 && z >= 0 && x <= _cellSize && z <= _cellSize ? CellHeight(x, z) : 0;
    }

    /// <summary>
    /// Sets the height at grid point <paramref name="x"/>, <paramref name="z"/> (Blitz3D's <c>ModifyTerrain</c>);
    /// nothing outside 0..<see cref="Size"/>, and a point at <see cref="Size"/> sets the one at 0. Stored as Blitz3D
    /// stores it, one byte: <paramref name="height"/> times 255 truncated, keeping the low 8 bits, so 0.5 reads back
    /// as 0.498039, 2 as 0.996078, -0.5 as 0.505882, and NaN or a value beyond the int range as 0.
    /// </summary>
    /// <param name="realtime">Whether the collision tree is brought up to date at once along the changed point
    /// (Blitz3D's realtime flag), or rebuilt whole when next needed.</param>
    public void SetHeight(int x, int z, float height, bool realtime = false)
    {
        ThrowIfFreed();
        if (x >= 0 && z >= 0 && x <= _cellSize && z <= _cellSize) SetCellHeight(x, z, height, realtime);
    }

    /// <summary>terrainrep.cpp <c>getHeight</c>: wrapping indices.</summary>
    float CellHeight(int x, int z) => _cells![((z & _cellMask) << _cellShift) | (x & _cellMask)] / 255.0f;

    /// <summary>terrainrep.cpp <c>setHeight</c>.</summary>
    void SetCellHeight(int x, int z, float h, bool realtime)
    {
        // h*255.0f is exact in the x87's 53-bit precision (as in double); the conversion to unsigned char is _ftol
        // (truncation, 0x80000000 when out of range) keeping the low byte, as real Blitz3D prints.
        _cells![((z & _cellMask) << _cellShift) | (x & _cellMask)] = (byte)Ftol((double)h * 255.0);
        if (!_errorsValid) return;
        if (realtime)
        {
            Vert v0 = new(this, 0, 0), v1 = new(this, _cellSize, 0), v2 = new(this, _cellSize, _cellSize), v3 = new(this, 0, _cellSize);
            CalcError(2, x, z, v1, v2, v0);
            CalcError(3, x, z, v3, v0, v2);
            return;
        }
        _errorsValid = false;
    }

    /// <summary>MSVC's float-to-int conversion on the x87 (<c>_ftol</c>): truncation, 0x80000000 for NaN and for
    /// values outside the int range.</summary>
    static int Ftol(double d) => d > -2147483649.0 && d < 2147483648.0 ? (int)d : int.MinValue;

    // ------------------------------------------------------------------ TerrainX/Y/Z (bbblitz3d.cpp)

    /// <summary>
    /// The point of the terrain's surface above or below a world point (Blitz3D's <c>TerrainX/Y/Z</c>,
    /// bbblitz3d.cpp <c>terrainVector</c>): the world point is taken into the terrain's space, given the height there
    /// (bilinear between the four grid points around it, 0 for points outside the grid), and taken back to world
    /// space.
    /// </summary>
    public Vector3 TerrainPoint(Vector3 world)
    {
        ThrowIfFreed();
        var tform = WorldTform;
        var v = tform.Inverse() * BVector.FromNumerics(world);
        return (tform * new BVector(v.X, InterpolatedHeight(v.X, v.Z), v.Z)).ToNumerics();
    }

    /// <summary>The x of <see cref="TerrainPoint"/> (Blitz3D's <c>TerrainX</c>).</summary>
    public float TerrainX(float x, float y, float z) => TerrainPoint(new Vector3(x, y, z)).X;

    /// <summary>The y of <see cref="TerrainPoint"/> (Blitz3D's <c>TerrainY</c>).</summary>
    public float TerrainY(float x, float y, float z) => TerrainPoint(new Vector3(x, y, z)).Y;

    /// <summary>The z of <see cref="TerrainPoint"/> (Blitz3D's <c>TerrainZ</c>).</summary>
    public float TerrainZ(float x, float y, float z) => TerrainPoint(new Vector3(x, y, z)).Z;

    /// <summary>bbblitz3d.cpp <c>terrainHeight</c>, through the bounds-checked <see cref="GetHeight"/>.</summary>
    float InterpolatedHeight(float x, float z)
    {
        var ix = Ftol(Math.Floor(x));
        var iz = Ftol(Math.Floor(z));
        // x - ix: the x87 loads the int exactly (fild), so the difference is taken before rounding to float
        float tx = (float)(x - (double)ix), tz = (float)(z - (double)iz);
        var h0 = GetHeight(ix, iz);
        var h1 = GetHeight(ix + 1, iz);
        var h2 = GetHeight(ix, iz + 1);
        var h3 = GetHeight(ix + 1, iz + 1);
        float ha = (h1 - h0) * tx + h0, hb = (h3 - h2) * tx + h2;
        var h = (hb - ha) * tz + ha;
        return h;
    }

    // ------------------------------------------------------------------ copy

    /// <summary>Object::clone (terrain.h does not override it): no heights, no terrain.</summary>
    private protected override Entity Clone() => new TerrainCopy(this);

    private protected override void OnFreed()
    {
        _cells = null;
        _errors = null;
        base.OnFreed();
    }

    // ------------------------------------------------------------------ the triangle tree (terrainrep.cpp)

    /// <summary>terrainrep.cpp <c>Error</c>.</summary>
    struct TerrainError
    {
        public byte Error, Bound;
    }

    /// <summary>terrainrep.cpp <c>Vert</c>: a grid point and its position in terrain space (wrapping height).</summary>
    readonly struct Vert
    {
        public readonly int X, Z;
        public readonly BVector V;

        public Vert(Terrain t, int x, int z)
        {
            X = x;
            Z = z;
            V = new BVector(x, t.CellHeight(x, z), z);
        }
    }

    /// <summary>terrainrep.cpp <c>calcErr(id, v0, v1, v2)</c>: the error and bound of a whole subtree.</summary>
    TerrainError CalcError(int id, in Vert v0, in Vert v1, in Vert v2)
    {
        TerrainError et;
        var y = v0.V.Y;
        if (v1.V.Y > y) y = v1.V.Y;
        if (v2.V.Y > y) y = v2.V.Y;
        et.Error = 0;
        et.Bound = Bound(y);
        if (id >= _endTriId) return et;

        var tv = new Vert(this, (v1.X + v2.X) / 2, (v1.Z + v2.Z) / 2);
        et.Error = ErrorAt(tv, v1, v2);

        var el = CalcError(id * 2, tv, v2, v0);
        var er = CalcError(id * 2 + 1, tv, v0, v1);
        Merge(ref et, el, er);
        return _errors![id] = et;
    }

    /// <summary>terrainrep.cpp <c>calcErr(id, x, z, v0, v1, v2)</c>: the same along the subtrees holding grid point
    /// x,z (the others keep their stored values).</summary>
    TerrainError CalcError(int id, int x, int z, in Vert v0, in Vert v1, in Vert v2)
    {
        TerrainError et;
        var y = v0.V.Y;
        if (v1.V.Y > y) y = v1.V.Y;
        if (v2.V.Y > y) y = v2.V.Y;
        et.Error = 0;
        et.Bound = Bound(y);
        if (id >= _endTriId) return et;

        // is x/z inside this triangle?
        int dx, dz;
        dx = -(v1.Z - v0.Z); dz = v1.X - v0.X;
        if ((x - v0.X) * dx + (z - v0.Z) * dz < 0) return _errors![id];
        dx = -(v2.Z - v1.Z); dz = v2.X - v1.X;
        if ((x - v1.X) * dx + (z - v1.Z) * dz < 0) return _errors![id];
        dx = -(v0.Z - v2.Z); dz = v0.X - v2.X;
        if ((x - v2.X) * dx + (z - v2.Z) * dz < 0) return _errors![id];

        var tv = new Vert(this, (v1.X + v2.X) / 2, (v1.Z + v2.Z) / 2);
        et.Error = ErrorAt(tv, v1, v2);

        var el = CalcError(id * 2, x, z, tv, v2, v0);
        var er = CalcError(id * 2 + 1, x, z, tv, v0, v1);
        Merge(ref et, el, er);
        return _errors![id] = et;
    }

    /// <summary><c>y>=1 ? 255 : ceil(y*255.0f)</c> (the product exact, as on the x87).</summary>
    static byte Bound(float y) => y >= 1 ? (byte)255 : (byte)Math.Ceiling((double)y * 255.0);

    /// <summary><c>e=fabs(tv.v.y-(v1.v.y+v2.v.y)/2); e>=1 ? 255 : ceil( (e-EPSILON)*255.0f )</c>, in the x87's
    /// 53-bit precision.</summary>
    static byte ErrorAt(in Vert tv, in Vert v1, in Vert v2)
    {
        var e = Math.Abs(tv.V.Y - ((double)v1.V.Y + v2.V.Y) / 2);
        return e >= 1 ? (byte)255 : (byte)Math.Ceiling((e - BGeom.Epsilon) * 255.0);
    }

    static void Merge(ref TerrainError et, TerrainError el, TerrainError er)
    {
        if (el.Error > et.Error) et.Error = el.Error;
        if (er.Error > et.Error) et.Error = er.Error;
        if (el.Bound > et.Bound) et.Bound = el.Bound;
        if (er.Bound > et.Bound) et.Bound = er.Bound;
    }

    /// <summary>terrainrep.cpp <c>validateErrs</c>.</summary>
    void ValidateErrors()
    {
        if (_errorsValid) return;
        Vert v0 = new(this, 0, 0), v1 = new(this, _cellSize, 0), v2 = new(this, _cellSize, _cellSize), v3 = new(this, 0, _cellSize);
        CalcError(2, v1, v2, v0);
        CalcError(3, v3, v0, v2);
        _errorsValid = true;
    }

    // ------------------------------------------------------------------ collisions and picks (terrainrep.cpp collide)

    /// <summary>The sweep of a sphere against one triangle, collision.cpp <c>Collision::triangleCollide</c>. A seam:
    /// the face-only placeholder until the collision port is wired in.</summary>
    internal static ITriangleSweep TriangleSweep { get; set; } = FaceOnlyTriangleSweep.Instance;

    /// <summary>terrain.cpp <c>collide</c>: the swept sphere against the terrain's triangles.</summary>
    private protected override bool HitTest(in HitQuery query, ref HitResult result) =>
        HitTest(query, ref result, TriangleSweep);

    /// <summary>terrainrep.cpp <c>collide(line, radius, curr_coll, tform)</c> with <paramref name="sweep"/> as the
    /// triangle test: down the triangle tree, skipping subtrees whose box (from 0 to their highest point) the ray or
    /// the swept sphere's box misses, to the triangles of the tree that are flat (error 0) or single cells, each
    /// handed to <paramref name="sweep"/> in world space (placed by the query's transform).</summary>
    internal bool HitTest(in HitQuery query, ref HitResult result, ITriangleSweep sweep)
    {
        ThrowIfFreed();
        ValidateErrors();
        var line = query.Line;
        var radius = query.Radius;
        var tform = query.Transform;

        Vert v0 = new(this, 0, 0), v1 = new(this, _cellSize, 0), v2 = new(this, _cellSize, _cellSize), v3 = new(this, 0, _cellSize);

        if (radius == 0)
        {
            var l = Transform(tform.Inverse(), line);
            return
                CollideRay(line, ref result, tform, 2, v1, v2, v0, l, sweep) |
                CollideRay(line, ref result, tform, 3, v3, v0, v2, l, sweep);
        }

        // create local box
        var b = new BBox(line.O);
        b.Update(line.O + line.D);
        b.A.X -= radius; b.A.Y -= radius; b.A.Z -= radius; b.B.X += radius; b.B.Y += radius; b.B.Z += radius;
        var box = tform.Inverse() * b;

        return
            CollideSphere(line, radius, ref result, tform, 2, v1, v2, v0, box, sweep) |
            CollideSphere(line, radius, ref result, tform, 3, v3, v0, v2, box, sweep);
    }

    bool CollideRay(in BLine line, ref HitResult result, in BTransform tform, int id, in Vert v0, in Vert v1, in Vert v2,
        in BLine l, ITriangleSweep sweep)
    {
        var b = new BBox(v0.V);
        b.Update(v1.V);
        b.Update(v2.V);

        if (id >= _endTriId || _errors![id].Error == 0)
            return Clip(l, b) && sweep.TriangleCollide(line, 0, tform * v0.V, tform * v2.V, tform * v1.V, ref result);

        b.A.Y = 0;
        b.B.Y = _errors[id].Bound / 255.0f;
        if (!Clip(l, b)) return false;

        var tv = new Vert(this, (v1.X + v2.X) / 2, (v1.Z + v2.Z) / 2);
        return
            CollideRay(line, ref result, tform, id * 2, tv, v2, v0, l, sweep) |
            CollideRay(line, ref result, tform, id * 2 + 1, tv, v0, v1, l, sweep);
    }

    bool CollideSphere(in BLine line, float radius, ref HitResult result, in BTransform tform, int id, in Vert v0,
        in Vert v1, in Vert v2, in BBox box, ITriangleSweep sweep)
    {
        var b = new BBox(v0.V);
        b.Update(v1.V);
        b.Update(v2.V);

        // (terrainrep.cpp logs "OUCH!" here for a triangle with two equal corners; nothing else happens)
        if (id >= _endTriId || _errors![id].Error == 0)
            return b.Overlaps(box) && sweep.TriangleCollide(line, radius, tform * v0.V, tform * v2.V, tform * v1.V, ref result);

        b.A.Y = 0;
        b.B.Y = _errors[id].Bound / 255.0f;
        if (!b.Overlaps(box)) return false;

        var tv = new Vert(this, (v1.X + v2.X) / 2, (v1.Z + v2.Z) / 2);
        return
            CollideSphere(line, radius, ref result, tform, id * 2, tv, v2, v0, box, sweep) |
            CollideSphere(line, radius, ref result, tform, id * 2 + 1, tv, v0, v1, box, sweep);
    }

    /// <summary>geom.h <c>Transform * Line</c>.</summary>
    static BLine Transform(in BTransform t, in BLine q)
    {
        var o = t * q.O;
        return new BLine(o, t * (q.O + q.D) - o);
    }

    static readonly BVector[] ClipNormals =
    [
        new(1, 0, 0), new(0, 0, 1), new(0, -1, 0), new(-1, 0, 0), new(0, 0, -1), new(0, 1, 0),
    ];

    /// <summary>terrainrep.cpp <c>clip</c>: whether the segment <paramref name="l"/> passes through the box.</summary>
    static bool Clip(in BLine l, in BBox box)
    {
        BVector v0 = l.O, v1 = l.O + l.D;
        for (var k = 0; k < 6; ++k)
        {
            var t = box.Corner(k);
            var n = ClipNormals[k];
            float d0 = n.Dot(v0 - t), d1 = n.Dot(v1 - t);
            if (d0 < 0)
            {
                if (d1 < 0) return false;
                v0 += (v1 - v0) * (d0 / (d0 - d1));
            }
            else if (d1 < 0)
            {
                v1 += (v0 - v1) * (d1 / (d1 - d0));
            }
        }
        return true;
    }
}

/// <summary>What copying a <see cref="Terrain"/> gives (Blitz3D: a plain object, EntityClass "Pivot"): the entity
/// state and brush, no surfaces, no heights; it draws nothing and nothing hits it. Its copies are the same kind.</summary>
internal sealed class TerrainCopy : Model
{
    internal TerrainCopy(Model source) : base(source)
    {
    }

    private protected override Entity Clone() => new TerrainCopy(this);
}

/// <summary>The sweep of a sphere along a line against one triangle (collision.cpp
/// <c>Collision::triangleCollide(line, radius, v0, v1, v2)</c>, the triangle in world space, its front face wound
/// v0, v1, v2 clockwise seen from the front as Blitz3D winds it): replaces <paramref name="result"/> and returns true
/// only for a nearer hit.</summary>
internal interface ITriangleSweep
{
    bool TriangleCollide(in BLine line, float radius, BVector v0, BVector v1, BVector v2, ref HitResult result);
}

/// <summary>
/// The placeholder <see cref="ITriangleSweep"/> until the collision port is wired in: collision.cpp's
/// <c>triangleCollide</c> without its edge tests (exact for a ray, radius 0, and for a sphere meeting the inside of a
/// face), with <c>Collision::update</c>.
/// </summary>
internal sealed class FaceOnlyTriangleSweep : ITriangleSweep
{
    public static readonly FaceOnlyTriangleSweep Instance = new();

    const float CollisionEpsilon = .001f;

    public bool TriangleCollide(in BLine line, float radius, BVector v0, BVector v1, BVector v2, ref HitResult result)
    {
        // triangle plane
        var p = new BPlane(v0, v1, v2);
        if (p.N.Dot(line.D) >= 0) return false;

        // move plane out
        p = new BPlane(p.N, p.D - radius);
        var t = p.TIntersect(line);
        if (t > result.Time) return false;

        // edge planes
        BPlane p0 = new(v0 + p.N, v1, v0), p1 = new(v1 + p.N, v2, v1), p2 = new(v2 + p.N, v0, v2);

        // intersects triangle?
        var i = line * t;
        if (p0.Distance(i) >= 0 && p1.Distance(i) >= 0 && p2.Distance(i) >= 0)
            return Update(line, t, p.N, ref result);

        // (the edge tests of a sphere, radius > 0, come with the collision port)
        return false;
    }

    /// <summary>collision.cpp <c>Collision::update</c>.</summary>
    static bool Update(in BLine line, float t, BVector n, ref HitResult result)
    {
        if (t > result.Time) return false;
        var at = line * t;
        var p = new BPlane(n, -n.Dot(at));   // Plane( line*t,n )
        if (p.N.Dot(line.D) >= 0) return false;
        if (p.Distance(line.O) < -CollisionEpsilon) return false;
        result.Time = t;
        result.Normal = n;
        return true;
    }
}

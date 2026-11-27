using System.Numerics;
using Bolt.Scene.Collision;
using Bolt.Scene.Geom;

namespace Bolt.Scene;

/// <summary>
/// An infinite, one-sided plane (blitz3d/planemodel.cpp): the plane y = 0 in the entity's own space, facing +y, so
/// moving, turning or scaling the entity slides, turns or stretches it and its texture (texture coordinates are the
/// local x and z). Nothing is drawn while the eye is on or below it in its own space; turned over (rolled 180) it is
/// seen from below. Colour, alpha, blend, effects, textures and auto fade are the model's (the entity brush). Made by
/// <see cref="World.CreatePlane"/>.
/// </summary>
/// <remarks>
/// <para>Drawn as one polygon per camera: the part of the plane inside the camera's view volume, up to its far range
/// (Blitz3D draws a grid of <see cref="Divisions"/> squared cells over the same area, for per-vertex fog and lighting;
/// here fog is per pixel, and lighting is per vertex at the polygon's few corners, so lights near the plane do not
/// light it as Blitz3D's grid does).</para>
/// <para>Collisions and picks against it are exact (planemodel.cpp <c>collide</c>: an infinite plane). The surface
/// list stays empty: the plane is not a mesh a program can edit.</para>
/// </remarks>
public sealed class Plane : Model
{
    Mesh? _mesh;   // the polygon, rewritten for each camera at draw time
    readonly int _divisions;

    /// <summary>planemodel.cpp <c>PlaneModel(sub_divs)</c>; <paramref name="divisions"/> already checked.</summary>
    internal Plane(World world, int divisions) : base(world) => _divisions = divisions;

    /// <summary>planemodel.cpp copy constructor: the same divisions (the brush as any model).</summary>
    Plane(Plane source) : base(source) => _divisions = source._divisions;

    private protected override Entity Clone() => new Plane(this);

    /// <inheritdoc/>
    public override Plane Copy(Entity? parent = null) => (Plane)base.Copy(parent);

    /// <summary>Not a mesh model (planemodel.cpp has no <c>getMeshModel</c>): in view by its position.</summary>
    internal override bool IsMeshModel => false;

    /// <summary>Blitz3D's <c>CreatePlane</c> segments, 1..20: kept, with no effect on the picture (one polygon is
    /// drawn whatever it is).</summary>
    public int Divisions
    {
        get { ThrowIfFreed(); return _divisions; }
    }

    /// <summary>Releases the brush (as a model), then the polygon's engine mesh.</summary>
    private protected override void OnFreed()
    {
        Cleanup.All(() => base.OnFreed(), ReleaseMesh);
    }

    /// <summary>Frees the polygon's engine mesh (made again when next drawn).</summary>
    private protected override void ReleaseGraphics() => ReleaseMesh();

    void ReleaseMesh()
    {
        var mesh = _mesh;
        _mesh = null;
        mesh?.Dispose();
    }

    /// <summary>The engine mesh holding <paramref name="view"/>, made or rewritten (needs the graphics device).</summary>
    internal Mesh MeshOf(PlaneView view)
    {
        if (_mesh is { IsDisposed: false })
            _mesh.Update(view.Vertices, view.Indices);
        else
            _mesh = Bolt.Mesh.Create(view.Vertices, view.Indices, dynamic: true);
        return _mesh;
    }

    /// <summary>Whether the polygon's engine mesh exists (for tests).</summary>
    internal bool HasMesh => _mesh is { IsDisposed: false };

    // ------------------------------------------------------------------ draw (planemodel.cpp render)

    /// <summary>
    /// planemodel.cpp <c>render</c> for one camera (after model.cpp <c>doAutoFade</c>): the camera's view volume taken
    /// into the plane's own space with the inverse render transform; nothing when the eye there is on or below
    /// y = 0 (also in a reflected pass, whose eye is the reflected camera's); otherwise one item, queued by the
    /// entity brush's blend, drawing the polygon where the volume (its four sides and its far plane) cuts y = 0,
    /// through the render transform.
    /// </summary>
    private protected override void CollectDrawItems(RenderCollector collector)
    {
        var t = collector.RenderTform(this);
        if (!AutoFadeAlpha(collector.Eye, t.V, out var alpha)) return;

        var f = new BFrustum(collector.WorldFrustum, t.Inverse());
        var eye = f.GetVertex(BFrustum.VertEye);
        if (!(eye.Y > 0)) return;   // planemodel.cpp: if( eye.y<=0 ) return; (and a NaN eye draws nothing)

        Span<BVector> polygon = stackalloc BVector[MaxCorners];
        var count = Polygon(f, polygon);
        if (count < 3) return;
        // planemodel.cpp's corners run top left, top right, bottom right, bottom left of the view: clockwise on
        // screen in every pass. In the plane's space that is a negative area over (x, z) unless the camera-to-plane
        // transform changes handedness (a mirrored plane, a reflected camera). Clockwise is front-facing in a
        // camera's own pass; a mirror's reflected pass flips culling (Camera.Mirrored, world.cpp setFlippedTris), so
        // there the plane is back-facing and only a two-sided one shows, as on Blitz3D 1.98 (MirrorSmokeTests).
        var area = SignedArea(polygon[..count]);
        var mirrored = t.M.Determinant() < 0 != collector.CameraTform.M.Determinant() < 0;
        if (mirrored ? area < 0 : area > 0) polygon[..count].Reverse();

        var combined = collector.Combined;
        PlaneDrawSource.Combine(this, alpha, combined);
        var (shiftU, shiftV) = TextureShift(eye, combined);
        collector.Add(PlaneDrawSource.Instance, PlaneView.Create(polygon[..count], shiftU, shiftV), combined.Blend, alpha,
            t.ToNumerics());
    }

    /// <summary>A square on y = 0 around the view volume, cut by four sides and the far plane, has at most 9 corners.</summary>
    const int MaxCorners = 4 + 5;

    static readonly int[] ClipPlanes =
        [BFrustum.PlaneTop, BFrustum.PlaneLeft, BFrustum.PlaneBottom, BFrustum.PlaneRight, BFrustum.PlaneFar];

    /// <summary>The convex polygon where the view volume <paramref name="f"/> (in the plane's space) cuts y = 0, into
    /// <paramref name="corners"/>; its corner count (below 3: nothing). A square on y = 0 covering the volume's
    /// corners is clipped against the volume's sides and far plane (Sutherland-Hodgman; the near plane is left to the
    /// GPU).</summary>
    static int Polygon(BFrustum f, Span<BVector> corners)
    {
        float minX = float.MaxValue, maxX = float.MinValue, minZ = float.MaxValue, maxZ = float.MinValue;
        for (var k = 0; k <= BFrustum.VertEye; k++)
        {
            var v = f.GetVertex(k);
            minX = MathF.Min(minX, v.X); maxX = MathF.Max(maxX, v.X);
            minZ = MathF.Min(minZ, v.Z); maxZ = MathF.Max(maxZ, v.Z);
        }
        if (!float.IsFinite(minX) || !float.IsFinite(maxX) || !float.IsFinite(minZ) || !float.IsFinite(maxZ)) return 0;
        minX -= 1; maxX += 1; minZ -= 1; maxZ += 1;

        Span<BVector> a = stackalloc BVector[MaxCorners], b = stackalloc BVector[MaxCorners];
        a[0] = new BVector(minX, 0, maxZ);
        a[1] = new BVector(maxX, 0, maxZ);
        a[2] = new BVector(maxX, 0, minZ);
        a[3] = new BVector(minX, 0, minZ);
        var n = 4;
        foreach (var plane in ClipPlanes)
        {
            n = Clip(a[..n], f.GetPlane(plane), b);
            if (n < 3) return 0;
            b[..n].CopyTo(a);
        }
        a[..n].CopyTo(corners);
        return n;
    }

    /// <summary>The part of the convex polygon <paramref name="input"/> on the inner side of <paramref name="p"/>
    /// (distance at least 0), into <paramref name="output"/>; its corner count.</summary>
    static int Clip(ReadOnlySpan<BVector> input, BPlane p, Span<BVector> output)
    {
        var n = 0;
        for (var k = 0; k < input.Length; k++)
        {
            var (prev, cur) = (input[(k + input.Length - 1) % input.Length], input[k]);
            float dp = p.Distance(prev), dc = p.Distance(cur);
            if (dc >= 0)
            {
                if (dp < 0 && n < output.Length) output[n++] = prev + (cur - prev) * (dp / (dp - dc));
                if (n < output.Length) output[n++] = cur;
            }
            else if (dp >= 0 && n < output.Length)
            {
                output[n++] = prev + (cur - prev) * (dp / (dp - dc));
            }
        }
        return n;
    }

    /// <summary>Twice the signed area over (x, z).</summary>
    static float SignedArea(ReadOnlySpan<BVector> c)
    {
        float a = 0;
        for (var k = 0; k < c.Length; k++)
        {
            var (p, q) = (c[k], c[(k + 1) % c.Length]);
            a += p.X * q.Z - q.X * p.Z;
        }
        return a;
    }

    /// <summary>
    /// What to subtract from the local x and z to get texture coordinates that stay small near the eye (texture
    /// coordinates in the thousands lose precision): a whole number of texture repeats below the eye's local x and z.
    /// The repeat is the texture's scale (the texture matrix divides by it), so the shift is used on an axis only when
    /// every texture of the brush has the same scale on it, none is rotated, and none is clamped on it; otherwise 0 on
    /// that axis (the plain local coordinate, as Blitz3D).
    /// </summary>
    static (float U, float V) TextureShift(BVector eye, CombinedBrush brush)
    {
        float periodU = 1, periodV = 1;
        bool shiftU = true, shiftV = true, first = true;
        for (var k = 0; k < brush.LayerCount; k++)
        {
            if (brush.Textures[k] is not { } texture) continue;
            if (texture.RotationDegrees != 0) return (0, 0);
            var scale = texture.Scale;
            float su = MathF.Abs(scale.X), sv = MathF.Abs(scale.Y);
            if (first) (periodU, periodV, first) = (su, sv, false);
            if (su != periodU || (texture.Flags & TextureFlags.ClampU) != 0) shiftU = false;
            if (sv != periodV || (texture.Flags & TextureFlags.ClampV) != 0) shiftV = false;
        }
        return (Shift(eye.X, periodU, shiftU), Shift(eye.Z, periodV, shiftV));

        static float Shift(float at, float period, bool use)
        {
            if (!use || !(period > 0) || !float.IsFinite(period)) return 0;
            var s = MathF.Floor(at / period) * period;
            return float.IsFinite(s) ? s : 0;
        }
    }

    // ------------------------------------------------------------------ hit test (planemodel.cpp collide)

    /// <summary>
    /// planemodel.cpp <c>collide</c>: the swept line taken into the plane's space (<c>-tf * l</c>), the plane y = 0
    /// moved up by the radius (in that space, so a scaled plane scales the radius too), the line's parameter there;
    /// a nearer hit than <paramref name="result"/>'s, with the normal <c>(tf.m.cofactor() * (0,1,0)).normalized()</c>,
    /// is kept when collision.cpp <c>Collision::update</c> accepts it.
    /// </summary>
    private protected override bool HitTest(in HitQuery query, ref HitResult result)
    {
        var tf = query.Transform;
        var line = Times(tf.Inverse(), query.Line);
        var p = new BPlane(new BVector(0, 1, 0), 0 - query.Radius);
        var t = p.TIntersect(line);
        if (t >= result.Time) return false;
        var n = (tf.M.Cofactor() * p.N).Normalized();
        return Update(ref result, query.Line, t, n);
    }

    /// <summary>geom.h <c>Transform * Line</c>.</summary>
    static BLine Times(BTransform t, BLine q)
    {
        var o = t * q.O;
        return new BLine(o, t * (q.O + q.D) - o);
    }

    /// <summary>collision.cpp <c>COLLISION_EPSILON</c>.</summary>
    const float CollisionEpsilon = .001f;

    /// <summary>collision.cpp <c>Collision::update(line, t, n)</c>: rejects a hit further than the one so far, one
    /// moving away from (or along) the surface, and one whose start is behind the surface by more than
    /// <see cref="CollisionEpsilon"/>; otherwise records time and normal (surface and triangle are left as they
    /// were, as in Blitz3D). A stand-in until the collision port's own <c>Update</c> arrives.</summary>
    static bool Update(ref HitResult result, BLine line, float t, BVector n)
    {
        if (t > result.Time) return false;
        var at = line * t;
        var p = new BPlane(n, -n.Dot(at));   // geom.h Plane( point, normal )
        if (p.N.Dot(line.D) >= 0) return false;
        if (p.Distance(line.O) < -CollisionEpsilon) return false;
        result.Time = t;
        result.Normal = n;
        return true;
    }
}

/// <summary>A plane's polygon for one camera (the <see cref="DrawItem.Part"/> of its item): a triangle fan in the
/// plane's own space, normal +y, white, both texture sets the local x and z less the shift.</summary>
internal sealed class PlaneView
{
    PlaneView(Vertex3D[] vertices, uint[] indices) => (Vertices, Indices) = (vertices, indices);

    public Vertex3D[] Vertices { get; }

    /// <summary>planemodel.cpp's fan: <c>0, k-1, k</c> for k = 2..corners-1.</summary>
    public uint[] Indices { get; }

    public static PlaneView Create(ReadOnlySpan<BVector> corners, float shiftU, float shiftV)
    {
        var vertices = new Vertex3D[corners.Length];
        for (var k = 0; k < corners.Length; k++)
        {
            var c = corners[k];
            var uv = new Vector2(c.X - shiftU, c.Z - shiftV);
            vertices[k] = new Vertex3D
            {
                Position = new Vector3(c.X, 0, c.Z),
                Normal = new Vector3(0, 1, 0),
                Color = Color.White,
                TexCoord0 = uv,
                TexCoord1 = uv,
            };
        }
        var indices = new uint[(corners.Length - 2) * 3];
        for (var k = 2; k < corners.Length; k++)
        {
            indices[(k - 2) * 3] = 0;
            indices[(k - 2) * 3 + 1] = (uint)(k - 1);
            indices[(k - 2) * 3 + 2] = (uint)k;
        }
        return new PlaneView(vertices, indices);
    }
}

/// <summary>Draws a plane's item: the plane's engine mesh rewritten with the item's polygon, and the plane's entity
/// brush with the item's alpha (planemodel.cpp enqueues with the model's render brush alone).</summary>
internal sealed class PlaneDrawSource : IDrawSource
{
    public static readonly PlaneDrawSource Instance = new();

    /// <summary>The default brush, combined with the entity's: gives the entity brush alone. Never changed.</summary>
    static readonly Brush Plain = new();

    PlaneDrawSource()
    {
    }

    public static void Combine(Plane plane, float alpha, CombinedBrush into) => Plain.Combine(plane.BrushState, alpha, into);

    public void Combine(in DrawItem item, CombinedBrush into) => Combine((Plane)item.Entity, item.Alpha, into);

    public Mesh GetMesh(in DrawItem item, out int triangles)
    {
        var view = (PlaneView)item.Part!;
        triangles = view.Indices.Length / 3;
        return ((Plane)item.Entity).MeshOf(view);
    }
}

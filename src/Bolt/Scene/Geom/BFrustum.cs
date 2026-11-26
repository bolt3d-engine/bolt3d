namespace Bolt.Scene.Geom;

/// <summary>Blitz3D's <c>Frustum</c> (blitz3d/frustum.cpp), ported line by line in single precision: the eight
/// corners and the eye of a view volume and its six planes, facing inwards.</summary>
internal sealed class BFrustum
{
    public const int VertTlNear = 0, VertTrNear = 1, VertBrNear = 2, VertBlNear = 3,
        VertTlFar = 4, VertTrFar = 5, VertBrFar = 6, VertBlFar = 7, VertEye = 8;

    public const int PlaneTop = 0, PlaneLeft = 1, PlaneBottom = 2, PlaneRight = 3, PlaneNear = 4, PlaneFar = 5;

    readonly BPlane[] _planes = new BPlane[6];
    readonly BVector[] _verts = new BVector[9];

    /// <summary>A view volume along +Z from the eye at the origin: near and far distances, and the width and height
    /// at the near distance.</summary>
    public BFrustum(float nr, float fr, float w, float h)
    {
        _verts[VertTlNear] = new BVector(w * -.5f, h * +.5f, nr);
        _verts[VertTrNear] = new BVector(w * +.5f, h * +.5f, nr);
        _verts[VertBrNear] = new BVector(w * +.5f, h * -.5f, nr);
        _verts[VertBlNear] = new BVector(w * -.5f, h * -.5f, nr);
        var t = fr / nr;
        _verts[VertTlFar] = _verts[VertTlNear] * t;
        _verts[VertTrFar] = _verts[VertTrNear] * t;
        _verts[VertBrFar] = _verts[VertBrNear] * t;
        _verts[VertBlFar] = _verts[VertBlNear] * t;
        _verts[VertEye] = new BVector();
        MakePlanes();
    }

    /// <summary><paramref name="f"/> moved by <paramref name="t"/>.</summary>
    public BFrustum(BFrustum f, BTransform t)
    {
        for (var k = 0; k < 9; ++k) _verts[k] = t * f._verts[k];
        MakePlanes();
    }

    public BPlane GetPlane(int n) => _planes[n];

    public BVector GetVertex(int n) => _verts[n];

    /// <summary>False when every point is behind one plane (outside), true otherwise ("may be in view"). The
    /// comparison is the x87's (<see cref="BGeom.LessX87"/>): a NaN distance counts as behind, so a NaN point or a
    /// NaN frustum (zero-size viewport) is never in view, as real Blitz3D's EntityInView answers.</summary>
    public bool Cull(ReadOnlySpan<BVector> v)
    {
        for (var n = 0; n < 6; ++n)
        {
            int k;
            for (k = 0; k < v.Length && BGeom.LessX87(_planes[n].Distance(v[k]), 0); ++k) { }
            if (k == v.Length) return false;
        }
        return true;
    }

    /// <summary><see cref="Cull(ReadOnlySpan{BVector})"/> on the eight corners of <paramref name="b"/>.</summary>
    public bool Cull(BBox b)
    {
        Span<BVector> v = stackalloc BVector[8];
        for (var k = 0; k < 8; ++k) v[k] = b.Corner(k);
        return Cull(v);
    }

    void MakePlanes()
    {
        _planes[PlaneTop] = new BPlane(_verts[VertEye], _verts[VertTrFar], _verts[VertTlFar]);
        _planes[PlaneLeft] = new BPlane(_verts[VertEye], _verts[VertTlFar], _verts[VertBlFar]);
        _planes[PlaneBottom] = new BPlane(_verts[VertEye], _verts[VertBlFar], _verts[VertBrFar]);
        _planes[PlaneRight] = new BPlane(_verts[VertEye], _verts[VertBrFar], _verts[VertTrFar]);
        _planes[PlaneNear] = new BPlane(_verts[VertTrNear], _verts[VertTlNear], _verts[VertBlNear]);
        _planes[PlaneFar] = new BPlane(_verts[VertTlFar], _verts[VertTrFar], _verts[VertBrFar]);
        if (_planes[PlaneNear].Distance(_verts[VertEye]) > 0)
            for (var k = 0; k < 6; ++k) _planes[k] = -_planes[k];
    }
}

using Bolt.Scene.Geom;

namespace Bolt.Scene;

/// <summary>
/// The triangle tree of blitz3d/meshcollider.cpp, ported for <see cref="MeshOps.MeshesIntersect"/> only: leaves of
/// at most 16 triangles, split at the median of the triangle centres along the longest axis, and the leaf-by-leaf
/// triangle test. Built the same way as Blitz3D so that edge cases (touching, coplanar) give the same answer.
/// </summary>
internal sealed class MeshCollider
{
    const int MaxLeafTriangles = 16;

    sealed class Node
    {
        public BBox Box;
        public List<int> Triangles = [];
    }

    readonly List<BVector> _vertices = [];
    readonly List<(int V0, int V1, int V2)> _triangles = [];
    readonly List<Node> _leaves = [];
    readonly Node _tree;

    /// <summary>meshmodel.cpp <c>getCollider</c>: every surface's triangles, indices offset by the vertices before
    /// them. Triangles naming missing vertices are left out.</summary>
    public MeshCollider(MeshData mesh)
    {
        foreach (var s in mesh.Surfaces)
        {
            var offset = _vertices.Count;
            foreach (var t in s.Triangles)
                if (s.IsValidTriangle(t)) _triangles.Add((t.V0 + offset, t.V1 + offset, t.V2 + offset));
            foreach (ref var v in s.Vertices) _vertices.Add(v.Coords);
        }
        var centres = new BVector[_triangles.Count];
        var all = new List<int>(_triangles.Count);
        for (var k = 0; k < _triangles.Count; k++)
        {
            var (a, b, c) = _triangles[k];
            centres[k] = (_vertices[a] + _vertices[b] + _vertices[c]) / 3;
            all.Add(k);
        }
        _tree = CreateNode(all, centres);
    }

    BBox NodeBox(List<int> tris)
    {
        var box = new BBox();
        foreach (var t in tris)
        {
            var (a, b, c) = _triangles[t];
            box.Update(_vertices[a]);
            box.Update(_vertices[b]);
            box.Update(_vertices[c]);
        }
        return box;
    }

    Node CreateNode(List<int> tris, BVector[] centres)
    {
        var node = new Node { Box = NodeBox(tris) };
        if (tris.Count <= MaxLeafTriangles)
        {
            node.Triangles = tris;
            _leaves.Add(node);
            return node;
        }

        var max = node.Box.Width;
        if (node.Box.Height > max) max = node.Box.Height;
        if (node.Box.Depth > max) max = node.Box.Depth;
        var axis = 0;
        if (max == node.Box.Height) axis = 1;
        else if (max == node.Box.Depth) axis = 2;

        // multimap<float,int>: by centre, ties in insertion order (a stable sort)
        var sorted = tris.OrderBy(t => centres[t][axis]).ToList();
        var half = sorted.Count / 2;
        CreateNode(sorted.GetRange(0, half), centres);
        CreateNode(sorted.GetRange(half, sorted.Count - half), centres);
        return node;
    }

    /// <summary>meshcollider.cpp <c>intersects</c>: this mesh placed by <paramref name="t"/> in
    /// <paramref name="other"/>'s space.</summary>
    public bool Intersects(MeshCollider other, BTransform t)
    {
        if (!(t * _tree.Box).Overlaps(other._tree.Box)) return false;
        var a = new BVector[MaxLeafTriangles * 3];
        var b = new BVector[3];
        foreach (var p in _leaves)
        {
            var box = t * p.Box;
            var transformed = false;
            foreach (var q in other._leaves)
            {
                if (!box.Overlaps(q.Box)) continue;
                if (!transformed)
                {
                    for (var n = 0; n < p.Triangles.Count; n++)
                    {
                        var (v0, v1, v2) = _triangles[p.Triangles[n]];
                        a[n * 3] = t * _vertices[v0];
                        a[n * 3 + 1] = t * _vertices[v1];
                        a[n * 3 + 2] = t * _vertices[v2];
                    }
                    transformed = true;
                }
                foreach (var qt in q.Triangles)
                {
                    var (v0, v1, v2) = other._triangles[qt];
                    b[0] = other._vertices[v0];
                    b[1] = other._vertices[v1];
                    b[2] = other._vertices[v2];
                    for (var n = 0; n < p.Triangles.Count; n++)
                        if (TrisIntersect(a.AsSpan(n * 3, 3), b)) return true;
                }
            }
        }
        return false;
    }

    static bool TrisIntersect(ReadOnlySpan<BVector> a, ReadOnlySpan<BVector> b) => TriTest(a, b) || TriTest(b, a);

    /// <summary>meshcollider.cpp <c>triTest</c>: whether an edge of <paramref name="b"/> crosses triangle
    /// <paramref name="a"/>.</summary>
    /// <remarks>An edge lying in <paramref name="a"/>'s plane gives t = NaN (0/0). The C++ reads
    /// <c>if( t&lt;0 || t&gt;1 ) continue;</c>, and real Blitz3D 1.98 skips such an edge: its x87 comparisons treat
    /// NaN as "less than" (two cubes whose only contact is a shared plane do not intersect there, while C#'s IEEE
    /// comparisons would call it a hit). The comparisons are written so that NaN skips, the same way.</remarks>
    static bool TriTest(ReadOnlySpan<BVector> a, ReadOnlySpan<BVector> b)
    {
        var p = new BPlane(a[0], a[1], a[2]);
        BPlane p0 = default, p1 = default, p2 = default;
        bool pb0 = false, pb1 = false, pb2 = false;
        for (var k = 0; k < 3; ++k)
        {
            var l = new BLine(b[k], b[(k + 1) % 3] - b[k]);
            var t = p.TIntersect(l);
            if (!(t >= 0 && t <= 1)) continue;
            var i = l * t;
            if (!pb0) { p0 = new BPlane(a[0] + p.N, a[1], a[0]); pb0 = true; }
            if (!(p0.Distance(i) >= 0)) continue;
            if (!pb1) { p1 = new BPlane(a[1] + p.N, a[2], a[1]); pb1 = true; }
            if (!(p1.Distance(i) >= 0)) continue;
            if (!pb2) { p2 = new BPlane(a[2] + p.N, a[0], a[2]); pb2 = true; }
            if (!(p2.Distance(i) >= 0)) continue;
            return true;
        }
        return false;
    }
}

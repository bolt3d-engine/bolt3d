using Bolt.Scene.Geom;

namespace Bolt.Scene;

/// <summary>
/// Operations on a <see cref="Model"/>'s mesh, as Blitz3D's mesh commands (the command bodies of
/// bbruntime/bbblitz3d.cpp, blitz3d/meshmodel.cpp, meshutil.cpp, meshcollider.cpp). They change the shared mesh, so
/// every copy of the model sees the change. Angles are in degrees.
/// </summary>
public static class MeshOps
{
    /// <summary>Blitz3D's <c>CopyMesh</c>: a new model (default entity state) under <paramref name="parent"/>
    /// with an independent copy of <paramref name="source"/>'s mesh, surfaces with brushes that draw alike merged
    /// (see <see cref="AddMesh"/>).</summary>
    public static Model CopyMesh(Model source, Entity? parent = null)
    {
        var mesh = source.Mesh;
        var copy = source.World.CreateModel(parent);
        Add(mesh, copy.Mesh);
        return copy;
    }

    /// <summary>Blitz3D's <c>AddMesh</c>: appends <paramref name="source"/>'s surfaces to
    /// <paramref name="destination"/>'s mesh; each goes into the first destination surface whose brush draws alike
    /// (<see cref="Model.FindSurface"/>), or a new one. A destination without a cull box takes the source's.</summary>
    /// <exception cref="ArgumentException">Both are the same model (Blitz3D: "A mesh cannot be added to
    /// itself").</exception>
    /// <remarks>When the two models share one mesh (one is a copy of the other) the mesh is doubled; real Blitz3D
    /// loops forever there.</remarks>
    public static void AddMesh(Model source, Model destination)
    {
        if (ReferenceEquals(source, destination))
            throw new ArgumentException("A mesh cannot be added to itself.", nameof(destination));
        Add(source.Mesh, destination.Mesh);
    }

    /// <summary>meshmodel.cpp <c>Rep::add</c>: triangles first, offset by the destination's vertex count, then
    /// vertices.</summary>
    static void Add(MeshData source, MeshData dest)
    {
        if (dest.CullBox.Empty && !source.CullBox.Empty) dest.CullBox = source.CullBox;
        var count = source.Surfaces.Count;   // fixed up front: a shared mesh grows while it is read
        for (var k = 0; k < count; k++)
        {
            var src = source.Surfaces[k];
            var to = dest.FindSurface(src.BrushState) ?? dest.CreateSurface(src.BrushState);
            int vertexCount = src.Vertices.Length, triangleCount = src.Triangles.Length;
            var offset = to.Vertices.Length;
            for (var j = 0; j < triangleCount; j++)
            {
                var t = src.Triangles[j];
                to.AddRaw(new Surface.Triangle(
                    unchecked((ushort)(t.V0 + offset)), unchecked((ushort)(t.V1 + offset)), unchecked((ushort)(t.V2 + offset))));
            }
            for (var j = 0; j < vertexCount; j++) to.AddRaw(src.Vertices[j]);
        }
    }

    /// <summary>Blitz3D's <c>ScaleMesh</c>.</summary>
    public static void Scale(Model model, float x, float y, float z) =>
        Transform(model.Mesh, new BTransform(BMatrix.Scale(x, y, z)));

    /// <summary>Blitz3D's <c>RotateMesh</c>: pitch, yaw and roll in degrees.</summary>
    public static void Rotate(Model model, float pitch, float yaw, float roll) =>
        Transform(model.Mesh, new BTransform(BMatrix.Rotation(pitch * BGeom.DegToRad, yaw * BGeom.DegToRad, roll * BGeom.DegToRad)));

    /// <summary>Blitz3D's <c>PositionMesh</c>: moves every vertex by (x, y, z).</summary>
    public static void Position(Model model, float x, float y, float z) =>
        Transform(model.Mesh, new BTransform(new BVector(x, y, z)));

    /// <summary>Blitz3D's <c>FitMesh</c>: scales and moves the mesh so that its box becomes the box from (x, y, z)
    /// to (x + width, y + height, z + depth); with <paramref name="uniform"/> every axis takes the smallest of the
    /// three scales (the mesh keeps its proportions, centred in the box).</summary>
    public static void Fit(Model model, float x, float y, float z, float width, float height, float depth, bool uniform = false)
    {
        var mesh = model.Mesh;
        var box = new BBox(new BVector(x, y, z));
        box.Update(new BVector(x + width, y + height, z + depth));
        var current = mesh.Box;
        var xScale = box.Width / current.Width;
        var yScale = box.Height / current.Height;
        var zScale = box.Depth / current.Depth;
        if (uniform)
        {
            // x87 comparisons: a NaN scale (a flat mesh fitted to a flat box, 0/0) compares "less" (BGeom.LessX87)
            if (BGeom.LessX87(xScale, yScale) && BGeom.LessX87(xScale, zScale)) yScale = zScale = xScale;
            else if (BGeom.LessX87(yScale, xScale) && BGeom.LessX87(yScale, zScale)) xScale = zScale = yScale;
            else xScale = yScale = zScale;
        }
        var t = new BTransform();
        t.M.I.X = xScale;
        t.M.J.Y = yScale;
        t.M.K.Z = zScale;
        t.V = box.Centre - t.M * current.Centre;
        Transform(mesh, t);
    }

    /// <summary>meshmodel.cpp <c>Rep::transform</c>: coordinates through the transform, normals through its
    /// cofactor matrix (not normalized).</summary>
    static void Transform(MeshData mesh, BTransform t)
    {
        var co = t.M.Cofactor();
        foreach (var s in mesh.Surfaces)
        {
            var vertices = s.Vertices;
            for (var j = 0; j < vertices.Length; j++)
                s.SetCoordsAndNormal(j, t * vertices[j].Coords, co * vertices[j].Normal);
        }
    }

    /// <summary>Blitz3D's <c>FlipMesh</c>: negates every normal and reverses every triangle's winding (corners 1
    /// and 2 swapped).</summary>
    public static void Flip(Model model)
    {
        foreach (var s in model.Mesh.Surfaces)
        {
            var vertices = s.Vertices;
            for (var j = 0; j < vertices.Length; j++) s.SetRawNormal(j, -vertices[j].Normal);
            var triangles = s.Triangles;
            for (var j = 0; j < triangles.Length; j++)
            {
                var t = triangles[j];
                s.SetRawTriangle(j, new Surface.Triangle(t.V0, t.V2, t.V1));
            }
        }
    }

    /// <summary>Blitz3D's <c>UpdateNormals</c>: smooth normals per surface (see <see cref="Surface"/>). As in
    /// Blitz3D it does nothing when no vertex position or triangle of the mesh changed since the last call, so
    /// normals set by hand in between are kept.</summary>
    public static void UpdateNormals(Model model)
    {
        var mesh = model.Mesh;
        if (mesh.NormalsValid == mesh.GeometryChanges) return;
        foreach (var s in mesh.Surfaces) s.UpdateNormals();
        mesh.NormalsValid = mesh.GeometryChanges;
    }

    /// <summary>Blitz3D's <c>PaintMesh</c>: gives every surface a copy of <paramref name="brush"/>.</summary>
    public static void Paint(Model model, Brush brush)
    {
        ArgumentNullException.ThrowIfNull(brush);
        foreach (var s in model.Mesh.Surfaces) s.Paint(brush);
    }

    /// <summary>Blitz3D's <c>MeshWidth</c>: the extent of the vertices along X (-20000000 without vertices).</summary>
    public static float Width(Model model) => model.Mesh.Box.Width;

    /// <summary>Blitz3D's <c>MeshHeight</c>.</summary>
    public static float Height(Model model) => model.Mesh.Box.Height;

    /// <summary>Blitz3D's <c>MeshDepth</c>.</summary>
    public static float Depth(Model model) => model.Mesh.Box.Depth;

    /// <summary>Blitz3D's <c>MeshCullBox</c>: the box used for visibility instead of the vertices' box.</summary>
    public static void SetCullBox(Model model, float x, float y, float z, float width, float height, float depth) =>
        model.Mesh.CullBox = new BBox(new BVector(x, y, z), new BVector(x + width, y + height, z + depth));

    /// <summary>Blitz3D's <c>LightMesh</c> (meshutil.cpp <c>lightMesh</c>): adds a light of colour
    /// (<paramref name="red"/>, <paramref name="green"/>, <paramref name="blue"/>) in 0..255 to the vertex colours.
    /// With <paramref name="range"/> 0 the full colour is added to every vertex; otherwise a point light at
    /// (x, y, z) adds <c>colour * range / d * (n.l / d)</c> to vertices whose normal faces it. Each channel is
    /// clamped to 0..255 and stored in 8 bits; vertex alpha becomes 1.</summary>
    public static void LightMesh(Model model, float red, float green, float blue, float range = 0, float x = 0, float y = 0, float z = 0)
    {
        var mesh = model.Mesh;
        var pos = new BVector(x, y, z);
        var rgb = new BVector(red * Brush.ColorScale, green * Brush.ColorScale, blue * Brush.ColorScale);
        if (range != 0)
        {
            var att = 1.0f / range;
            foreach (var s in mesh.Surfaces)
            {
                var vertices = s.Vertices;
                for (var j = 0; j < vertices.Length; j++)
                {
                    var lv = pos - vertices[j].Coords;
                    var dp = vertices[j].Normal.Normalized().Dot(lv);
                    if (!(dp > 0)) continue;   // x87: a vertex without a normal (NaN) is skipped, as in real Blitz3D
                    var d = lv.Length();
                    var i = 1 / (d * att) * (dp / d);
                    s.SetColorVector(j, s.GetColorVector(j) + rgb * i);
                }
            }
        }
        else
        {
            foreach (var s in mesh.Surfaces)
                for (var j = 0; j < s.Vertices.Length; j++)
                    s.SetColorVector(j, s.GetColorVector(j) + rgb);
        }
    }

    /// <summary>Whether any vertex coordinate or normal of the mesh is not a number (for example after
    /// <see cref="Fit"/> of a mesh flat along an axis, or <see cref="UpdateNormals"/> with a vertex in no
    /// triangle). Infinity is a number.</summary>
    public static bool HasNaN(Model model)
    {
        foreach (var s in model.Mesh.Surfaces)
            foreach (ref var v in s.Vertices)
                if (float.IsNaN(v.Coords.X) || float.IsNaN(v.Coords.Y) || float.IsNaN(v.Coords.Z)
                    || float.IsNaN(v.Normal.X) || float.IsNaN(v.Normal.Y) || float.IsNaN(v.Normal.Z))
                    return true;
        return false;
    }

    /// <summary>Blitz3D's <c>MeshesIntersect</c>: whether any triangle of <paramref name="a"/> crosses any triangle of
    /// <paramref name="b"/>, both placed by their world transforms. A mesh wholly inside the other does not
    /// intersect it.</summary>
    public static bool MeshesIntersect(Model a, Model b)
    {
        var ca = a.Mesh.Collider;
        var cb = b.Mesh.Collider;
        return ca.Intersects(cb, b.WorldTform.Inverse() * a.WorldTform);
    }
}

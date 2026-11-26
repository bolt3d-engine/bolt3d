using Bolt.Scene;

namespace Bolt.Blitz;

/// <summary>The mesh, surface, vertex and triangle commands of bbblitz3d.cpp. Thin: <see cref="MeshOps"/>,
/// <see cref="Model"/> and <see cref="Surface"/> do the work; <see cref="Blitz3DState"/> resolves handles with Blitz3D's
/// debug-mode messages. Vertex and triangle indices are 0-based, surface indices 1-based, as in Blitz3D.
///
/// Checks are always on. Where Blitz3D's debug build checks (the Vertex getters, GetSurface, AddMesh) its texts are
/// used; where it has no check and would read or write outside the vertex or triangle list (the Vertex setters,
/// VertexTexCoords's set, TriangleVertex) the same texts are used for vertices and texture coordinate sets, and
/// "Triangle index out of range" / "Triangle corner out of range" for triangles. A surface whose mesh is gone is
/// "Surface does not exist" (<see cref="Blitz3DState.Surface"/>).
///
/// Owner's ruling 2: a command whose result holds NaN where there was none (FitMesh of a flat mesh, UpdateNormals with
/// a vertex in no triangle) writes "&lt;Command&gt; produced NaN: &lt;why&gt;" to the debug log once per run, in debug
/// mode only. LightMesh skipping vertices without a normal is not a NaN result.</summary>
[BlitzCommands]
public static class MeshCommands
{
    static Blitz3DState S(BlitzRuntime runtime) => Blitz3DState.Of(runtime);

    // ----- meshes -----

    [BlitzCommand] public static int CreateMesh(BlitzRuntime runtime, int parent = 0)
    {
        var state = S(runtime);
        var p = state.Parent(parent);
        return state.HandleOf(state.World.CreateModel(p));
    }

    [BlitzCommand] public static int CopyMesh(BlitzRuntime runtime, int mesh, int parent = 0)
    {
        var state = S(runtime);
        var source = state.Mesh(mesh);
        return state.HandleOf(MeshOps.CopyMesh(source, state.Parent(parent)));
    }

    [BlitzCommand] public static void AddMesh(BlitzRuntime runtime, int source_mesh, int dest_mesh)
    {
        var state = S(runtime);
        var source = state.Mesh(source_mesh);
        var destination = state.Mesh(dest_mesh);
        if (ReferenceEquals(source, destination))
            throw new BlitzRuntimeException("A mesh cannot be added to itself");
        MeshOps.AddMesh(source, destination);
    }

    [BlitzCommand] public static void ScaleMesh(BlitzRuntime runtime, int mesh, float x_scale, float y_scale, float z_scale)
    {
        var m = S(runtime).Mesh(mesh);
        var watch = NaNWatch.Begin(runtime, m, nameof(ScaleMesh));
        MeshOps.Scale(m, x_scale, y_scale, z_scale);
        watch.End(TransformWhy);
    }

    [BlitzCommand] public static void RotateMesh(BlitzRuntime runtime, int mesh, float pitch, float yaw, float roll)
    {
        var m = S(runtime).Mesh(mesh);
        var watch = NaNWatch.Begin(runtime, m, nameof(RotateMesh));
        MeshOps.Rotate(m, pitch, yaw, roll);
        watch.End(TransformWhy);
    }

    [BlitzCommand] public static void PositionMesh(BlitzRuntime runtime, int mesh, float x, float y, float z)
    {
        var m = S(runtime).Mesh(mesh);
        var watch = NaNWatch.Begin(runtime, m, nameof(PositionMesh));
        MeshOps.Position(m, x, y, z);
        watch.End(TransformWhy);
    }

    [BlitzCommand] public static void FitMesh(BlitzRuntime runtime, int mesh, float x, float y, float z, float width, float height,
        float depth, int uniform = 0)
    {
        var m = S(runtime).Mesh(mesh);
        var watch = NaNWatch.Begin(runtime, m, nameof(FitMesh));
        MeshOps.Fit(m, x, y, z, width, height, depth, uniform != 0);
        watch.End("the mesh is flat along an axis");
    }

    [BlitzCommand] public static void FlipMesh(BlitzRuntime runtime, int mesh) => MeshOps.Flip(S(runtime).Mesh(mesh));

    [BlitzCommand] public static void UpdateNormals(BlitzRuntime runtime, int mesh)
    {
        var m = S(runtime).Mesh(mesh);
        var watch = NaNWatch.Begin(runtime, m, nameof(UpdateNormals));
        MeshOps.UpdateNormals(m);
        watch.End("a vertex has no normal (it is in no triangle with an area, or their normals cancel out)");
    }

    [BlitzCommand] public static void PaintMesh(BlitzRuntime runtime, int mesh, int brush)
    {
        var state = S(runtime);
        var m = state.Mesh(mesh);
        MeshOps.Paint(m, state.Brush(brush));
    }

    /// <summary>PaintEntity: the entity's own brush (debugModel: any model).</summary>
    [BlitzCommand] public static void PaintEntity(BlitzRuntime runtime, int entity, int brush)
    {
        var state = S(runtime);
        var m = state.Model(entity);
        m.Paint(state.Brush(brush));
    }

    [BlitzCommand] public static void LightMesh(BlitzRuntime runtime, int mesh, float red, float green, float blue, float range = 0,
        float x = 0, float y = 0, float z = 0) =>
        MeshOps.LightMesh(S(runtime).Mesh(mesh), red, green, blue, range, x, y, z);

    [BlitzCommand] public static float MeshWidth(BlitzRuntime runtime, int mesh) => MeshOps.Width(S(runtime).Mesh(mesh));
    [BlitzCommand] public static float MeshHeight(BlitzRuntime runtime, int mesh) => MeshOps.Height(S(runtime).Mesh(mesh));
    [BlitzCommand] public static float MeshDepth(BlitzRuntime runtime, int mesh) => MeshOps.Depth(S(runtime).Mesh(mesh));

    [BlitzCommand] public static int MeshesIntersect(BlitzRuntime runtime, int mesh_a, int mesh_b)
    {
        var state = S(runtime);
        var a = state.Mesh(mesh_a);
        return MeshOps.MeshesIntersect(a, state.Mesh(mesh_b)) ? 1 : 0;
    }

    /// <summary>MeshCullBox: the box used instead of the vertices' box to decide whether the mesh is in view.</summary>
    [BlitzCommand] public static void MeshCullBox(BlitzRuntime runtime, int mesh, float x, float y, float z, float width, float height,
        float depth) =>
        MeshOps.SetCullBox(S(runtime).Mesh(mesh), x, y, z, width, height, depth);

    // ----- surfaces -----

    [BlitzCommand] public static int CountSurfaces(BlitzRuntime runtime, int mesh) => S(runtime).Mesh(mesh).Surfaces.Count;

    [BlitzCommand] public static int GetSurface(BlitzRuntime runtime, int mesh, int surface_index)
    {
        var state = S(runtime);
        var surfaces = state.Mesh(mesh).Surfaces;
        if (surface_index < 1 || surface_index > surfaces.Count)
            throw new BlitzRuntimeException("Surface Index out of range");
        return state.HandleOf(surfaces[surface_index - 1]);
    }

    [BlitzCommand] public static int CreateSurface(BlitzRuntime runtime, int mesh, int brush = 0)
    {
        var state = S(runtime);
        var m = state.Mesh(mesh);
        return state.HandleOf(m.CreateSurface(brush == 0 ? null : state.Brush(brush)));
    }

    /// <summary>FindSurface: the first surface whose brush draws like <paramref name="brush"/>, or 0.</summary>
    [BlitzCommand] public static int FindSurface(BlitzRuntime runtime, int mesh, int brush)
    {
        var state = S(runtime);
        var m = state.Mesh(mesh);
        return state.HandleOf(m.FindSurface(state.Brush(brush)));
    }

    /// <summary>GetSurfaceBrush: a new brush (a new handle) copying the surface's; free it with FreeBrush.</summary>
    [BlitzCommand] public static int GetSurfaceBrush(BlitzRuntime runtime, int surface)
    {
        var state = S(runtime);
        return state.Add(state.Surface(surface).GetBrush());
    }

    [BlitzCommand] public static void PaintSurface(BlitzRuntime runtime, int surface, int brush)
    {
        var state = S(runtime);
        var s = state.Surface(surface);
        s.Paint(state.Brush(brush));
    }

    [BlitzCommand] public static void ClearSurface(BlitzRuntime runtime, int surface, int clear_vertices = 1, int clear_triangles = 1) =>
        S(runtime).Surface(surface).Clear(clear_vertices != 0, clear_triangles != 0);

    [BlitzCommand] public static int CountVertices(BlitzRuntime runtime, int surface) => S(runtime).Surface(surface).VertexCount;
    [BlitzCommand] public static int CountTriangles(BlitzRuntime runtime, int surface) => S(runtime).Surface(surface).TriangleCount;

    // ----- vertices -----

    [BlitzCommand] public static int AddVertex(BlitzRuntime runtime, int surface, float x, float y, float z, float u = 0, float v = 0,
        float w = 1) =>
        S(runtime).Surface(surface).AddVertex(x, y, z, u, v, w);

    [BlitzCommand] public static void VertexCoords(BlitzRuntime runtime, int surface, int index, float x, float y, float z) =>
        Vertex(runtime, surface, index).SetCoords(index, x, y, z);

    [BlitzCommand] public static void VertexNormal(BlitzRuntime runtime, int surface, int index, float nx, float ny, float nz) =>
        Vertex(runtime, surface, index).SetNormal(index, nx, ny, nz);

    [BlitzCommand] public static void VertexColor(BlitzRuntime runtime, int surface, int index, float red, float green, float blue,
        float alpha = 1) =>
        Vertex(runtime, surface, index).SetColor(index, red, green, blue, alpha);

    [BlitzCommand] public static void VertexTexCoords(BlitzRuntime runtime, int surface, int index, float u, float v, float w = 1,
        int coord_set = 0) =>
        Vertex(runtime, surface, index, coord_set).SetTexCoords(index, u, v, w, coord_set);

    [BlitzCommand] public static float VertexX(BlitzRuntime runtime, int surface, int index) => Vertex(runtime, surface, index).GetCoords(index).X;
    [BlitzCommand] public static float VertexY(BlitzRuntime runtime, int surface, int index) => Vertex(runtime, surface, index).GetCoords(index).Y;
    [BlitzCommand] public static float VertexZ(BlitzRuntime runtime, int surface, int index) => Vertex(runtime, surface, index).GetCoords(index).Z;
    [BlitzCommand] public static float VertexNX(BlitzRuntime runtime, int surface, int index) => Vertex(runtime, surface, index).GetNormal(index).X;
    [BlitzCommand] public static float VertexNY(BlitzRuntime runtime, int surface, int index) => Vertex(runtime, surface, index).GetNormal(index).Y;
    [BlitzCommand] public static float VertexNZ(BlitzRuntime runtime, int surface, int index) => Vertex(runtime, surface, index).GetNormal(index).Z;
    [BlitzCommand] public static float VertexRed(BlitzRuntime runtime, int surface, int index) => Vertex(runtime, surface, index).GetRed(index);
    [BlitzCommand] public static float VertexGreen(BlitzRuntime runtime, int surface, int index) => Vertex(runtime, surface, index).GetGreen(index);
    [BlitzCommand] public static float VertexBlue(BlitzRuntime runtime, int surface, int index) => Vertex(runtime, surface, index).GetBlue(index);
    [BlitzCommand] public static float VertexAlpha(BlitzRuntime runtime, int surface, int index) => Vertex(runtime, surface, index).GetAlpha(index);

    [BlitzCommand] public static float VertexU(BlitzRuntime runtime, int surface, int index, int coord_set = 0) =>
        Vertex(runtime, surface, index, coord_set).GetTexCoords(index, coord_set).X;

    [BlitzCommand] public static float VertexV(BlitzRuntime runtime, int surface, int index, int coord_set = 0) =>
        Vertex(runtime, surface, index, coord_set).GetTexCoords(index, coord_set).Y;

    [BlitzCommand] public static float VertexW(BlitzRuntime runtime, int surface, int index, int coord_set = 0) =>
        Vertex(runtime, surface, index, coord_set).GetW(index, coord_set);

    // ----- triangles -----

    /// <summary>AddTriangle: the indices are kept in 16 bits and not checked, as in Blitz3D (surface.h stores
    /// <c>unsigned short</c>: TriangleVertex reads 70000 back as 4464, confirmed on Blitz3D 1.98). The world layer keeps
    /// 32-bit indices, so the wrap is done here.</summary>
    [BlitzCommand] public static int AddTriangle(BlitzRuntime runtime, int surface, int v0, int v1, int v2) =>
        S(runtime).Surface(surface).AddTriangle(unchecked((ushort)v0), unchecked((ushort)v1), unchecked((ushort)v2));

    [BlitzCommand] public static int TriangleVertex(BlitzRuntime runtime, int surface, int index, int vertex)
    {
        var s = S(runtime).Surface(surface);
        if ((uint)index >= (uint)s.TriangleCount)
            throw new BlitzRuntimeException("Triangle index out of range");
        if ((uint)vertex > 2)
            throw new BlitzRuntimeException("Triangle corner out of range");
        return s.TriangleVertex(index, vertex);
    }

    // ----- helpers -----

    /// <summary>The surface of <paramref name="surface"/> once <paramref name="index"/> names one of its vertices
    /// (debugVertex: "Vertex index out of range").</summary>
    static Surface Vertex(BlitzRuntime runtime, int surface, int index)
    {
        var s = S(runtime).Surface(surface);
        if ((uint)index >= (uint)s.VertexCount)
            throw new BlitzRuntimeException("Vertex index out of range");
        return s;
    }

    /// <summary><see cref="Vertex(BlitzRuntime, int, int)"/>, then the texture coordinate set (debugVertex: "Texture
    /// coordinate set out of range").</summary>
    static Surface Vertex(BlitzRuntime runtime, int surface, int index, int set)
    {
        var s = Vertex(runtime, surface, index);
        if (set is not (0 or 1))
            throw new BlitzRuntimeException("Texture coordinate set out of range");
        return s;
    }

    const string TransformWhy = "a vertex coordinate or normal is not a number";

    /// <summary>Around a mesh edit (owner's ruling 2): <see cref="Begin"/> before, <see cref="End"/> after; warns once
    /// per run when the mesh holds NaN afterwards and did not before. The mesh is scanned only while the warning could
    /// still be written (debug mode, not warned yet), as the entity setters do; nothing is allocated.</summary>
    readonly struct NaNWatch
    {
        readonly Blitz3DState? state;
        readonly Model mesh;
        readonly string command;
        readonly bool before;

        NaNWatch(Blitz3DState? state, Model mesh, string command, bool before) =>
            (this.state, this.mesh, this.command, this.before) = (state, mesh, command, before);

        internal static NaNWatch Begin(BlitzRuntime runtime, Model mesh, string command)
        {
            var state = S(runtime);
            if (!state.WouldWarn(command))
                return new NaNWatch(null, mesh, command, true);
            runtime.State<NaNScanCount>().Value++;
            return new NaNWatch(state, mesh, command, MeshOps.HasNaN(mesh));
        }

        internal void End(string why)
        {
            if (state is not null && !before && MeshOps.HasNaN(mesh))
                state.WarnOnce(command, $"{command} produced NaN: {why}");
        }
    }

    /// <summary>How many mesh edits were watched for NaN in this run (for tests).</summary>
    sealed class NaNScanCount
    {
        internal int Value;
    }

    internal static int NaNScans(BlitzRuntime runtime) => runtime.State<NaNScanCount>().Value;
}

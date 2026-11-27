using System.Buffers;
using System.Numerics;
using System.Runtime.CompilerServices;
using Bolt.Scene.Geom;
using Bolt.Scene.Loading;

namespace Bolt.Scene.Animation;

/// <summary>
/// Skinned models on screen: meshmodel.cpp <c>render</c> for a model with bones (<see cref="LoadedSkin"/> on its mesh)
/// and surface.cpp <c>getMesh(bones)</c>, moved to the shader. Each render, every bone's matrix is its render transform
/// times its inverse bind transform (meshmodel.cpp <c>bones[k]-&gt;getRenderTform() * rep-&gt;bone_tforms[k]</c>), here
/// relative to the model (the inverse of the model's render transform in front), so the surface items keep the model's
/// own matrix; each surface is drawn through an engine mesh made with <see cref="Mesh.CreateSkinned"/> from its bind-pose
/// vertices and their bones.
/// </summary>
/// <remarks>
/// <para><b>Which entities are the bones.</b> As meshmodel.cpp, the model's animator's objects
/// (<see cref="Animator.Objects"/>: the model, then its bones, in <see cref="LoadedSkin.Bones"/> order), so a copy is
/// drawn by its own copied bones. A slot with no entity (a copy that could not remap it) or a freed bone draws as bone 0,
/// the model itself (Blitz3D would use a dangling pointer).</para>
/// <para><b>Weights.</b> <see cref="WeightsOf"/>: a vertex with no bone follows bone 0, a vertex with one bone follows
/// it unweighted, more are weighted as loaded. Vertices beyond the loaded ones (added later, or in a surface added later)
/// follow bone 0, as a new surface.cpp vertex has no bones. The loaded weights go by vertex index and last until the
/// surface's vertices are cleared (<see cref="Surface.Clear"/> with vertices; <see cref="Surface.BonedVertices"/>):
/// the vertices it is refilled with have no bones and follow bone 0. Clearing only the triangles keeps them.</para>
/// <para><b>Too many bones.</b> A draw takes at most <see cref="Mesh.MaxBones"/> (128) matrices, fewer on a device
/// with few vertex uniforms (<see cref="Mesh.MaxBonesOnThisDevice"/>). A surface whose vertices use a bone beyond that
/// is drawn unskinned: its vertices as stored, placed by the model's matrix, like a model without bones. Other surfaces
/// of the same model are still skinned. No exception.</para>
/// <para><b>What is not animated.</b> Vertex reads (<see cref="Surface.GetCoords"/>), the mesh box and culling,
/// collisions and picks use the stored (bind-pose) vertices, as meshmodel.cpp's collider and box do: confirmed on
/// Blitz3D 1.98 (a <c>LinePick</c> at the bind-pose tip of a bent strip hits it; one at the drawn tip does not).</para>
/// </remarks>
internal static class Bones
{
    static readonly ConditionalWeakTable<Model, SkinnedDrawSource> sources = [];

    /// <summary>The draw source of a skinned <paramref name="model"/> for the render being built, its bone matrices
    /// taken from <paramref name="collector"/>'s render transforms (so they tween with <see cref="World.Capture"/>).
    /// One source per model: a model and its copies draw with their own bones.</summary>
    public static IDrawSource SourceFor(Model model, LoadedSkin skin, RenderCollector collector)
    {
        var source = sources.GetValue(model, _ => new SkinnedDrawSource());
        source.Pose(model, skin, collector);
        return source;
    }

    /// <summary>
    /// meshmodel.cpp <c>render</c>'s bone loop: into[k] = (model render transform)^-1 * (bone k's render transform) *
    /// <see cref="LoadedSkin.InverseBind"/>[k], as a row-vector matrix (a vertex is <c>p * into[k]</c> in the model's
    /// space). Render transforms come from <paramref name="collector"/>, or are the world transforms when it is null.
    /// <paramref name="into"/> holds one matrix per <see cref="LoadedSkin.InverseBind"/> entry.
    /// </summary>
    public static void PoseMatrices(Model model, LoadedSkin skin, RenderCollector? collector, Span<Matrix4x4> into)
    {
        var count = skin.InverseBind.Count;
        if (count == 0) return;
        var toModel = Render(model, collector).Inverse();
        var objects = model.Animator?.Objects;
        for (var k = 0; k < count; k++)
        {
            var bone = objects is not null && k < objects.Count ? objects[k] : null;
            if (bone is null or { IsFreed: true })
            {
                if (k > 0)
                {
                    into[k] = into[0];   // no bone: the model's own matrix
                    continue;
                }
                bone = model;
            }
            into[k] = (toModel * Render(bone, collector) * skin.InverseBind[k]).ToNumerics();
        }
    }

    static BTransform Render(Entity e, RenderCollector? collector) => collector?.RenderTform(e) ?? e.WorldTform;

    /// <summary>surface.cpp <c>getMesh(bones)</c>'s three cases as mesh-layer weights: no bone (B0 = 255) is bone 0 at
    /// full weight; one bone (B1 = 255) is that bone at full weight (its own weight is not used); otherwise the bones up to
    /// the first 255 with their weights, a slot of weight 0 naming bone 0. Unused slots are bone 0 with weight 0.</summary>
    public static BoneWeights WeightsOf(LoadedVertexBones b)
    {
        if (b.B0 == LoadedVertexBones.None) return new BoneWeights { W0 = 1 };
        if (b.B1 == LoadedVertexBones.None) return new BoneWeights { B0 = b.B0, W0 = 1 };
        var w = new BoneWeights { B0 = Named(b.B0, b.W0), B1 = Named(b.B1, b.W1), W0 = b.W0, W1 = b.W1 };
        if (b.B2 == LoadedVertexBones.None) return w;
        (w.B2, w.W2) = (Named(b.B2, b.W2), b.W2);
        if (b.B3 == LoadedVertexBones.None) return w;
        (w.B3, w.W3) = (Named(b.B3, b.W3), b.W3);
        return w;
    }

    /// <summary>The bone a slot names for the mesh layer: bone 0 when its weight is 0. Such a slot adds nothing
    /// (surface.cpp multiplies by the weight), and naming bone 0 keeps it clear of the mesh layer's 128-bone index
    /// check and of matrices the draw does not pass.</summary>
    static byte Named(byte bone, float weight) => weight == 0 ? (byte)0 : bone;

    /// <summary>
    /// The weights of a surface's <paramref name="vertexCount"/> vertices into <paramref name="into"/> (from
    /// <paramref name="skin"/>, the loaded bones by vertex index, or null; vertices beyond it follow bone 0), and the
    /// number of bone matrices a draw must pass (<paramref name="needed"/>: the highest bone with a weight, plus one).
    /// False when that is more than <paramref name="capacity"/> or names a bone beyond the
    /// <paramref name="boneMatrices"/> the model has: the surface is then drawn unskinned. Only the first
    /// <paramref name="bonedVertices"/> vertices take their loaded bones (<see cref="Surface.BonedVertices"/>).
    /// </summary>
    public static bool TryWeights(int vertexCount, LoadedVertexBones[]? skin, int boneMatrices, int capacity,
        Span<BoneWeights> into, out int needed, int bonedVertices = int.MaxValue)
    {
        needed = 1;   // bone 0 at least: vertices without bones follow it
        var boned = skin is null ? 0 : Math.Min(skin.Length, bonedVertices);
        for (var i = 0; i < vertexCount; i++)
        {
            var w = i < boned ? WeightsOf(skin![i]) : new BoneWeights { W0 = 1 };
            if (w.W0 != 0) needed = Math.Max(needed, w.B0 + 1);
            if (w.W1 != 0) needed = Math.Max(needed, w.B1 + 1);
            if (w.W2 != 0) needed = Math.Max(needed, w.B2 + 1);
            if (w.W3 != 0) needed = Math.Max(needed, w.B3 + 1);
            into[i] = w;
        }
        return needed <= Math.Min(capacity, Mesh.MaxBones) && needed <= boneMatrices;
    }

    /// <summary>
    /// The skinned engine mesh of <paramref name="surface"/> (surface <paramref name="index"/> of a model with
    /// <paramref name="skin"/>), made on first use and made again when the surface changed or the device's bone capacity
    /// differs; null when its bones do not fit a draw (see remarks). It hangs on the surface (shared by the model's
    /// copies) and is disposed with the surface's engine mesh.
    /// </summary>
    public static SkinnedGpuMesh GpuSkinOf(Surface surface, int index, LoadedSkin skin)
    {
        var capacity = Mesh.MaxBonesOnThisDevice;
        var state = surface.GpuSkin;
        if (state is not null && state.Version == surface.Version && state.Capacity == capacity
            && state.Mesh is not { IsDisposed: true })
            return state;
        state?.Dispose();

        var source = surface.Vertices;
        var weights = ArrayPool<BoneWeights>.Shared.Rent(Math.Max(1, source.Length));
        var vertices = ArrayPool<Vertex3D>.Shared.Rent(Math.Max(1, source.Length));
        var indices = ArrayPool<uint>.Shared.Rent(Math.Max(3, surface.Triangles.Length * 3));
        try
        {
            var loaded = index < skin.Surfaces.Count ? skin.Surfaces[index] : null;
            Mesh? mesh = null;
            var n = 0;
            if (TryWeights(source.Length, loaded, skin.InverseBind.Count, capacity, weights, out var needed, surface.BonedVertices))
            {
                for (var i = 0; i < source.Length; i++)
                {
                    ref var v = ref source[i];
                    var argb = v.Argb;
                    vertices[i] = new Vertex3D
                    {
                        Position = v.Coords.ToNumerics(),
                        Normal = v.Normal.ToNumerics(),
                        Color = new Color((byte)(argb >> 16), (byte)(argb >> 8), (byte)argb, (byte)(argb >> 24)),
                        TexCoord0 = new Vector2(v.U0, v.V0),
                        TexCoord1 = new Vector2(v.U1, v.V1),
                    };
                }
                foreach (var t in surface.Triangles)
                {
                    if (!surface.IsValidTriangle(t)) continue;
                    indices[n++] = (uint)t.V0;   // checked by IsValidTriangle
                    indices[n++] = (uint)t.V1;   // checked by IsValidTriangle
                    indices[n++] = (uint)t.V2;   // checked by IsValidTriangle
                }
                mesh = Mesh.CreateSkinned(vertices.AsSpan(0, source.Length), weights.AsSpan(0, source.Length),
                    indices.AsSpan(0, n));
            }
            return surface.GpuSkin = new SkinnedGpuMesh(mesh, surface.Version, capacity, n / 3, needed);
        }
        finally
        {
            ArrayPool<BoneWeights>.Shared.Return(weights);
            ArrayPool<Vertex3D>.Shared.Return(vertices);
            ArrayPool<uint>.Shared.Return(indices);
        }
    }
}

/// <summary>A surface's skinned engine mesh (<see cref="Bones.GpuSkinOf"/>): null <see cref="Mesh"/> when its bones do
/// not fit a draw; <see cref="Bones"/> matrices a draw passes, <see cref="Triangles"/> drawn.</summary>
internal sealed class SkinnedGpuMesh(Mesh? mesh, int version, int capacity, int triangles, int bones) : IDisposable
{
    public Mesh? Mesh { get; } = mesh;
    public int Version { get; } = version;
    public int Capacity { get; } = capacity;
    public int Triangles { get; } = triangles;
    public int Bones { get; } = bones;

    public void Dispose() => Mesh?.Dispose();
}

/// <summary>Draws a skinned model's surfaces (<see cref="DrawItem.Part"/>): the surface's skinned engine mesh with this
/// render's bone matrices, or its ordinary engine mesh when its bones do not fit; the brush as for any surface.</summary>
internal sealed class SkinnedDrawSource : IDrawSource
{
    Matrix4x4[] _bones = [];
    int _count;

    /// <summary>The matrices of the render last built (for tests).</summary>
    internal ReadOnlySpan<Matrix4x4> Matrices => _bones.AsSpan(0, _count);

    /// <summary>This render's bone matrices of <paramref name="model"/> (<see cref="Bones.PoseMatrices"/>).</summary>
    public void Pose(Model model, LoadedSkin skin, RenderCollector collector)
    {
        _count = skin.InverseBind.Count;
        if (_bones.Length < _count) _bones = new Matrix4x4[_count];
        Bones.PoseMatrices(model, skin, collector, _bones.AsSpan(0, _count));
    }

    public void Combine(in DrawItem item, CombinedBrush into) =>
        SurfaceDrawSource.Instance.Combine(item, into);

    public Mesh GetMesh(in DrawItem item, out int triangles)
    {
        if (Skinned(item) is { Mesh: { } mesh } skinned)
        {
            triangles = skinned.Triangles;
            return mesh;
        }
        return SurfaceDrawSource.Instance.GetMesh(item, out triangles);
    }

    /// <summary>The bone matrices the surface's skinned mesh uses (asked after <see cref="GetMesh"/>); none when it is
    /// drawn unskinned.</summary>
    public DrawExtras GetExtras(in DrawItem item) =>
        Skinned(item) is { Mesh: not null } skinned
            ? new DrawExtras(_bones.AsMemory(0, Math.Min(skinned.Bones, _count)), 0)
            : default;

    static SkinnedGpuMesh? Skinned(in DrawItem item)
    {
        var model = item.Model;
        var surface = item.Surface;
        if (model.Mesh.Skin is not { } skin) return null;
        var index = model.Mesh.Surfaces.IndexOf(surface);
        return Bones.GpuSkinOf(surface, index, skin);
    }
}

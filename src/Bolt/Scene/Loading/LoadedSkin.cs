using System.Runtime.CompilerServices;
using Bolt.Scene.Geom;

namespace Bolt.Scene.Loading;

/// <summary>
/// The bones of a skinned model as Blitz3D's <c>.b3d</c> loader leaves them (loader_b3d.cpp <c>readObject</c>,
/// meshloader.cpp <c>addBone</c>/<c>endMesh</c>, meshmodel.cpp <c>createBones</c>): plain data for the task that
/// draws skinned meshes. Attached to the model (<see cref="Of"/>) by <see cref="LoaderB3d"/> when a mesh node ends
/// with bones read, also for <see cref="ModelLoader.LoadAnimated"/>; never for <see cref="ModelLoader.Load"/>.
/// </summary>
/// <remarks>
/// <para><see cref="Bones"/> is the model's animator object list: index 0 is the model itself, then each bone entity
/// (a <see cref="Pivot"/> per BONE chunk) in the order the file's BONE chunks were read since the previous skinned
/// mesh ended. The model's <see cref="LoadedAnimation"/> has the same entities in the same order.</para>
/// <para><see cref="InverseBind"/>: per bone, the inverse of its world transform at the moment the mesh node ended
/// (<c>rep-&gt;bone_tforms[k] = -bones[k]-&gt;getWorldTform()</c>), before the model was attached to its parent and
/// before any animation pose, so it is relative to the model's parent space. A vertex is drawn at
/// <c>sum over its bones of w * (bone render transform * InverseBind[bone]) * coords</c> (normals through the
/// cofactor, then normalized), surface.cpp <c>getMesh(bones)</c>: no bone (B0 = 255) uses bone 0, the model; one bone
/// (B1 = 255) uses that bone unweighted.</para>
/// <para><see cref="Surfaces"/>: one array per surface of the model as loaded (index as <see cref="Model.Surfaces"/>),
/// one <see cref="LoadedVertexBones"/> per vertex of that surface, by vertex index. Later edits of the mesh do not
/// update it.</para>
/// </remarks>
internal sealed class LoadedSkin
{
    static readonly ConditionalWeakTable<Model, LoadedSkin> attached = [];

    public LoadedSkin(IReadOnlyList<Entity> bones, IReadOnlyList<BTransform> inverseBind, IReadOnlyList<LoadedVertexBones[]> surfaces)
    {
        Bones = bones;
        InverseBind = inverseBind;
        Surfaces = surfaces;
    }

    /// <summary>The model itself, then the bone entities (see remarks).</summary>
    public IReadOnlyList<Entity> Bones { get; }

    /// <summary>Per entry of <see cref="Bones"/>, the inverse of its world transform at bind time.</summary>
    public IReadOnlyList<BTransform> InverseBind { get; }

    /// <summary>Per surface, per vertex, the bone numbers and weights (see remarks).</summary>
    public IReadOnlyList<LoadedVertexBones[]> Surfaces { get; }

    /// <summary>The skin attached to <paramref name="model"/> by a loader, or null.</summary>
    public static LoadedSkin? Of(Model model) => attached.TryGetValue(model, out var s) ? s : null;

    /// <summary>Attaches <paramref name="skin"/> to <paramref name="model"/> (replacing any).</summary>
    public static void Attach(Model model, LoadedSkin skin) => attached.AddOrUpdate(model, skin);
}

/// <summary>
/// A vertex's bones as surface.h <c>Vertex</c> stores them: up to four bone numbers (indexes into
/// <see cref="LoadedSkin.Bones"/>, stored in a byte as Blitz3D's <c>unsigned char</c>, so the 256th bone is 0) with
/// their weights, largest weight first (an equal weight read later comes after), 255 ending the list.
/// </summary>
/// <remarks>Weights are divided by the sum of the kept weights (<c>t = 1/sum; w *= t</c> on all four, so unused
/// weights stay 0, and a sum of 0 makes all four NaN). A vertex no bone names has B0 = 255 and zero weights. Blitz3D
/// initialises only B0 to 255 (the other three are uninitialised stack bytes in loader_b3d.cpp's reused vertex); since
/// real Blitz3D draws one-bone vertices correctly they must read 255 there, and that is what this keeps.</remarks>
internal readonly record struct LoadedVertexBones(byte B0, byte B1, byte B2, byte B3, float W0, float W1, float W2, float W3)
{
    /// <summary>The bone number that ends the list.</summary>
    public const byte None = 255;

    /// <summary>No bones.</summary>
    public static readonly LoadedVertexBones Empty = new(None, None, None, None, 0, 0, 0, 0);
}

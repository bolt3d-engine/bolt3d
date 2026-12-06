using System.Numerics;
using Bolt.Scene.Animation;
using Bolt.Scene.Geom;
using Gltf = SharpGLTF.Schema2;

namespace Bolt.Scene.Loading;

/// <summary>
/// glTF skins as the engine's bones: a mesh node that names a skin becomes a model with a <see cref="LoadedSkin"/>,
/// the structure a <c>.b3d</c> model has, drawn by the existing bone shader (<see cref="Bones"/>), and an animator
/// over itself and its joints. One per read (<see cref="GltfLoader.Reading"/>): told of every mesh node as it is
/// built (<see cref="MeshNodeEnded"/>), it finishes them when the whole tree stands (<see cref="TreeBuilt"/>),
/// since a joint may come later in the file than the mesh it bends.
/// </summary>
/// <remarks>
/// <para><b>Bones.</b> Bone 0 is the model itself, bone k the entity of the skin's joint k - 1, in the skin's order.
/// The model gets an <see cref="Animator"/> over that list with one sequence of length 0 and no keys: the drawing
/// code finds a model's bones through its animator, and a copy of the tree gets its own bones that way
/// (<see cref="Entity.Copy"/> remaps an animator's entities once the whole tree is copied). The keys of the file's
/// animations are on the tree root's animator, not here.</para>
/// <para><b>Vertices.</b> <c>JOINTS_0</c> and <c>WEIGHTS_0</c> (both <c>VEC4</c>, checked from their accessors before
/// their values are asked for, as the loader's other attributes) give a vertex up to four joints. Slots of weight 0
/// are dropped, their joint numbers not looked at; the rest are put largest weight first (equal weights in the
/// file's order) and divided by their sum. A vertex left with none, and every vertex of a primitive that lacks
/// either attribute, has no bone (<see cref="LoadedVertexBones.Empty"/>) and follows the model. Further sets
/// (<c>JOINTS_1</c>) are not read.</para>
/// <para><b>Where the vertices are stored.</b> glTF places a skinned mesh by its joints alone and ignores the mesh
/// node's own transform; the engine's box, picks and <c>LoadMesh</c> use the stored vertices placed by the model.
/// So with M the model's world transform in the rest pose (from the entities, when the tree stands), every stored
/// vertex v becomes M^-1 v and every inverse bind matrix B becomes B M: bone x inverse bind x vertex is unchanged,
/// and the model's own transform puts the stored mesh where the file's vertices are, which is the bind pose for a
/// file whose inverse bind matrices are the inverses of its joints' rest transforms. A normal n becomes M^T n (the
/// inverse transpose of M^-1), made of length one again: M applied back gives n, by the renderer's inverse
/// transpose as it is and by the cofactor matrix of <c>LoadMesh</c> (<see cref="MeshCollapse"/>) with the sign the
/// loader has already given the normals of a mirrored node for that read. Bone 0's inverse bind is the identity. A
/// transform that cannot be inverted (a scale of 0) leaves vertices, normals, winding and inverse binds as read.
/// A skin without inverse bind matrices has the identity for each joint.</para>
/// <para><b>Which side the faces show.</b> The loader winds an unskinned mesh for its node: once more round under a
/// node whose world transform mirrors, because that transform places the vertices. The vertices of a skinned mesh
/// are placed by its joints, so it is the bind matrices that decide (joint rest world x inverse bind, the same in
/// every joint of an ordinary skin): a surface is wound once more round when more of its vertices' weight is on
/// bones whose bind matrix mirrors than on those whose does not, so that its faces show the side the file means in
/// the rest pose; the mesh node's own mirror counts for nothing. Decided once, at load: a joint mirrored later by
/// an animation turns its faces inside out, as in the other formats. A surface that is never drawn with its bones
/// (it names a bone past <see cref="Mesh.MaxBones"/>), a mesh loaded without its skin and <c>LoadMesh</c> show the
/// stored vertices placed by the model, which are the file's own vertices: never wound for a mirror. A file whose
/// bind matrices mirror therefore cannot have such a surface the right way round both ways; drawn without bones it
/// is not in its bind pose either. Nor can a device with fewer bone matrices than a surface needs be known here
/// (<see cref="Mesh.MaxBonesOnThisDevice"/>).</para>
/// <para><b>Limits.</b> A vertex names a bone in a byte, 255 meaning none, so a skin of more than
/// <see cref="GltfLimits.MaxSkinJoints"/> joints is not loaded: the mesh loads without bones, where its bind pose
/// is, with one sentence (<see cref="GltfLoader.Reading.Report"/>). So does a mesh whose skin names a joint that is
/// no node of the scene (it has no entity). A skin of more joints than the <see cref="Mesh.MaxBones"/> - 1 a draw
/// passes is loaded, with one sentence: its surfaces that use a later joint are drawn without bones, as an
/// oversized <c>.b3d</c> is.</para>
/// <para><b>Refused</b> (the file gives null): a weight that is negative or not a finite number, or weights whose
/// sum is not; a joint number with a weight that is not one of the skin's joints; <c>JOINTS_0</c> or
/// <c>WEIGHTS_0</c> of another type than <c>VEC4</c> or with another count than the primitive's vertices; inverse
/// bind matrices that are not <c>MAT4</c>, are fewer than the joints or hold a number that is not finite; and what
/// makes the library throw (a skin or joint that is no part of the file).</para>
/// <para><b><c>LoadMesh</c></b> (<see cref="LoadHints.Collapse"/>) attaches no skin and no animator and says
/// nothing of oversized skins; the vertices are checked and moved all the same, so the collapsed mesh is in the
/// bind pose and both commands refuse the same files.</para>
/// </remarks>
internal sealed class GltfSkins(GltfLoader.Reading reading)
{
    /// <summary>No skin was found with this problem.</summary>
    const int None = -1;

    /// <summary>A skin of the file, read once: its index, how many joints it has, their node numbers (null when
    /// there are more than <see cref="GltfLimits.MaxSkinJoints"/>: not loaded) and its inverse bind matrices as
    /// the file gives them, one per joint (null: none in the file, the identity for each).</summary>
    sealed record SkinRead(int Index, int JointCount, int[]? Joints, Matrix4x4[]? InverseBind);

    /// <summary>A skinned mesh node waiting for the tree: its model, its skin, and the bones of every vertex of
    /// every surface (null when the skin is not loaded).</summary>
    readonly record struct Pending(Model Model, SkinRead Skin, LoadedVertexBones[][]? Surfaces);

    readonly bool _collapse = (reading.Context.Hints & LoadHints.Collapse) != 0;
    readonly Dictionary<int, SkinRead> _skins = [];
    readonly List<Pending> _pending = [];
    // the first skin with each problem that is said once for the file
    int _tooManyToLoad = None, _tooManyToDraw = None, _jointOutsideScene = None;

    /// <summary>A mesh node has been built into <paramref name="model"/> (see
    /// <see cref="GltfLoader.Reading.MeshNodeEnded"/> for the arguments). With a skin, the bones of its vertices are
    /// read and checked here and the node is kept for <see cref="TreeBuilt"/>.</summary>
    public void MeshNodeEnded(Model model, Gltf.Node node, List<(Surface Surface, int Source)> placed,
        List<GltfLoader.VertexRange> vertices)
    {
        if (GltfLoader.FromLibrary(() => node.Skin) is not { } skin)
            return;
        var read = SkinOf(skin);
        _pending.Add(new Pending(model, read,
            read.Joints is null ? null : SurfaceBones(model, placed, BuilderBones(vertices, read.JointCount))));
    }

    /// <summary>The whole tree stands: every skinned mesh node gets its bones, and its vertices their place (see
    /// the class remarks).</summary>
    public void TreeBuilt()
    {
        foreach (var pending in _pending)
            Finish(pending);
        _pending.Clear();
        if (_collapse)
            return;
        if (_tooManyToLoad != None)
            reading.Report($"skin {_tooManyToLoad} has {_skins[_tooManyToLoad].JointCount} joints, more than the "
                + $"{GltfLimits.MaxSkinJoints} a model can have: its mesh is loaded without bones, in its bind pose");
        if (_jointOutsideScene != None)
            reading.Report($"skin {_jointOutsideScene} names a joint that is no node of the scene: its mesh is loaded "
                + "without bones, in its bind pose");
        if (_tooManyToDraw != None)
            reading.Report($"skin {_tooManyToDraw} has {_skins[_tooManyToDraw].JointCount} joints, more than the "
                + $"{Mesh.MaxBones - 1} a model is drawn with: a surface that uses a later joint is drawn without bones, "
                + "in its bind pose");
    }

    // ---------------------------------------------------------------- the skin

    SkinRead SkinOf(Gltf.Skin skin)
    {
        var (index, count) = GltfLoader.FromLibrary(() => (skin.LogicalIndex, skin.JointsCount));
        if (_skins.TryGetValue(index, out var read))
            return read;
        if (count > GltfLimits.MaxSkinJoints)
        {
            // only counted: neither the joints nor the matrices are asked for
            read = new SkinRead(index, count, null, null);
        }
        else
        {
            var joints = GltfLoader.FromLibrary(() =>
            {
                var list = skin.Joints;
                var numbers = new int[count];
                for (var k = 0; k < count; k++) numbers[k] = list[k].LogicalIndex;
                return numbers;
            });
            read = new SkinRead(index, count, joints, InverseBindOf(skin, index, count));
        }
        _skins.Add(index, read);
        return read;
    }

    /// <summary>The first <paramref name="count"/> inverse bind matrices of <paramref name="skin"/> as the file
    /// gives them, null when it has none; their type and count are checked from the accessor before its values are
    /// asked for.</summary>
    static Matrix4x4[]? InverseBindOf(Gltf.Skin skin, int index, int count)
    {
        if (GltfLoader.FromLibrary(skin.GetInverseBindMatricesAccessor) is not { } accessor)
            return null;
        var (type, stated) = GltfLoader.FromLibrary(() => (accessor.Dimensions, accessor.Count));
        if (type != Gltf.DimensionType.MAT4)
            throw new GltfLoader.Refused($"the inverse bind matrices of skin {index} are of type {type}, not matrices");
        if (stated < count)
            throw new GltfLoader.Refused($"skin {index} has {stated} inverse bind matrices for {count} joints");
        var (matrices, held) = GltfLoader.FromLibrary(() =>
        {
            var values = accessor.AsMatrix4x4Array();
            var copy = new Matrix4x4[Math.Min(count, values.Count)];
            for (var k = 0; k < copy.Length; k++) copy[k] = values[k];
            return (copy, values.Count);
        });
        if (held != stated)
            throw new GltfLoader.Refused($"the inverse bind matrices accessor of skin {index} says {stated} values, "
                + $"but the file holds {held}");
        for (var k = 0; k < count; k++)
            if (!GltfLoader.Reading.IsFinite(matrices[k]))
                throw new GltfLoader.Refused($"inverse bind matrix {k} of skin {index} is not finite numbers");
        return matrices;
    }

    // ---------------------------------------------------------------- the vertices' bones

    /// <summary>The bones of every vertex the mesh node's builder was given, by its index there, for a skin of
    /// <paramref name="jointCount"/> joints.</summary>
    static LoadedVertexBones[] BuilderBones(List<GltfLoader.VertexRange> vertices, int jointCount)
    {
        var total = 0;
        foreach (var range in vertices) total = Math.Max(total, range.First + range.Count);
        var bones = new LoadedVertexBones[total];
        Array.Fill(bones, LoadedVertexBones.Empty);
        foreach (var range in vertices)
        {
            if (GltfLoader.FromLibrary(() => ReadInfluences(range.Primitive, range.Count)) is not var (joints, weights))
                continue;   // a primitive without joints: its vertices follow the model
            for (var i = 0; i < range.Count; i++)
                bones[range.First + i] = BonesOf(joints[i], weights[i], jointCount, i);
        }
        return bones;
    }

    /// <summary>The primitive's <c>JOINTS_0</c> and <c>WEIGHTS_0</c>, copied out of the library, null when it lacks
    /// either: types and counts first, from the accessors' own numbers, then the values.</summary>
    static (Vector4[] Joints, Vector4[] Weights)? ReadInfluences(Gltf.MeshPrimitive primitive, int count)
    {
        var jointAccessor = GltfLoader.Reading.Attribute(primitive, GltfNames.Joints0, count, Gltf.DimensionType.VEC4);
        var weightAccessor = GltfLoader.Reading.Attribute(primitive, GltfNames.Weights0, count, Gltf.DimensionType.VEC4);
        if (jointAccessor is null || weightAccessor is null)
            return null;
        var joints = GltfLoader.Reading.Values(jointAccessor.AsVector4Array(), count, GltfNames.Joints0);
        var weights = GltfLoader.Reading.Values(weightAccessor.AsVector4Array(), count, GltfNames.Weights0);
        var (jointsCopy, weightsCopy) = (new Vector4[count], new Vector4[count]);
        for (var i = 0; i < count; i++)
        {
            jointsCopy[i] = joints[i];
            weightsCopy[i] = weights[i];
        }
        return (jointsCopy, weightsCopy);
    }

    /// <summary>One vertex's bones from its four joints and weights (see the class remarks, "Vertices"); bone
    /// number = joint number + 1.</summary>
    static LoadedVertexBones BonesOf(Vector4 joints, Vector4 weights, int jointCount, int vertex)
    {
        const int Slots = 4;
        Span<byte> bones = [LoadedVertexBones.None, LoadedVertexBones.None, LoadedVertexBones.None, LoadedVertexBones.None];
        Span<float> kept = [0, 0, 0, 0];
        var count = 0;
        float sum = 0;
        for (var slot = 0; slot < Slots; slot++)
        {
            var weight = weights[slot];
            if (!(weight >= 0) || !float.IsFinite(weight))
                throw new GltfLoader.Refused($"vertex {vertex} of a primitive has a weight that is negative or not a finite number");
            if (weight == 0)
                continue;
            var joint = joints[slot];
            if (!(joint >= 0 && joint < jointCount) || joint != MathF.Floor(joint))
                throw new GltfLoader.Refused($"vertex {vertex} of a primitive names joint {joint}, which is not one of its "
                    + $"skin's {jointCount} joints");
            // kept in order: larger weights first, an equal one after those before it
            var at = count++;
            for (; at > 0 && kept[at - 1] < weight; at--)
            {
                kept[at] = kept[at - 1];
                bones[at] = bones[at - 1];
            }
            kept[at] = weight;
            bones[at] = (byte)((int)joint + 1);   // at most MaxSkinJoints, below None
            sum += weight;
        }
        if (count == 0)
            return LoadedVertexBones.Empty;
        if (!float.IsFinite(sum))
            throw new GltfLoader.Refused($"vertex {vertex} of a primitive has weights whose sum is not a finite number");
        return new LoadedVertexBones(bones[0], bones[1], bones[2], bones[3], kept[0] / sum, kept[1] / sum, kept[2] / sum, kept[3] / sum);
    }

    /// <summary>The bones of every vertex of every surface of <paramref name="model"/>, from those of the builder's
    /// vertices: <paramref name="placed"/> lists the vertices copied into the surfaces in the order they were added,
    /// with the index each had in the builder (as <see cref="LoaderB3d"/> maps them).</summary>
    static LoadedVertexBones[][] SurfaceBones(Model model, List<(Surface Surface, int Source)> placed, LoadedVertexBones[] ofBuilder)
    {
        var surfaces = model.Surfaces;
        var result = new LoadedVertexBones[surfaces.Count][];
        var index = new Dictionary<Surface, int>(ReferenceEqualityComparer.Instance);
        for (var s = 0; s < surfaces.Count; s++)
        {
            result[s] = new LoadedVertexBones[surfaces[s].VertexCount];
            Array.Fill(result[s], LoadedVertexBones.Empty);
            index.Add(surfaces[s], s);
        }
        var next = new int[surfaces.Count];
        foreach (var (surface, source) in placed)
        {
            var s = index[surface];
            result[s][next[s]++] = ofBuilder[source];
        }
        return result;
    }

    // ---------------------------------------------------------------- when the tree stands

    /// <summary>Gives one skinned mesh node its place and its bones (see the class remarks).</summary>
    void Finish(in Pending pending)
    {
        var model = pending.Model;
        var skin = pending.Skin;
        var bones = BonesOf(model, skin);
        var attach = bones is not null && !_collapse;

        var world = model.WorldTform;
        var toModel = world.Inverse();
        var determinant = world.M.Determinant();
        var movable = determinant != 0 && float.IsFinite(determinant) && IsFinite(world) && IsFinite(toModel);

        List<BTransform>? inverseBind = null;
        bool[]? mirrors = null;
        if (bones is not null)
        {
            // bone 0, the model: stored vertices are in its space, and it mirrors nothing
            inverseBind = new List<BTransform>(bones.Count) { BTransform.Identity };
            mirrors = new bool[bones.Count];
            for (var k = 1; k < bones.Count; k++)
            {
                var ofFile = skin.InverseBind is null ? BTransform.Identity : GltfSpace.Matrix(skin.InverseBind[k - 1]);
                inverseBind.Add(movable ? ofFile * world : ofFile);
                mirrors[k] = (bones[k].WorldTform * ofFile).M.Determinant() < 0;
            }
        }

        if (movable)
        {
            Move(model, toModel, world.M.Transposed());
            // the loader wound the triangles for the node's own mirror (a negative determinant); what is wanted
            // is the mirror of what places each surface's vertices
            var surfaces = model.Surfaces;
            for (var s = 0; s < surfaces.Count; s++)
                if ((determinant < 0) != (attach && PlacedMirrored(pending.Surfaces![s], mirrors!)))
                    TurnOver(surfaces[s]);
        }

        if (!attach)
            return;
        LoadedSkin.Attach(model, new LoadedSkin(bones!, inverseBind!, pending.Surfaces!));
        model.Animator = new Animator(bones!, 0);
        if (skin.JointCount > Mesh.MaxBones - 1 && _tooManyToDraw == None)
            _tooManyToDraw = skin.Index;
    }

    /// <summary>The model, then the entity of every joint of <paramref name="skin"/>; null, with the reason noted
    /// for the file's sentence, when the skin is not loaded: too many joints, or a joint outside the scene.</summary>
    List<Entity>? BonesOf(Model model, SkinRead skin)
    {
        if (skin.Joints is null)
        {
            if (_tooManyToLoad == None) _tooManyToLoad = skin.Index;
            return null;
        }
        var bones = new List<Entity>(skin.Joints.Length + 1) { model };
        foreach (var joint in skin.Joints)
        {
            if (!reading.EntityOfNode.TryGetValue(joint, out var entity))
            {
                if (_jointOutsideScene == None) _jointOutsideScene = skin.Index;
                return null;
            }
            bones.Add(entity);
        }
        return bones;
    }

    static bool IsFinite(BTransform t) => GltfLoader.Reading.IsFinite(t.ToNumerics());

    /// <summary>Every stored vertex of <paramref name="model"/> by <paramref name="toModel"/>, its normal by
    /// <paramref name="normals"/> (the inverse transpose of <paramref name="toModel"/>'s matrix) and made of length
    /// one again; a normal of length zero stays.</summary>
    static void Move(Model model, BTransform toModel, BMatrix normals)
    {
        foreach (var surface in model.Mesh.Surfaces)
        {
            var stored = surface.Vertices;
            for (var j = 0; j < stored.Length; j++)
            {
                var normal = normals * stored[j].Normal;
                var length = normal.Length();
                surface.SetCoordsAndNormal(j, toModel * stored[j].Coords, length > 0 && float.IsFinite(length) ? normal / length : stored[j].Normal);
            }
        }
    }

    /// <summary>Whether what places a surface's vertices in the rest pose mirrors them, when it is drawn with its
    /// bones: more of their weight is on bones whose bind matrix mirrors (<paramref name="mirrors"/>, by bone
    /// number) than on the others. False for a surface that is never drawn with its bones because it names one past
    /// <see cref="Mesh.MaxBones"/>: the model alone places it.</summary>
    static bool PlacedMirrored(LoadedVertexBones[] vertices, bool[] mirrors)
    {
        float mirrored = 0, plain = 0;
        foreach (var vertex in vertices)
        {
            var w = Bones.WeightsOf(vertex);   // as it is drawn: no bone is bone 0 in full
            foreach (var (bone, weight) in (ReadOnlySpan<(byte, float)>)[(w.B0, w.W0), (w.B1, w.W1), (w.B2, w.W2), (w.B3, w.W3)])
            {
                if (weight == 0)
                    continue;
                if (bone >= Mesh.MaxBones)
                    return false;
                if (mirrors[bone]) mirrored += weight;
                else plain += weight;
            }
        }
        return mirrored > plain;
    }

    /// <summary>Every triangle of <paramref name="surface"/> the other way round.</summary>
    static void TurnOver(Surface surface)
    {
        var triangles = surface.Triangles;
        for (var j = 0; j < triangles.Length; j++)
        {
            var t = triangles[j];
            surface.SetRawTriangle(j, new Surface.Triangle(t.V0, t.V2, t.V1));
        }
    }
}

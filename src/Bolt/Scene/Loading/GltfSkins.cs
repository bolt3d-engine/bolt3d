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
/// node's own transform; the engine's box, culling, picks and <c>LoadMesh</c> use the stored vertices placed by the
/// model. So the stored mesh is made the file's rest shape, seen from the model. With M the model's world transform
/// in the rest pose and G_k = joint k's rest world transform x its inverse bind matrix (both from the entities, when
/// the tree stands; G of bone 0, the model, is the identity), a vertex v of the file is drawn at the weighted sum of
/// G_k v. Real exports often keep a mesh transform in the inverse bind matrices (an armature scaled 0.01 with a mesh
/// scaled 100), so G is not the identity.
/// <list type="bullet">
/// <item><c>LoadMesh</c> (<see cref="LoadHints.Collapse"/>): exact. Every stored vertex is M^-1 x (the sum of
/// w_k G_k) v, which <see cref="MeshCollapse"/> puts back with M: the rest shape of any file.</item>
/// <item><c>LoadAnimMesh</c>, the G_k of every joint the mesh's vertices use equal (within
/// <see cref="SameBindTolerance"/>, the linear parts and the translations each on its own scale) and that common
/// matrix C invertible: every stored
/// vertex with a bone is M^-1 C v, and inverse bind k becomes B_k C^-1 M, so bone x inverse bind x vertex is what
/// the file says and the model's own transform puts the stored mesh in the rest shape.</item>
/// <item><c>LoadAnimMesh</c> otherwise (the file's rest pose is not its bind pose): every stored vertex is M^-1 v
/// and inverse bind k is B_k M. It is drawn as the file says; the stored mesh is the file's vertices as they are,
/// so its box is only near what is drawn, and one sentence says so.</item>
/// </list>
/// A vertex without a bone is M^-1 v in each case (the model places it where the file has it), and so is every
/// vertex of a mesh whose skin is not loaded (see "Limits"). Bone 0's inverse bind is the identity. A normal is
/// turned by the inverse transpose of what its vertex was moved by and made of length one again, so that M applied
/// back gives the normal of the rest shape: by the renderer's inverse transpose as it is, and by the cofactor matrix
/// of <c>LoadMesh</c> with the sign the loader has already given the normals of a mirrored node for that read. A
/// model transform that cannot be inverted (a scale of 0) leaves vertices, normals, winding and inverse binds as
/// read. A skin without inverse bind matrices has the identity for each joint.</para>
/// <para><b>Which side the faces show.</b> The loader winds an unskinned mesh for its node: once more round under a
/// node whose world transform mirrors, because that transform places the vertices. A skinned mesh is placed by its
/// joints, so the mesh node's own mirror counts for nothing: a surface is wound once more round when what its
/// vertices were stored through (the blended G_k, or C; nothing for a vertex without a bone) mirrors for more of
/// them than not. The stored mesh placed by the model then shows the side the file means, and so does the mesh
/// drawn with its bones at rest, which is the same shape. Where the rest pose is not the bind pose and the stored
/// vertices are the file's own, a surface is wound for how it is drawn with its bones (more of its vertices' weight
/// on bones whose G mirrors than not), unless it is never drawn so (it names a bone past
/// <see cref="Mesh.MaxBones"/>): then for the file's vertices as they are. Decided once, at load: a joint mirrored
/// later by an animation turns its faces inside out, as in the other formats.</para>
/// <para><b>Limits.</b> A vertex names a bone in a byte, 255 meaning none, so a skin of more than
/// <see cref="GltfLimits.MaxSkinJoints"/> joints is not loaded: the mesh loads without bones, its vertices where
/// the file has them, with one sentence (<see cref="ReportProblems"/>, given only when the read succeeds). So does
/// a mesh whose skin names a joint that is no node of the scene (it has no entity). A skin of more joints than the
/// <see cref="Mesh.MaxBones"/> - 1 a draw passes is loaded, with one sentence: its surfaces that use a later joint
/// are drawn without bones, as an oversized <c>.b3d</c> is.</para>
/// <para><b>Refused</b> (the file gives null): a weight that is negative or not a finite number, or weights whose
/// sum is not; a joint number with a weight that is not one of the skin's joints; <c>JOINTS_0</c> or
/// <c>WEIGHTS_0</c> of another type than <c>VEC4</c> or with another count than the primitive's vertices; inverse
/// bind matrices that are not <c>MAT4</c>, are fewer than the joints, more than
/// <see cref="GltfLimits.MaxInverseBindMatrices"/> (an accessor without bytes behind it is allocated from its count
/// alone) or hold a number that is not finite; a rest shape that is not finite numbers (a vertex whose blended G_k,
/// or its place through it, is not: finite inverse binds near the largest float times a joint's scale), or a stored
/// vertex that is not; and what makes the library throw (a skin or joint that is no part of the file).</para>
/// <para><b><c>LoadMesh</c></b> (<see cref="LoadHints.Collapse"/>) attaches no skin and no animator and says
/// nothing of oversized skins; the vertices are checked all the same, so both commands refuse the same files.</para>
/// </remarks>
internal sealed class GltfSkins(GltfLoader.Reading reading)
{
    /// <summary>No skin was found with this problem.</summary>
    const int None = -1;

    /// <summary>How far two joints' bind matrices (joint rest world x inverse bind) may differ and still count as
    /// one: their linear parts as a part of the largest number of the linear part, their translations as a part of
    /// the largest number of the whole matrix (<see cref="CommonBind"/>). Well above what single precision loses down
    /// a chain of joints. What is taken for one only decides where the stored mesh is, never how it is drawn.</summary>
    const float SameBindTolerance = 1e-3f;

    /// <summary>A skin of the file, read once: its index, how many joints it has, their node numbers (null when
    /// there are more than <see cref="GltfLimits.MaxSkinJoints"/>: not loaded) and its inverse bind matrices as
    /// the file gives them, one per joint (null: none in the file, the identity for each).</summary>
    sealed record SkinRead(int Index, int JointCount, int[]? Joints, Matrix4x4[]? InverseBind);

    /// <summary>A skinned mesh node waiting for the tree: its model, whether the loader wound its triangles for a
    /// mirroring node, its skin, and the bones of every vertex of every surface (null when the skin is not
    /// loaded).</summary>
    readonly record struct Pending(Model Model, bool Mirrored, SkinRead Skin, LoadedVertexBones[][]? Surfaces);

    readonly bool _collapse = (reading.Context.Hints & LoadHints.Collapse) != 0;
    readonly Dictionary<int, SkinRead> _skins = [];
    readonly List<Pending> _pending = [];
    // the first skin with each problem that is said once for the file
    int _tooManyToLoad = None, _tooManyToDraw = None, _jointOutsideScene = None, _restNotBind = None;

    /// <summary>A mesh node has been built into <paramref name="model"/> (see
    /// <see cref="GltfLoader.Reading.MeshNodeEnded"/> for the arguments). With a skin, the bones of its vertices are
    /// read and checked here and the node is kept for <see cref="TreeBuilt"/>.</summary>
    public void MeshNodeEnded(Model model, Gltf.Node node, bool mirrored, List<(Surface Surface, int Source)> placed,
        List<GltfLoader.VertexRange> vertices)
    {
        if (GltfLoader.FromLibrary(() => node.Skin) is not { } skin)
            return;
        var read = SkinOf(skin);
        _pending.Add(new Pending(model, mirrored, read,
            read.Joints is null ? null : SurfaceBones(model, placed, BuilderBones(vertices, read.JointCount))));
    }

    /// <summary>The whole tree stands: every skinned mesh node gets its bones, and its vertices their place (see
    /// the class remarks).</summary>
    public void TreeBuilt()
    {
        foreach (var pending in _pending)
            Finish(pending);
        _pending.Clear();
    }

    /// <summary>Says what was found about the skins, a sentence a problem, through
    /// <see cref="GltfLoader.Reading.Report"/>: called only when the read succeeds, so that a refused file has one
    /// sentence (as the materials' are held, <see cref="GltfMaterials.ReportProblems"/>).</summary>
    public void ReportProblems()
    {
        if (_collapse)
            return;
        if (_tooManyToLoad != None)
            reading.Report($"skin {_tooManyToLoad} has {_skins[_tooManyToLoad].JointCount} joints, more than the "
                + $"{GltfLimits.MaxSkinJoints} a model can have: its mesh is loaded without bones, its vertices as the file has them");
        if (_jointOutsideScene != None)
            reading.Report($"skin {_jointOutsideScene} names a joint that is no node of the scene: its mesh is loaded "
                + "without bones, its vertices as the file has them");
        if (_restNotBind != None)
            reading.Report($"the rest pose of skin {_restNotBind} is not its bind pose (its joints' bind matrices differ, or "
                + "cannot be inverted): its mesh is drawn as the file says, but its box, culling and picks use the file's "
                + "vertices as they are, which is only near that shape");
        if (_tooManyToDraw != None)
            reading.Report($"skin {_tooManyToDraw} has {_skins[_tooManyToDraw].JointCount} joints, more than the "
                + $"{Mesh.MaxBones - 1} a model is drawn with: a surface that uses a later joint is drawn without bones, "
                + "in its rest shape");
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
        if (stated > GltfLimits.MaxInverseBindMatrices)
            throw new GltfLoader.Refused($"the inverse bind matrices accessor of skin {index} says {stated} values, more "
                + $"than the {GltfLimits.MaxInverseBindMatrices} read");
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

        // per bone: the inverse bind matrix in the engine's space, and G = rest world x inverse bind
        BTransform[]? ofFile = null, bind = null;
        if (bones is not null)
        {
            ofFile = new BTransform[bones.Count];
            bind = new BTransform[bones.Count];
            ofFile[0] = bind[0] = BTransform.Identity;   // the model: stored vertices are in its space
            for (var k = 1; k < bones.Count; k++)
            {
                ofFile[k] = skin.InverseBind is null ? BTransform.Identity : GltfSpace.Matrix(skin.InverseBind[k - 1]);
                bind[k] = bones[k].WorldTform * ofFile[k];
            }
        }

        if (bones is not null)
            CheckRestShape(model, pending.Surfaces!, bind!, skin.Index);

        var world = model.WorldTform;
        var toModel = world.Inverse();
        if (!Invertible(world, toModel))
        {
            if (attach) Attach(model, skin, bones!, ofFile!, pending.Surfaces!);   // all as read
            return;
        }

        // what each vertex with a bone is stored through (null: nothing), and each bone's inverse bind
        Func<LoadedVertexBones, BTransform>? shape = null;
        var inverseBind = ofFile;
        var restIsBind = true;
        if (bones is not null && _collapse)
        {
            shape = vertex => Blend(vertex, bind!);
        }
        else if (bones is not null)
        {
            inverseBind = new BTransform[bones.Count];
            inverseBind[0] = BTransform.Identity;
            BTransform fromCommon = default;
            restIsBind = CommonBind(pending.Surfaces!, bind!, out var common) && Invertible(common, fromCommon = common.Inverse());
            if (restIsBind)
                shape = _ => common;
            else if (_restNotBind == None)
                _restNotBind = skin.Index;
            for (var k = 1; k < bones.Count; k++)
                inverseBind[k] = restIsBind ? ofFile![k] * fromCommon * world : ofFile![k] * world;
        }

        var normals = world.M.Transposed();
        var surfaces = model.Surfaces;
        for (var s = 0; s < surfaces.Count; s++)
        {
            var mirrored = Place(surfaces[s], toModel, normals, shape is null ? null : pending.Surfaces![s], shape);
            if (!restIsBind)
                mirrored = DrawnMirrored(pending.Surfaces![s], bind!);
            // the loader wound the triangles for the node's own mirror; what counts is the mirror of what places them
            if (pending.Mirrored != mirrored)
                TurnOver(surfaces[s]);
        }
        if (attach)
            Attach(model, skin, bones!, inverseBind!, pending.Surfaces!);
    }

    void Attach(Model model, SkinRead skin, List<Entity> bones, BTransform[] inverseBind, LoadedVertexBones[][] surfaces)
    {
        LoadedSkin.Attach(model, new LoadedSkin(bones, inverseBind, surfaces));
        model.Animator = new Animator(bones, 0);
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

    static bool IsFinite(BVector v) => float.IsFinite(v.X) && float.IsFinite(v.Y) && float.IsFinite(v.Z);

    /// <summary>Refuses the file when the rest shape of a skinned mesh is not finite numbers: a vertex with a bone
    /// whose blended bind matrix (<see cref="Blend"/> of <paramref name="bind"/>), or its place through it, is not.
    /// Finite inverse bind matrices can still do that (an entry near the largest float times a joint's scale). Checked
    /// for both reads, so that <c>LoadMesh</c>, which stores that shape, and <c>LoadAnimMesh</c>, which draws it,
    /// refuse the same files.</summary>
    static void CheckRestShape(Model model, LoadedVertexBones[][] bones, BTransform[] bind, int skin)
    {
        var surfaces = model.Surfaces;
        for (var s = 0; s < surfaces.Count; s++)
        {
            var stored = surfaces[s].Vertices;
            for (var j = 0; j < stored.Length; j++)
            {
                if (bones[s][j].B0 == LoadedVertexBones.None)
                    continue;
                var through = Blend(bones[s][j], bind);
                if (!IsFinite(through))
                    throw new GltfLoader.Refused($"a vertex of the mesh of skin {skin} has a bind matrix that is not finite "
                        + "numbers (its joints' world and inverse bind matrices are too large)");
                if (!IsFinite(through * stored[j].Coords))
                    throw new GltfLoader.Refused($"a vertex of the mesh of skin {skin} has a rest shape position that is not "
                        + "finite numbers (its joints' world and inverse bind matrices are too large)");
            }
        }
    }

    /// <summary>Whether <paramref name="inverse"/> is a usable inverse of <paramref name="t"/>.</summary>
    static bool Invertible(BTransform t, BTransform inverse)
    {
        var determinant = t.M.Determinant();
        return determinant != 0 && float.IsFinite(determinant) && IsFinite(t) && IsFinite(inverse);
    }

    /// <summary>The largest number in <paramref name="vectors"/>, sign aside (not a number when one of them is
    /// not).</summary>
    static float Largest(ReadOnlySpan<BVector> vectors)
    {
        float largest = 0;
        foreach (var v in vectors)
            largest = MathF.Max(largest, MathF.Max(MathF.Abs(v.X), MathF.Max(MathF.Abs(v.Y), MathF.Abs(v.Z))));
        return largest;
    }

    /// <summary>The largest number of <paramref name="m"/>, sign aside.</summary>
    static float Largest(BMatrix m) => Largest([m.I, m.J, m.K]);

    /// <summary>The largest number of <paramref name="t"/>, its matrix and its translation, sign aside.</summary>
    static float Largest(BTransform t) => Largest([t.M.I, t.M.J, t.M.K, t.V]);

    /// <summary>Whether the bind matrices (<paramref name="bind"/>, by bone number) of all the joints the vertices
    /// use with a weight are one matrix, within <see cref="SameBindTolerance"/>: the linear parts differ by no more
    /// than that part of the common linear part's largest number, and the translations by no more than that part of
    /// the common matrix's largest number, translation included (each on its own scale, so that a large translation
    /// cannot hide linear parts that differ). <paramref name="common"/> is then that matrix (the first such joint's;
    /// the identity when no vertex has a bone).</summary>
    static bool CommonBind(LoadedVertexBones[][] surfaces, BTransform[] bind, out BTransform common)
    {
        var used = new bool[bind.Length];
        foreach (var surface in surfaces)
            foreach (var vertex in surface)
            {
                var w = Bones.WeightsOf(vertex);   // as it is drawn: a slot of weight 0 names bone 0
                used[w.B0] = used[w.B1] = used[w.B2] = used[w.B3] = true;
            }
        common = BTransform.Identity;
        var found = false;
        for (var k = 1; k < bind.Length; k++)
        {
            if (!used[k])
                continue;
            if (!found)
            {
                (common, found) = (bind[k], true);
                continue;
            }
            var linear = new BMatrix(bind[k].M.I - common.M.I, bind[k].M.J - common.M.J, bind[k].M.K - common.M.K);
            if (!(Largest(linear) <= SameBindTolerance * Largest(common.M))
                || !(Largest([bind[k].V - common.V]) <= SameBindTolerance * Largest(common)))
                return false;
        }
        return true;
    }

    /// <summary>What a vertex is drawn through in the rest pose: the sum of its bones' bind matrices
    /// (<paramref name="bind"/>, by bone number) by their weights.</summary>
    static BTransform Blend(LoadedVertexBones vertex, BTransform[] bind)
    {
        var w = Bones.WeightsOf(vertex);
        if (w.W0 == 1)
            return bind[w.B0];   // one bone: exactly its matrix
        var sum = new BTransform(new BMatrix(default, default, default), default);
        foreach (var (bone, weight) in (ReadOnlySpan<(byte, float)>)[(w.B0, w.W0), (w.B1, w.W1), (w.B2, w.W2), (w.B3, w.W3)])
        {
            if (weight == 0)
                continue;
            var b = bind[bone];
            sum = new BTransform(new BMatrix(sum.M.I + b.M.I * weight, sum.M.J + b.M.J * weight, sum.M.K + b.M.K * weight),
                sum.V + b.V * weight);
        }
        return sum;
    }

    /// <summary>Stores every vertex of <paramref name="surface"/> anew: a vertex with a bone first through
    /// <paramref name="shape"/> of its bones (<paramref name="bones"/>, by vertex; both null: no vertex is), then
    /// every vertex by <paramref name="toModel"/>; its normal by the inverse transpose of the same
    /// (<paramref name="modelNormals"/> is that of <paramref name="toModel"/>'s matrix) and made of length one again,
    /// a normal of length zero staying as it is. True when <paramref name="shape"/> mirrored more vertices than
    /// not.</summary>
    static bool Place(Surface surface, BTransform toModel, BMatrix modelNormals, LoadedVertexBones[]? bones,
        Func<LoadedVertexBones, BTransform>? shape)
    {
        var stored = surface.Vertices;
        var mirrored = 0;
        for (var j = 0; j < stored.Length; j++)
        {
            var (coords, normal) = (stored[j].Coords, stored[j].Normal);
            if (shape is not null && bones![j].B0 != LoadedVertexBones.None)
            {
                var through = shape(bones[j]);
                coords = through * coords;
                // the inverse transpose is the cofactor matrix over the determinant: only its sign matters here
                var determinant = through.M.Determinant();
                if (determinant != 0 && float.IsFinite(determinant))
                    normal = through.M.Cofactor() * normal;
                if (determinant < 0)
                {
                    normal = -normal;
                    mirrored++;
                }
            }
            normal = modelNormals * normal;
            var length = normal.Length();
            coords = toModel * coords;
            if (!IsFinite(coords))
                throw new GltfLoader.Refused("a vertex of a skinned mesh would have a stored position that is not finite numbers "
                    + "(the model's transform or its joints' bind matrices are too large)");
            surface.SetCoordsAndNormal(j, coords, length > 0 && float.IsFinite(length) ? normal / length : stored[j].Normal);
        }
        return 2 * mirrored > stored.Length;
    }

    /// <summary>For a surface whose stored vertices are the file's own: whether its bones mirror it in the rest
    /// pose when it is drawn with them, that is, more of its vertices' weight is on bones whose bind matrix
    /// (<paramref name="bind"/>, by bone number) mirrors than on the others. False for a surface that is never drawn
    /// with its bones because it names one past <see cref="Mesh.MaxBones"/>: the model alone places it.</summary>
    static bool DrawnMirrored(LoadedVertexBones[] vertices, BTransform[] bind)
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
                if (bind[bone].M.Determinant() < 0) mirrored += weight;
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

using System.Numerics;
using Bolt.Scene.Geom;
using SharpGLTF.Memory;
using SharpGLTF.Validation;
using Gltf = SharpGLTF.Schema2;

namespace Bolt.Scene.Loading;

/// <summary>
/// Loads glTF 2.0 files, <c>.gltf</c> and <c>.glb</c>: the file's scene as a tree of entities with the file's node
/// names, its meshes as surfaces. Real Blitz3D cannot load glTF, so there is nothing to be compatible with: the
/// file means what the glTF 2.0 specification says, and becomes what this text says. The file is parsed by the
/// SharpGLTF library (JSON, the GLB container, buffers, accessors); everything that is the engine's own is here.
/// </summary>
/// <remarks>
/// <para><b>Opening.</b> First <see cref="GltfPrecheck"/> reads the JSON with the framework's parser and refuses what
/// could exhaust the library's stack or memory. Then the library reads the file: as a GLB container when it starts
/// with the GLB magic and as JSON otherwise, whatever its name says, which is how the pre-check tells them apart, so
/// both read the same JSON (a byte order mark before the JSON is skipped for both). The library validates nothing
/// (<see cref="ValidationMode.Skip"/>): its validation reads every accessor in full before any limit here is
/// applied, walks the node graph by recursion, and refuses real exports over details (normals not exactly of length
/// one, bounds that are slightly off). What it would have caught is caught here instead: by the checks below, and by
/// taking whatever the library throws when it is asked for something as a broken file
/// (<see cref="FromLibrary{T}"/>).</para>
/// <para><b>Files beside the model.</b> A buffer or image the file names is read from the model's folder, the name
/// percent-decoded and taken relative to that folder (it may lead out of it with <c>..</c>, as a texture name in
/// the other formats may; found in another case where the file system tells cases apart). Not opened: a name with
/// a scheme (<c>http:</c>, <c>file:</c>, a drive letter), a name starting with a slash or backslash (a rooted
/// path, a network or device name): a model file must not make the host read from anywhere else or contact another
/// machine. The model file and everything read for it together are capped at
/// <see cref="ModelLoader.MaxFileBytes"/>. A name that is not served gives the library no bytes, with the reason
/// kept by name (<see cref="Reading.NotServed"/>); a buffer left without bytes refuses the file, an image is the
/// materials' business. A name not served is remembered, so naming it again does not touch the disk; once
/// <see cref="GltfLimits.MaxFilesNotServed"/> names are not served, no further file is looked for (a file already
/// read is still given), so a file naming hundreds of thousands of missing files loads quickly. Data URIs and the
/// binary chunk of a <c>.glb</c> are the library's own.</para>
/// <para><b>The loader's own check of the nodes.</b> The pre-check and the library are two readers of one JSON
/// and could disagree about it, and a stack overflow inside the library cannot be caught. So before anything
/// that follows the node graph is asked of the library, the loader checks the library's own node list without
/// recursion (<see cref="ChildLists"/>, then <see cref="CheckForest"/>): at most <see cref="GltfLimits.MaxNodes"/>
/// nodes, every child a node of the file, no node with two parents, no cycle, nesting no deeper than
/// <see cref="GltfLimits.MaxDepth"/>. Only a node's own properties and its child list are ever read: never its
/// parent, its world matrix or any other member with which the library walks the graph itself. The tree is then built with an explicit stack.</para>
/// <para><b>The tree.</b> The file's default scene, else its first scene; without scenes, every node that has no
/// parent. A scene lists each node once. The specification lets it list only nodes without a parent; many exporters
/// (Kenney's kits among them) list a child of an unlisted node instead. Such a node is loaded as one of the scene's
/// nodes, with its own transform, and the nodes above it are not; a listed node below another listed node is loaded
/// once, under it. The root is an unnamed model
/// (<see cref="ModelReadContext.CreateModel"/>), as for <c>.x</c>; the scene's nodes are its children in file
/// order, and so on down. A node with a mesh is a model, any other node (a joint, an empty, a camera, a light) a
/// pivot; the name is the node's, empty when it has none. Nodes outside the scene are not loaded. A node's
/// translation, rotation and scale become the entity's (<see cref="GltfSpace"/>); a rotation is normalized, and one
/// of length zero refuses the file.</para>
/// <para><b>A node given as a matrix</b> is taken apart here (<see cref="TakeApart"/>): the translation is the
/// matrix's, the scale the lengths of its three axes (the X scale negative when the matrix mirrors), the rotation
/// the axes made orthonormal. An entity has no shear, so a sheared matrix keeps its X axis, the part of its Y axis
/// square to that, and loses the rest. An axis of length zero (a scale of 0, common in real exports) is replaced by
/// the one square to the other two; with two or three such axes the rotation is none. Whenever the matrix is not
/// exactly a translation, a rotation and a scale, the file still loads and one sentence says so
/// (<see cref="ModelReadContext.Report"/>, once for the file).</para>
/// <para><b>Meshes.</b> A mesh is built once for every node that uses it. Each primitive adds its vertices and
/// triangles through one <see cref="MeshBuilder"/> per node, so primitives that draw alike share a surface, as in
/// the other loaders. Modes: triangles, triangle strips and triangle fans, the last two turned into triangles
/// with the winding the specification gives them. Points, lines, line loops and line strips are skipped, with one
/// <see cref="ModelReadContext.Report"/> for the whole file (not a refusal). A primitive without <c>POSITION</c> or
/// with no triangle is skipped. A vertex: <c>POSITION</c> and <c>NORMAL</c> (both <c>VEC3</c>) mirrored,
/// <c>TEXCOORD_0</c> and <c>TEXCOORD_1</c> (<c>VEC2</c>) as they are, <c>COLOR_0</c> (<c>VEC3</c> or
/// <c>VEC4</c>) as the vertex colour (opaque when the file gives three channels; multiplied by the material's
/// factor, <see cref="GltfMaterials"/>; each channel then clamped to 0..1 and rounded to the nearest of 256 steps;
/// white without the attribute). <c>JOINTS_0</c> and <c>WEIGHTS_0</c> are read by <see cref="GltfSkins"/>, other
/// attributes not at all. Indexed
/// or not, with any index width; the corners left over after the last whole triangle are dropped. A mesh in which
/// any primitive built has no normals gets all its normals computed (<see cref="MeshOps.UpdateNormals"/>), as a
/// <c>.b3d</c> mesh without normals does.</para>
/// <para><b>Mirrored nodes.</b> The specification reverses the winding of a mesh whose node's world transform has
/// a negative determinant, and the engine does not turn its culling round for such an entity. So a mesh node whose
/// world transform in the file's rest pose mirrors (an odd number of negative scale factors on the way down from
/// the scene, worked out here from the local transforms) has its triangles stored the other way round once more,
/// so that its faces show on the side the file means. Its normals: the renderer turns a normal by the inverse
/// transpose of the world matrix, which is right for the file's normals as they are, so normals computed here from
/// the turned triangles are negated; <c>LoadMesh</c> instead turns normals by the cofactor matrix
/// (<see cref="MeshCollapse"/>), which negates them under a mirror, so for that read it is the file's normals
/// that are stored negated. The mesh of a node with a skin is placed by its joints, not by its node: its winding and
/// normals are settled by <see cref="GltfSkins"/> once the tree stands.</para>
/// <para><b>Limits.</b> Before any vertex or index is read, the vertices and triangles of every mesh node of the
/// scene are added up from the accessors' counts and checked against <see cref="GltfLimits.MaxVertices"/> and
/// <see cref="GltfLimits.MaxTriangles"/>, so a file that asks for more is refused without the memory being asked
/// for. The library's arrays are views of the file's bytes; one primitive at a time is copied out of them.</para>
/// <para><b>Refused</b>, with one sentence saying why (<see cref="ModelReadContext.Report"/>) and nothing left in
/// the world: whatever the pre-check or the check of the nodes refuses; a buffer without bytes; a scene that lists
/// a node twice or a node with a parent; a transform, position, normal, texture coordinate or colour that is not a
/// finite number; an attribute of another type than its own, or with a different number of values than the
/// primitive has vertices (both from the accessor's own numbers, before its values are asked for), or an accessor
/// its buffer view does not hold in full; an index beyond the primitive's vertices; the limits; and anything that
/// makes the library throw (an index that names no accessor, mesh, buffer view or scene, a component type it does
/// not know, JSON it cannot read as glTF). A name or a library message quoted in a sentence is cut to
/// <see cref="GltfLimits.MaxQuotedCharacters"/>. <see cref="OutOfMemoryException"/> is let through, as for the
/// other formats, and so is any exception from the loader's and the engine's own code: that is a bug, which
/// <see cref="ModelLoader"/> reports as one (<see cref="ModelLoader.UnexpectedFailure"/>), not a broken file.</para>
/// <para><b>Hints.</b> <see cref="LoadHints.AnimationOnly"/> reads the nodes, their names and transforms and the
/// animations, no geometry (a node with a mesh is a model without surfaces), and opens no file that only images
/// name. <see cref="LoadHints.Collapse"/> reads no animation. The loader matrix is not used, as for <c>.b3d</c>:
/// glTF fixes its axes.</para>
/// <para><b>For the materials, skins and animations</b> (GltfMaterials, GltfSkins, GltfAnimations) a read is a
/// <see cref="Reading"/>: the library's model, the entity of every node loaded, and three places where they come
/// in (<see cref="Reading.BrushFor"/>, <see cref="Reading.MeshNodeEnded"/>, <see cref="Reading.TreeBuilt"/>).</para>
/// </remarks>
internal sealed class GltfLoader : IModelFormat
{
    /// <summary>The one loader both extensions use (it keeps nothing between reads).</summary>
    public static readonly GltfLoader Shared = new();

    /// <summary>A node's depth while the walk up from it is still under way (<see cref="CheckForest"/>).</summary>
    const int OnPath = -1;

    /// <summary>The value of a full colour or alpha channel (in a vertex colour, in a pixel).</summary>
    internal const float ChannelMax = byte.MaxValue;

    /// <summary>An axis of a node's matrix shorter than this has no direction (<see cref="TakeApart"/>).</summary>
    const float DegenerateAxis = 1e-6f;

    /// <summary>How far the cosine between two axes of a node's matrix may be from that of a right angle before the
    /// matrix counts as sheared (<see cref="TakeApart"/>): well above what single precision loses.</summary>
    const float ShearTolerance = 1e-3f;

    public Model? Read(ModelReadContext context) => new Reading(context).File();

    /// <summary>A file error: the sentence to report. Thrown by the loader's checks, caught where the read ends.</summary>
    internal sealed class Refused(string sentence) : Exception(sentence);

    /// <summary>Runs a step that asks the library for something (a property that follows an index of the file, an
    /// accessor's values): whatever it throws there is a file error, given as <see cref="Refused"/> with the
    /// library's message. A step holds the library calls and the copying of what they give, nothing of the
    /// loader's own logic, so that an exception from our own code is never taken for a broken file.</summary>
    internal static T FromLibrary<T>(Func<T> step)
    {
        try
        {
            return step();
        }
        catch (Exception e) when (e is not (Refused or OutOfMemoryException))
        {
            // the type as well: some of the library's messages name only a parameter
            throw new Refused($"the glTF library could not read the file ({e.GetType().Name}: {Short(e.Message.Trim())})");
        }
    }

    /// <summary><paramref name="text"/> for a problem sentence: a name or message from the file or the library,
    /// cut to <see cref="GltfLimits.MaxQuotedCharacters"/> (a URI can be megabytes long).</summary>
    internal static string Short(string text) =>
        text.Length <= GltfLimits.MaxQuotedCharacters ? text : string.Concat(text.AsSpan(0, GltfLimits.MaxQuotedCharacters), "...");

    /// <summary>The vertices one primitive gave a mesh node's <see cref="MeshBuilder"/>: builder vertex
    /// <see cref="First"/> + i is vertex i of <see cref="Primitive"/>, for i below <see cref="Count"/>.</summary>
    internal readonly record struct VertexRange(Gltf.MeshPrimitive Primitive, int First, int Count);

    // ---------------------------------------------------------------- the node graph

    /// <summary>Every node's children as node numbers, copied out of the library; null and
    /// <paramref name="problem"/> when there are more than <see cref="GltfLimits.MaxNodes"/> nodes or a child is no
    /// node of the file.</summary>
    internal static int[][]? ChildLists(Gltf.ModelRoot root, out string? problem)
    {
        problem = null;
        var nodes = root.LogicalNodes;
        var count = nodes.Count;
        if (count > GltfLimits.MaxNodes)
        {
            problem = $"the file has {count} nodes, more than the {GltfLimits.MaxNodes} read";
            return null;
        }
        var lists = new int[count][];
        var children = new List<int>();
        for (var n = 0; n < count; n++)
        {
            children.Clear();
            try
            {
                foreach (var child in nodes[n].VisualChildren)
                {
                    var c = child.LogicalIndex;
                    if (c < 0 || c >= count || !ReferenceEquals(nodes[c], child))
                    {
                        problem = $"node {n} has a child that is not a node of the file";
                        return null;
                    }
                    children.Add(c);
                }
            }
            catch (ArgumentOutOfRangeException)
            {
                // the library finds each child by its number as the list is walked
                problem = $"node {n} has a child that is not a node of the file";
                return null;
            }
            lists[n] = [.. children];
        }
        return lists;
    }

    /// <summary>Null when <paramref name="children"/> (every node's children, all of them node numbers) make a
    /// forest no deeper than <see cref="GltfLimits.MaxDepth"/>, with each node's parent in
    /// <paramref name="parents"/>; otherwise why not. Walked from each node up through its one parent, each node
    /// once.</summary>
    internal static string? CheckForest(int[][] children, out int[] parents)
    {
        var count = children.Length;
        parents = new int[count];
        Array.Fill(parents, -1);
        for (var n = 0; n < count; n++)
        {
            foreach (var c in children[n])
            {
                if (parents[c] >= 0)
                    return $"node {c} is a child of both node {parents[c]} and node {n}";
                parents[c] = n;
            }
        }

        // depth[n]: 0 not walked yet, OnPath on the current walk, otherwise its depth (a root is 1)
        var depth = new int[count];
        var path = new List<int>();
        for (var n = 0; n < count; n++)
        {
            path.Clear();
            var m = n;
            while (m >= 0 && depth[m] <= 0)
            {
                if (depth[m] == OnPath)
                    return $"node {m} is its own ancestor";
                depth[m] = OnPath;
                path.Add(m);
                m = parents[m];
            }
            var d = m < 0 ? 0 : depth[m];
            for (var i = path.Count - 1; i >= 0; i--)
            {
                if (++d > GltfLimits.MaxDepth)
                    return $"the nodes are nested more than {GltfLimits.MaxDepth} deep";
                depth[path[i]] = d;
            }
        }
        return null;
    }

    // ---------------------------------------------------------------- a node's matrix

    /// <summary>A node's matrix (System.Numerics form: its first three rows are the images of the X, Y and Z axes,
    /// the fourth the translation) as a translation, a rotation and a scale, in glTF's space; see the class remarks,
    /// "A node given as a matrix". <c>Exact</c> is false when the matrix is not exactly the three (shear, or an axis
    /// of length zero) and the nearest was taken.</summary>
    internal static (Vector3 Translation, Quaternion Rotation, Vector3 Scale, bool Exact) TakeApart(Matrix4x4 m)
    {
        Vector3 x = new(m.M11, m.M12, m.M13), y = new(m.M21, m.M22, m.M23), z = new(m.M31, m.M32, m.M33);
        var scale = new Vector3(x.Length(), y.Length(), z.Length());
        if (Vector3.Dot(Vector3.Cross(x, y), z) < 0)
        {
            // a mirror: kept in the scale, so that the axes left are a rotation
            scale.X = -scale.X;
            x = -x;
        }

        bool hasX = Math.Abs(scale.X) > DegenerateAxis, hasY = scale.Y > DegenerateAxis, hasZ = scale.Z > DegenerateAxis;
        var exact = hasX && hasY && hasZ;
        if (!exact)
        {
            // one axis without a direction: the one square to the other two; more: no rotation to be had
            if (hasY && hasZ && !hasX) x = Vector3.Cross(y, z);
            else if (hasX && hasZ && !hasY) y = Vector3.Cross(z, x);
            else if (hasX && hasY && !hasZ) z = Vector3.Cross(x, y);
            else return (m.Translation, Quaternion.Identity, scale, false);
        }

        // Gram-Schmidt, X first: X as it is, Y's part square to X, Z square to both
        var unitX = Vector3.Normalize(x);
        var squareY = y - Vector3.Dot(y, unitX) * unitX;
        if (!(squareY.Length() > DegenerateAxis * y.Length()) || !float.IsFinite(unitX.X + unitX.Y + unitX.Z))
            return (m.Translation, Quaternion.Identity, scale, false);   // X and Y along one line
        var unitY = Vector3.Normalize(squareY);
        var unitZ = Vector3.Cross(unitX, unitY);
        if (Math.Abs(Vector3.Dot(unitX, Vector3.Normalize(y))) > ShearTolerance
            || Vector3.Dot(unitZ, Vector3.Normalize(z)) < 1 - ShearTolerance)
            exact = false;   // sheared: what is not square is dropped
        var rotation = Quaternion.CreateFromRotationMatrix(new Matrix4x4(
            unitX.X, unitX.Y, unitX.Z, 0,
            unitY.X, unitY.Y, unitY.Z, 0,
            unitZ.X, unitZ.Y, unitZ.Z, 0,
            0, 0, 0, 1));
        return (m.Translation, rotation, scale, exact);
    }

    // ---------------------------------------------------------------- what is copied out of the library

    /// <summary>A node's own properties as the library gives them: either a matrix or the three parts.</summary>
    readonly record struct NodeRaw(string? Name, Gltf.Mesh? Mesh, bool IsMatrix, Matrix4x4 Matrix, Vector3 Translation,
        Quaternion Rotation, Vector3 Scale);

    /// <summary>A primitive's own properties as the library gives them: its mode, its <c>POSITION</c> accessor
    /// (null: none) with its count and type, its index accessor (null: none) with its count.</summary>
    readonly record struct PrimitiveRaw(Gltf.MeshPrimitive Primitive, Gltf.PrimitiveType Mode, Gltf.Accessor? Position,
        int Vertices, Gltf.DimensionType PositionType, Gltf.Accessor? Indices, int Indexed);

    /// <summary>What one primitive adds to a mesh: its vertices (the count of <see cref="Position"/>), its corners
    /// (the count of <see cref="Indices"/>, or the vertices in order) and the triangles they make.</summary>
    readonly record struct PrimitivePlan(Gltf.MeshPrimitive Primitive, Gltf.PrimitiveType Mode, Gltf.Accessor Position,
        Gltf.Accessor? Indices, int Vertices, int Corners, int Triangles);

    /// <summary>The primitives of a mesh that are built, and their totals: known from the accessors' counts alone.</summary>
    sealed class MeshPlan
    {
        public readonly List<PrimitivePlan> Primitives = [];
        public long Vertices, Triangles;
    }

    /// <summary>A node of the scene, ready to be built: its index in the file, its parent's (-1: a node of the
    /// scene itself), its name, its local transform in glTF's space, whether its world transform mirrors, and what
    /// its mesh builds (null: no mesh; without primitives when no geometry is read).</summary>
    readonly record struct NodeRead(int Index, int Parent, Gltf.Node Node, string Name, Vector3 Translation, Quaternion Rotation,
        Vector3 Scale, bool Mirrored, MeshPlan? Mesh);

    /// <summary>One read of one file: what the materials, skins and animations work with.</summary>
    internal sealed class Reading(ModelReadContext context)
    {
        /// <summary>No node's matrix was found inexact (<see cref="_inexactMatrix"/>).</summary>
        const int None = -1;

        readonly bool _animationOnly = (context.Hints & LoadHints.AnimationOnly) != 0;
        readonly bool _collapse = (context.Hints & LoadHints.Collapse) != 0;
        readonly Dictionary<string, byte[]> _served = new(StringComparer.Ordinal);
        // what the disk said of the names looked for (files and folders beside the model), so that up to
        // GltfLimits.MaxFilesNotServed missing names cost one listing of their folder, not one each
        readonly FileNameCache _names = new();
        long _servedBytes;
        // the empty array the library was given for each name not served, to that name: a buffer keeps that very array
        readonly Dictionary<byte[], string> _noBytes = new(ReferenceEqualityComparer.Instance);
        readonly Dictionary<int, MeshPlan> _plans = [];
        HashSet<string>? _imagesNotRead;   // with AnimationOnly: names only images give, not opened (Serve)
        bool _skippedModes;
        GltfMaterials? _materials;   // made with the first brush
        GltfSkins? _skins;   // made with the first mesh node
        int _sentences, _sentencesLeftOut;   // said, and not written past the limit (Report)
        int _inexactMatrix = None;   // the first node whose matrix was not exactly a translation, rotation and scale

        /// <summary>The file, the hints, entity and texture making.</summary>
        public ModelReadContext Context { get; } = context;

        /// <summary>The file as the library read it. Its node graph has passed the loader's own check
        /// (<see cref="CheckForest"/>); even so, ask a node only for its own properties and its children (see the
        /// class remarks), and ask the library inside <see cref="FromLibrary{T}"/>.</summary>
        public Gltf.ModelRoot Root { get; private set; } = null!;

        /// <summary>The entity of every node of the scene, by the node's index in the file
        /// (<c>LogicalIndex</c>). Nodes outside the scene have none.</summary>
        public Dictionary<int, Entity> EntityOfNode { get; } = [];

        /// <summary>Why a buffer or image file the model names was not read, by the name as the file writes it
        /// (its URI, not decoded; empty for a buffer that names none): the library got no bytes for it. A name not looked
        /// for at all has <see cref="NotLookedFor"/>, which <see cref="WhyNotServed"/> puts into words: a file naming
        /// hundreds of thousands of them makes no sentence for each.</summary>
        public Dictionary<string, string> NotServed { get; } = new(StringComparer.Ordinal);

        /// <summary>In <see cref="NotServed"/>: the name was not looked for, past <see cref="GltfLimits.MaxFilesNotServed"/>.</summary>
        internal static readonly string NotLookedFor = new("not looked for".AsSpan());

        /// <summary>Why <paramref name="name"/> was not served, in words; null when it was not noted in <see cref="NotServed"/>.</summary>
        internal string? WhyNotServed(string name) =>
            !NotServed.TryGetValue(name, out var reason) ? null
            : ReferenceEquals(reason, NotLookedFor)
                ? $"the file \"{Short(name)}\" beside the model was not looked for: "
                  + $"{GltfLimits.MaxFilesNotServed} other files the model names were not read"
                : reason;

        // ------------------------------------------------------------ where the materials, skins and animations come in

        /// <summary>The brush <paramref name="primitive"/>'s triangles are added with, which lives until the read
        /// ends, and what its vertex colours are multiplied by: from its material and whether it has
        /// <c>COLOR_0</c> (<see cref="GltfMaterials"/>).</summary>
        internal (Brush Brush, Vector4 ColourFactor) BrushFor(Gltf.MeshPrimitive primitive)
        {
            var (material, hasColours) = FromLibrary(() => (primitive.Material, primitive.GetVertexAccessor(GltfNames.Color0) is not null));
            _materials ??= new GltfMaterials(this);
            return (_materials.BrushFor(material, hasColours), _materials.VertexFactor(material));
        }

        /// <summary>Called when a node's mesh has been built into <paramref name="model"/>
        /// (<paramref name="mirrored"/>: its triangles were stored the other way round for a mirroring node):
        /// <paramref name="placed"/> lists every vertex copied into a surface, in the order they were added, with the
        /// index it had in the builder (<see cref="MeshBuilder.End"/>), and <paramref name="vertices"/> says which
        /// primitive each builder vertex came from and its index there. Later nodes of the tree do not exist yet.
        /// The skins use it (<see cref="GltfSkins"/>).</summary>
        internal void MeshNodeEnded(Model model, Gltf.Node node, bool mirrored, List<(Surface Surface, int Source)> placed,
            List<VertexRange> vertices) =>
            (_skins ??= new GltfSkins(this)).MeshNodeEnded(model, node, mirrored, placed, vertices);

        /// <summary>Called when the whole tree stands under <paramref name="root"/>, every node's entity in
        /// <see cref="EntityOfNode"/>: the skinned mesh nodes get their bones (<see cref="GltfSkins"/>), then, unless
        /// the tree is to be collapsed, the root gets the file's animations as its sequences
        /// (<see cref="GltfAnimations"/>).</summary>
        internal void TreeBuilt(Model root)
        {
            _skins?.TreeBuilt();
            if (!_collapse)
                LoadedAnimation.Attach(root, new GltfAnimations(this).Read(root));
        }

        /// <summary>Says <paramref name="sentence"/> (<see cref="ModelReadContext.Report"/>) unless
        /// <see cref="GltfLimits.MaxSentences"/> have been said for this file; past that it is only counted, and one
        /// last sentence says how many were not written. Every sentence of the read goes through here, except the
        /// one saying why the file is refused, which is always written.</summary>
        internal void Report(string sentence)
        {
            if (_sentences < GltfLimits.MaxSentences)
            {
                _sentences++;
                Context.Report(sentence);
            }
            else
            {
                _sentencesLeftOut++;
            }
        }

        /// <summary>Counts <paramref name="count"/> sentences that were not even kept (see <see cref="Report"/>).</summary>
        internal void ReportLeftOut(int count) => _sentencesLeftOut += count;

        // ------------------------------------------------------------ the read

        /// <summary>The file's tree, or null with the reason reported (the caller then frees what was made).</summary>
        public Model? File()
        {
            try
            {
                var root = Body();
                _skins?.ReportProblems();
                if (_skippedModes)
                    Report("points and lines in the file are not drawn: only triangles, triangle strips and triangle fans are");
                if (_inexactMatrix != None)
                    Report($"node {_inexactMatrix} has a matrix that is not exactly a translation, a rotation and a scale "
                        + "(it is sheared or has a scale of 0): the nearest of those was taken");
                _materials?.ReportProblems();
                if (_sentencesLeftOut > 0)
                    Context.Report($"{_sentencesLeftOut} more sentences about what was left out of the file are not written "
                        + $"(at most {GltfLimits.MaxSentences} are)");
                return root;
            }
            catch (Refused e)
            {
                // past the cap of other sentences too: why the file gave nothing must never be lost
                Context.Report(e.Message);
                return null;
            }
            finally
            {
                _materials?.Free();   // the surfaces hold copies
            }
        }

        Model Body()
        {
            if (!GltfPrecheck.Check(Context.Data, out var problem))
                throw new Refused(problem!);
            var nodes = ReadScene();

            var root = Context.CreateModel();
            foreach (var read in nodes)
            {
                var parent = read.Parent < 0 ? root : EntityOfNode[read.Parent];
                Entity entity = read.Mesh is null ? Context.World.CreatePivot(parent) : Context.World.CreateModel(parent);
                entity.Name = read.Name;
                entity.SetLocalPosition(GltfSpace.Point(read.Translation));
                entity.SetLocalScale(BVector.FromNumerics(read.Scale));
                entity.SetLocalRotation(GltfSpace.Rotation(read.Rotation));   // normalized there
                EntityOfNode.Add(read.Index, entity);
                if (entity is Model model && read.Mesh is { Primitives.Count: > 0 } plan)
                    BuildMesh(model, read, plan);
            }
            TreeBuilt(root);
            return root;
        }

        /// <summary>Everything read before the first entity is made: the file opened, its buffers and node graph
        /// checked, the scene's nodes in the order they are built (each before its children, children in file
        /// order) and the totals of what their meshes build.</summary>
        List<NodeRead> ReadScene()
        {
            if (_animationOnly)
                _imagesNotRead = GltfPrecheck.ImageOnlyUris(Context.Data);
            Root = FromLibrary(() => Open(Context.Data));
            var buffers = FromLibrary(() => Root.LogicalBuffers.Select(b => b.Content).ToArray());
            for (var b = 0; b < buffers.Length; b++)
                if (buffers[b] is not { Length: > 0 } bytes)
                    throw new Refused(buffers[b] is { } none && _noBytes.TryGetValue(none, out var name)
                        && WhyNotServed(name) is { } reason
                        ? reason
                        : $"buffer {b} of the file has no bytes");

            var (children, graphProblem) = FromLibrary(() => (ChildLists(Root, out var p), p));
            if (children is null || (graphProblem = CheckForest(children, out var parents)) is not null)
                throw new Refused(graphProblem!);
            var listed = FromLibrary(() => Root.LogicalScenes.Count > 0
                ? Root.DefaultScene.VisualChildren.Select(node => node.LogicalIndex).ToArray()
                : null);

            var nodes = new List<NodeRead>();
            var mirrored = new bool[children.Length];
            long vertices = 0, triangles = 0;
            var loaded = new HashSet<int>();
            foreach (var n in SceneOrder(listed, parents, children))
            {
                var node = FromLibrary(() => Root.LogicalNodes[n]);
                var raw = FromLibrary(() => ReadNode(node, n));
                var (translation, rotation, scale) = TransformOf(raw, n);
                // the parent in the model: none for a scene node, even one the file gives a parent (SceneOrder)
                var parent = loaded.Contains(parents[n]) ? parents[n] : -1;
                loaded.Add(n);
                // a mirror: an odd number of negative factors, here and above
                mirrored[n] = (parent >= 0 && mirrored[parent]) ^ (scale.X < 0) ^ (scale.Y < 0) ^ (scale.Z < 0);
                var plan = raw.Mesh is null ? null : _animationOnly ? new MeshPlan() : PlanOf(raw.Mesh);
                nodes.Add(new NodeRead(n, parent, node, raw.Name ?? "", translation, rotation, scale, mirrored[n], plan));
                if (plan is null)
                    continue;
                vertices += plan.Vertices;
                triangles += plan.Triangles;
                if (vertices > GltfLimits.MaxVertices)
                    throw new Refused($"the file's meshes have more than the {GltfLimits.MaxVertices} vertices read "
                        + "(a mesh counts once for every node that uses it)");
                if (triangles > GltfLimits.MaxTriangles)
                    throw new Refused($"the file's meshes have more than the {GltfLimits.MaxTriangles} triangles read "
                        + "(a mesh counts once for every node that uses it)");
            }
            return nodes;
        }

        /// <summary>The library's reading of the file (see the class remarks, "Opening").</summary>
        Gltf.ModelRoot Open(byte[] data)
        {
            var read = Gltf.ReadContext.Create(Serve);
            read.Validation = ValidationMode.Skip;
            if (GltfPrecheck.IsGlb(data))
            {
                using var glb = new MemoryStream(data, writable: false);
                return read.ReadBinarySchema2(glb);
            }
            var skip = data.AsSpan().StartsWith(GltfPrecheck.ByteOrderMark) ? GltfPrecheck.ByteOrderMark.Length : 0;
            using var json = new MemoryStream(data, skip, data.Length - skip, writable: false);
            return read.ReadTextSchema2(json);
        }

        // ------------------------------------------------------------ files beside the model

        /// <summary>The library's file reader: the bytes of <paramref name="name"/>, or none with the reason noted
        /// (<see cref="NotServed"/>; a name noted there is answered from it, and past
        /// <see cref="GltfLimits.MaxFilesNotServed"/> of them no further file is looked for: see the class remarks,
        /// "Files beside the model"). Never throws, so that a missing image does not end the read. A read for the
        /// animations alone (<see cref="LoadHints.AnimationOnly"/>) gives an image no bytes without opening its file,
        /// and notes nothing: only buffers hold what it reads.</summary>
        ArraySegment<byte> Serve(string? name)
        {
            if (name is not null && _imagesNotRead is { } images && images.Contains(name))
                return new ArraySegment<byte>(NoBytes());
            // a name not served once is not looked for again
            if (!NotServed.ContainsKey(name ?? ""))
            {
                if (ReadBeside(name, out var reason) is { } bytes)
                    return new ArraySegment<byte>(bytes);
                NotServed.Add(name ?? "", reason);
            }
            var none = NoBytes();
            _noBytes.Add(none, name ?? "");
            return new ArraySegment<byte>(none);
        }

        /// <summary>An empty array of its own (not the shared empty array: <c>new byte[0]</c> is a fresh array each call), so that it can be told from every other.</summary>
        static byte[] NoBytes() => new byte[0];

        byte[]? ReadBeside(string? name, out string reason)
        {
            reason = "";
            if (string.IsNullOrEmpty(name))
            {
                reason = "a buffer of the file names no file, and the file holds no bytes for it";
                return null;
            }
            try
            {
                var decoded = Uri.UnescapeDataString(name);
                if (IsElsewhere(name) || IsElsewhere(decoded) || Path.IsPathRooted(decoded))
                {
                    reason = $"the file names \"{Short(name)}\", which is not a file beside the model: such names are not opened";
                    return null;
                }
                // past the cap no name is looked for, but the full path still finds a file already read under another
                // spelling: with none read, there is nothing to find (a name with a null character goes on, for the
                // reason GetFullPath gives it)
                if (NotServed.Count >= GltfLimits.MaxFilesNotServed && _served.Count == 0 && !decoded.Contains('\0'))
                {
                    reason = NotLookedFor;
                    return null;
                }
                var full = Path.GetFullPath(Path.Combine(Context.ModelFolder, decoded));
                if (_served.TryGetValue(full, out var bytes))
                    return bytes;
                if (NotServed.Count >= GltfLimits.MaxFilesNotServed)
                {
                    reason = NotLookedFor;
                    return null;
                }
                var path = Context.World.ModelFile(full, _names);
                if (!_served.TryGetValue(path, out bytes) && !FileNames.KnownMissing(path, _names))
                {
                    bytes = ModelLoader.ReadFile(path, ModelLoader.MaxFileBytes - Context.Data.Length - _servedBytes);
                    if (bytes is not null)
                    {
                        _served.Add(path, bytes);
                        _servedBytes += bytes.Length;
                    }
                }
                if (bytes is not null)
                    _served.TryAdd(full, bytes);   // the name as written finds it without the disk next time
                if (bytes is null)
                    reason = $"the file \"{Short(name)}\" beside the model is missing, cannot be read or is too large";
                return bytes;
            }
            catch (Exception e) when (e is ArgumentException or FormatException or IOException or NotSupportedException
                                          or UnauthorizedAccessException or System.Security.SecurityException)
            {
                reason = $"the file names \"{Short(name)}\", which is not a file name";
                return null;
            }
        }

        /// <summary>A name with a scheme (letters, digits, <c>+ - .</c> after a first letter, then a colon: also a
        /// drive letter), or starting with a slash or backslash (rooted, or a network or device name).</summary>
        static bool IsElsewhere(string name)
        {
            if (name.Length == 0)
                return false;
            if (name[0] is '/' or '\\')
                return true;
            if (!char.IsAsciiLetter(name[0]))
                return false;
            for (var i = 1; i < name.Length; i++)
            {
                if (name[i] == ':')
                    return true;
                if (!char.IsAsciiLetterOrDigit(name[i]) && name[i] is not ('+' or '-' or '.'))
                    return false;
            }
            return false;
        }

        // ------------------------------------------------------------ the scene

        /// <summary>The nodes of the scene, each before its children, a node's children in file order: the nodes the
        /// scene lists (<paramref name="listed"/>; null without scenes: every node without a parent) first to last
        /// (see the class remarks, "The tree"). <paramref name="parents"/> and <paramref name="children"/> have
        /// passed <see cref="CheckForest"/>, which makes this walk finite.</summary>
        static List<int> SceneOrder(int[]? listed, int[] parents, int[][] children)
        {
            var roots = new List<int>();
            if (listed is not null)
            {
                var seen = new HashSet<int>();
                foreach (var n in listed)
                    if (!seen.Add(n))
                        throw new Refused($"the scene lists node {n} twice");
                foreach (var n in listed)
                {
                    // a listed child (common in exports, against the specification): a root of its own, unless a
                    // node above it is listed too, which loads it already
                    var above = parents[n];
                    while (above >= 0 && !seen.Contains(above)) above = parents[above];
                    if (above < 0) roots.Add(n);
                }
            }
            else
            {
                for (var n = 0; n < parents.Length; n++)
                    if (parents[n] < 0)
                        roots.Add(n);
            }

            var order = new List<int>();
            var stack = new Stack<int>();
            for (var r = roots.Count - 1; r >= 0; r--) stack.Push(roots[r]);
            while (stack.Count > 0)
            {
                var n = stack.Pop();
                order.Add(n);
                for (var c = children[n].Length - 1; c >= 0; c--) stack.Push(children[n][c]);
            }
            return order;
        }

        /// <summary>The node's name, mesh and local transform, from the library.</summary>
        static NodeRaw ReadNode(Gltf.Node node, int index)
        {
            SharpGLTF.Transforms.AffineTransform local;
            try
            {
                local = node.LocalTransform;
            }
            catch (ArgumentException)
            {
                // the library's own guard, with a message that names no node
                throw new Refused($"node {index} has a transform that cannot be used: a number that is not finite, or a matrix "
                    + "together with a translation, rotation or scale");
            }
            return local.IsMatrix
                ? new NodeRaw(node.Name, node.Mesh, true, local.Matrix, default, default, default)
                : new NodeRaw(node.Name, node.Mesh, false, default, local.Translation, local.Rotation, local.Scale);
        }

        /// <summary>The node's local transform as a translation, a rotation (not of length zero) and a scale, in
        /// glTF's space; a matrix taken apart (<see cref="TakeApart"/>), noted when that was not exact.</summary>
        (Vector3 Translation, Quaternion Rotation, Vector3 Scale) TransformOf(in NodeRaw raw, int index)
        {
            var (translation, rotation, scale) = (raw.Translation, raw.Rotation, raw.Scale);
            if (raw.IsMatrix)
            {
                if (!IsFinite(raw.Matrix))
                    throw new Refused($"node {index} has a matrix that is not finite numbers");
                (translation, rotation, scale, var exact) = TakeApart(raw.Matrix);
                if (!exact && _inexactMatrix == None)
                    _inexactMatrix = index;
            }
            var length = rotation.Length();
            if (!IsFinite(scale) || !IsFinite(translation) || !float.IsFinite(length) || length == 0)
                throw new Refused($"node {index} has a transform that is not finite numbers");
            return (translation, rotation, scale);
        }

        static bool IsFinite(Vector2 v) => float.IsFinite(v.X) && float.IsFinite(v.Y);

        static bool IsFinite(Vector3 v) => float.IsFinite(v.X) && float.IsFinite(v.Y) && float.IsFinite(v.Z);

        internal static bool IsFinite(Vector4 v) => float.IsFinite(v.X) && float.IsFinite(v.Y) && float.IsFinite(v.Z) && float.IsFinite(v.W);

        internal static bool IsFinite(Matrix4x4 m) =>
            IsFinite(new Vector3(m.M11, m.M12, m.M13)) && IsFinite(new Vector3(m.M21, m.M22, m.M23))
            && IsFinite(new Vector3(m.M31, m.M32, m.M33)) && IsFinite(m.Translation);

        // ------------------------------------------------------------ meshes

        /// <summary>Every primitive of <paramref name="mesh"/> with the numbers its plan is made from, from the
        /// library.</summary>
        static List<PrimitiveRaw> ReadPrimitives(Gltf.Mesh mesh)
        {
            var list = new List<PrimitiveRaw>();
            foreach (var primitive in mesh.Primitives)
            {
                var position = primitive.GetVertexAccessor(GltfNames.Position);
                var indices = primitive.GetIndexAccessor();
                list.Add(new PrimitiveRaw(primitive, primitive.DrawPrimitiveType, position, position?.Count ?? 0,
                    position?.Dimensions ?? default, indices, indices?.Count ?? 0));
            }
            return list;
        }

        /// <summary>What <paramref name="mesh"/> builds, from its accessors' counts: no vertex or index is read.</summary>
        MeshPlan PlanOf(Gltf.Mesh mesh)
        {
            var index = FromLibrary(() => mesh.LogicalIndex);
            if (_plans.TryGetValue(index, out var plan))
                return plan;
            var primitives = FromLibrary(() => ReadPrimitives(mesh));
            plan = new MeshPlan();
            _plans.Add(index, plan);
            foreach (var raw in primitives)
            {
                if (raw.Mode is not (Gltf.PrimitiveType.TRIANGLES or Gltf.PrimitiveType.TRIANGLE_STRIP or Gltf.PrimitiveType.TRIANGLE_FAN))
                {
                    _skippedModes = true;
                    continue;
                }
                if (raw.Position is not { } position)
                    continue;
                if (raw.PositionType != Gltf.DimensionType.VEC3)
                    throw new Refused(WrongType(GltfNames.Position, raw.PositionType));
                var corners = raw.Indices is null ? raw.Vertices : raw.Indexed;
                if (raw.Vertices < 0 || corners < 0)
                    throw new Refused($"mesh {index} has an accessor with a negative count");
                var triangles = raw.Mode == Gltf.PrimitiveType.TRIANGLES ? corners / 3 : Math.Max(corners - 2, 0);
                if (triangles == 0)
                    continue;
                plan.Primitives.Add(new PrimitivePlan(raw.Primitive, raw.Mode, position, raw.Indices, raw.Vertices, corners, triangles));
                plan.Vertices += raw.Vertices;
                plan.Triangles += triangles;
            }
            return plan;
        }

        static string WrongType(string attribute, Gltf.DimensionType type) =>
            $"a primitive's {attribute} is of type {type}, which that attribute cannot be";

        void BuildMesh(Model model, in NodeRead read, MeshPlan plan)
        {
            var builder = new MeshBuilder();
            var ranges = new List<VertexRange>(plan.Primitives.Count);
            var allHaveNormals = true;
            foreach (var p in plan.Primitives)
            {
                var (brush, colourFactor) = BrushFor(p.Primitive);
                var (vertices, hasNormals) = FromLibrary(() => ReadVertices(p, colourFactor));
                var corners = FromLibrary(() => ReadCorners(p));
                var first = builder.VertexCount;
                foreach (ref readonly var vertex in vertices.AsSpan()) builder.AddVertex(vertex);
                ranges.Add(new VertexRange(p.Primitive, first, vertices.Length));
                allHaveNormals &= hasNormals;
                for (var k = 0; k < corners.Length; k += 3)
                {
                    // turned over for the engine's space, and once more under a mirrored node (class remarks)
                    var (a, b, c) = read.Mirrored
                        ? (corners[k], corners[k + 1], corners[k + 2])
                        : GltfSpace.Corners(corners[k], corners[k + 1], corners[k + 2]);
                    builder.AddTriangle(first + a, first + b, first + c, brush);
                }
            }
            var placed = new List<(Surface Surface, int Source)>();
            builder.End(model, placed);
            if (!allHaveNormals)
                MeshOps.UpdateNormals(model);
            // class remarks, "Mirrored nodes": computed normals follow the turned triangles; the collapse negates
            if (read.Mirrored && !allHaveNormals != _collapse)
                foreach (var surface in model.Mesh.Surfaces)
                {
                    var stored = surface.Vertices;
                    for (var j = 0; j < stored.Length; j++) surface.SetRawNormal(j, -stored[j].Normal);
                }
            MeshNodeEnded(model, read.Node, read.Mirrored, placed, ranges);
        }

        /// <summary>The accessor of <paramref name="attribute"/>, null when the primitive has none; refused when its
        /// type is neither <paramref name="type"/> nor <paramref name="orType"/> or its count is not the primitive's
        /// vertex count. From the accessor's own numbers: its values are not asked for here (for a sparse accessor
        /// that alone makes the library build a table).</summary>
        internal static Gltf.Accessor? Attribute(Gltf.MeshPrimitive primitive, string attribute, int vertices, Gltf.DimensionType type,
            Gltf.DimensionType? orType = null)
        {
            if (primitive.GetVertexAccessor(attribute) is not { } accessor)
                return null;
            var actual = accessor.Dimensions;
            if (actual != type && actual != orType)
                throw new Refused(WrongType(attribute, actual));
            if (accessor.Count != vertices)
                throw new Refused($"a primitive has {accessor.Count} values of {attribute} for {vertices} vertices");
            return accessor;
        }

        /// <summary>The values of an accessor that says it has <paramref name="count"/>. The library's array is that
        /// long only when the buffer view holds that many.</summary>
        internal static IAccessorArray<T> Values<T>(IAccessorArray<T> values, int count, string what)
        {
            if (values.Count != count)
                throw new Refused($"a primitive's {what} accessor says {count} values, but the file holds {values.Count}");
            return values;
        }

        /// <summary>The primitive's vertices in the engine's space, and whether the file gives them normals; the
        /// vertex colours multiplied by <paramref name="colourFactor"/> (the material's, see
        /// <see cref="BrushFor"/>).</summary>
        static (Surface.Vertex[] Vertices, bool HasNormals) ReadVertices(PrimitivePlan p, Vector4 colourFactor)
        {
            var primitive = p.Primitive;
            var count = p.Vertices;
            // every attribute's type and count first, then their values
            var normalAccessor = Attribute(primitive, GltfNames.Normal, count, Gltf.DimensionType.VEC3);
            var coords0Accessor = Attribute(primitive, GltfNames.TexCoord0, count, Gltf.DimensionType.VEC2);
            var coords1Accessor = Attribute(primitive, GltfNames.TexCoord1, count, Gltf.DimensionType.VEC2);
            var colourAccessor = Attribute(primitive, GltfNames.Color0, count, Gltf.DimensionType.VEC3, Gltf.DimensionType.VEC4);

            var positions = Values(p.Position.AsVector3Array(), count, GltfNames.Position);
            var normals = normalAccessor is null ? null : Values(normalAccessor.AsVector3Array(), count, GltfNames.Normal);
            var coords0 = coords0Accessor is null ? null : Values(coords0Accessor.AsVector2Array(), count, GltfNames.TexCoord0);
            var coords1 = coords1Accessor is null ? null : Values(coords1Accessor.AsVector2Array(), count, GltfNames.TexCoord1);
            // three channels are given an alpha of one
            var colours = colourAccessor is null ? null : Values(colourAccessor.AsColorArray(1), count, GltfNames.Color0);

            var vertices = new Surface.Vertex[count];
            for (var i = 0; i < count; i++)
            {
                var position = positions[i];
                var vertex = MeshBuilder.NewVertex(GltfSpace.Point(position));
                var finite = IsFinite(position);
                if (normals is not null)
                {
                    var normal = normals[i];
                    finite &= IsFinite(normal);
                    vertex.Normal = GltfSpace.Point(normal);
                }
                if (coords0 is not null)
                {
                    var uv = coords0[i];
                    finite &= IsFinite(uv);
                    vertex.U0 = uv.X;
                    vertex.V0 = uv.Y;
                }
                if (coords1 is not null)
                {
                    var uv = coords1[i];
                    finite &= IsFinite(uv);
                    vertex.U1 = uv.X;
                    vertex.V1 = uv.Y;
                }
                if (colours is not null)
                {
                    var colour = colours[i];
                    finite &= IsFinite(colour);
                    vertex.Argb = Argb(colour * colourFactor);
                }
                if (!finite)
                    throw new Refused($"vertex {i} of a primitive has a number that is not finite");
                vertices[i] = vertex;
            }
            return (vertices, normals is not null);
        }

        /// <summary>A colour (red, green, blue, alpha in 0..1) as a vertex colour: clamped, each channel rounded to
        /// the nearest step.</summary>
        static uint Argb(Vector4 colour)
        {
            static uint Channel(float c) => (uint)MathF.Round(Math.Clamp(c, 0, 1) * ChannelMax, MidpointRounding.AwayFromZero);
            return Channel(colour.W) << 24 | Channel(colour.X) << 16 | Channel(colour.Y) << 8 | Channel(colour.Z);
        }

        /// <summary>The primitive's triangles as vertex numbers of the primitive, three a triangle, wound as in the
        /// file. Strips and fans become triangles as the specification says: triangle i of a strip is corners i,
        /// i+1, i+2, the last two swapped when i is odd; of a fan, corners i+1, i+2, 0.</summary>
        static int[] ReadCorners(PrimitivePlan p)
        {
            IAccessorArray<uint>? indices = null;
            if (p.Indices is { } accessor)
                indices = Values(accessor.AsIndicesArray(), p.Corners, "index");

            int Corner(int k)
            {
                if (indices is null)
                    return k;
                var index = indices[k];
                if (index >= (uint)p.Vertices)
                    throw new Refused($"a primitive of {p.Vertices} vertices has the index {index}");
                return (int)index;
            }

            var corners = new int[3 * p.Triangles];
            for (var i = 0; i < p.Triangles; i++)
            {
                var (a, b, c) = p.Mode switch
                {
                    Gltf.PrimitiveType.TRIANGLE_STRIP => i % 2 == 0 ? (i, i + 1, i + 2) : (i, i + 2, i + 1),
                    Gltf.PrimitiveType.TRIANGLE_FAN => (i + 1, i + 2, 0),
                    _ => (3 * i, 3 * i + 1, 3 * i + 2),
                };
                corners[3 * i] = Corner(a);
                corners[3 * i + 1] = Corner(b);
                corners[3 * i + 2] = Corner(c);
            }
            return corners;
        }
    }
}

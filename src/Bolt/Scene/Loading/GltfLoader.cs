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
/// the other formats may; found in another case where the file system tells cases apart). Not opened: a name with a scheme (<c>http:</c>,
/// <c>file:</c>, a drive letter), a name starting with a slash or backslash (a rooted path, a network or device
/// name): a model file must not make the host read from anywhere else or contact another machine. The model file
/// and everything read for it together are capped at <see cref="ModelLoader.MaxFileBytes"/>. A name that is not
/// served gives the library no bytes; a buffer left without bytes refuses the file, an image is the materials'
/// business. Data URIs and the binary chunk of a <c>.glb</c> are the library's own.</para>
/// <para><b>The loader's own check of the nodes.</b> The pre-check and the library are two readers of one JSON
/// and could disagree about it, and a stack overflow inside the library cannot be caught. So before anything
/// that follows the node graph is asked of the library, <see cref="CheckNodeGraph"/> checks the library's own node
/// list without recursion: at most <see cref="GltfLimits.MaxNodes"/> nodes, every child a node of the file, no node
/// with two parents, no cycle, nesting no deeper than <see cref="GltfLimits.MaxDepth"/>. Only a node's own
/// properties and its child list are ever read: never its parent, its world matrix or any other member with which
/// the library walks the graph itself. The tree is then built with an explicit stack.</para>
/// <para><b>The tree.</b> The file's default scene, else its first scene; without scenes, every node that has no
/// parent. A scene may list only nodes without a parent, each once. The root is an unnamed model
/// (<see cref="ModelReadContext.CreateModel"/>), as for <c>.x</c>; the scene's nodes are its children in file
/// order, and so on down. A node with a mesh is a model, any other node (a joint, an empty, a camera, a light) a
/// pivot; the name is the node's, empty when it has none. Nodes outside the scene are not loaded. A node's
/// translation, rotation and scale become the entity's (<see cref="GltfSpace"/>); a node given as a matrix is taken
/// apart into the three, and refused when it cannot be (the specification requires that it can; an entity has no
/// shear). A rotation is normalized; one of length zero refuses the file.</para>
/// <para><b>Meshes.</b> A mesh is built once for every node that uses it. Each primitive adds its vertices and
/// triangles through one <see cref="MeshBuilder"/> per node, so primitives that draw alike share a surface, as in
/// the other loaders. Modes: triangles, triangle strips and triangle fans, the last two turned into triangles
/// with the winding the specification gives them. Points, lines, line loops and line strips are skipped, with one
/// <see cref="ModelReadContext.Report"/> for the whole file (not a refusal). A primitive without <c>POSITION</c> or
/// with no triangle is skipped. A vertex: <c>POSITION</c> and <c>NORMAL</c> mirrored, <c>TEXCOORD_0</c> and
/// <c>TEXCOORD_1</c> as they are, <c>COLOR_0</c> as the vertex colour (each channel clamped to 0..1 and rounded to
/// the nearest of 256 steps; opaque when the file gives three channels; white without the attribute). Other
/// attributes are not read here. Indexed or not, with any index width; the corners left over after the last whole
/// triangle are dropped. A mesh in which any primitive built has no normals gets all its normals computed
/// (<see cref="MeshOps.UpdateNormals"/>), as a <c>.b3d</c> mesh without normals does.</para>
/// <para><b>Limits.</b> Before any vertex or index is read, the vertices and triangles of every mesh node of the
/// scene are added up from the accessors' counts and checked against <see cref="GltfLimits.MaxVertices"/> and
/// <see cref="GltfLimits.MaxTriangles"/>, so a file that asks for more is refused without the memory being asked
/// for. The library's arrays are views of the file's bytes; one primitive at a time is copied out of them.</para>
/// <para><b>Refused</b>, with one sentence saying why (<see cref="ModelReadContext.Report"/>) and nothing left in
/// the world: whatever the pre-check or the check of the nodes refuses; a buffer without bytes; a scene that lists
/// a node twice or a node with a parent; a transform, position, normal, texture coordinate or colour that is not a
/// finite number; an attribute with a different number of values than the primitive has vertices, or an accessor
/// its buffer view does not hold in full; an index beyond the primitive's vertices; the limits; and anything that
/// makes the library throw (an index that names no accessor, mesh, buffer view or scene, a component type it does
/// not know, JSON it cannot read as glTF). <see cref="OutOfMemoryException"/> is let through, as for the other
/// formats, and so is any exception from the loader's and the engine's own code: that is a bug, which
/// <see cref="ModelLoader"/> reports as one (<see cref="ModelLoader.UnexpectedFailure"/>), not a broken file.</para>
/// <para><b>Hints.</b> <see cref="LoadHints.AnimationOnly"/> reads the nodes, their names and transforms and no
/// geometry (a node with a mesh is a model without surfaces). The loader matrix is not used, as for <c>.b3d</c>:
/// glTF fixes its axes.</para>
/// <para><b>For the materials, skins and animations</b> (GltfMaterials, GltfSkins, GltfAnimations) a read is a
/// <see cref="Reading"/>: the library's model, the entity of every node loaded, and three places where they come
/// in (<see cref="Reading.BrushFor"/>, <see cref="Reading.MeshNodeEnded"/>, <see cref="Reading.TreeBuilt"/>).</para>
/// </remarks>
internal sealed class GltfLoader : IModelFormat
{
    /// <summary>The one loader both extensions use (it keeps nothing between reads).</summary>
    public static readonly GltfLoader Shared = new();

    /// <summary>A node's depth while the walk up from it is still under way (<see cref="CheckNodeGraph"/>).</summary>
    const int OnPath = -1;

    /// <summary>The value of a full colour channel in a vertex colour.</summary>
    const float ChannelMax = 255;

    public Model? Read(ModelReadContext context) => new Reading(context).File();

    /// <summary>A file error: the sentence to report. Thrown by the loader's checks, caught where the read ends.</summary>
    internal sealed class Refused(string sentence) : Exception(sentence);

    /// <summary>Runs a step that asks the library for something (a property that follows an index of the file, an
    /// accessor's values): whatever it throws there is a file error, given as <see cref="Refused"/> with the
    /// library's message. Steps hold library calls and plain arithmetic only, so that an exception from the engine's
    /// own code is never taken for a broken file.</summary>
    internal static T FromLibrary<T>(Func<T> step)
    {
        try
        {
            return step();
        }
        catch (Exception e) when (e is not (Refused or OutOfMemoryException))
        {
            // the type as well: some of the library's messages name only a parameter
            throw new Refused($"the glTF library could not read the file ({e.GetType().Name}: {e.Message.Trim()})");
        }
    }

    /// <summary>The vertices one primitive gave a mesh node's <see cref="MeshBuilder"/>: builder vertex
    /// <see cref="First"/> + i is vertex i of <see cref="Primitive"/>, for i below <see cref="Count"/>.</summary>
    internal readonly record struct VertexRange(Gltf.MeshPrimitive Primitive, int First, int Count);

    /// <summary>The loader's own check of the library's nodes (see the class remarks): null when they are a forest
    /// within the limits, with each node's parent (-1: none) in <paramref name="parents"/>; otherwise why not.
    /// Reads only each node's child list; no recursion.</summary>
    internal static string? CheckNodeGraph(Gltf.ModelRoot root, out int[] parents)
    {
        parents = [];
        var nodes = root.LogicalNodes;
        var count = nodes.Count;
        if (count > GltfLimits.MaxNodes)
            return $"the file has {count} nodes, more than the {GltfLimits.MaxNodes} read";

        parents = new int[count];
        Array.Fill(parents, -1);
        for (var n = 0; n < count; n++)
        {
            try
            {
                foreach (var child in nodes[n].VisualChildren)
                {
                    var c = child.LogicalIndex;
                    if (c < 0 || c >= count || !ReferenceEquals(nodes[c], child))
                        return $"node {n} has a child that is not a node of the file";
                    if (parents[c] >= 0)
                        return $"node {c} is a child of both node {parents[c]} and node {n}";
                    parents[c] = n;
                }
            }
            catch (ArgumentOutOfRangeException)
            {
                // the library finds each child by its number as the list is walked
                return $"node {n} has a child that is not a node of the file";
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

    /// <summary>A node of the scene as read from the library: its index in the file, its parent's (-1: a node of the
    /// scene itself), its name, its local transform in glTF's space, and what its mesh builds (null: no mesh;
    /// without primitives when no geometry is read).</summary>
    readonly record struct NodeRead(int Index, int Parent, Gltf.Node Node, string Name, Vector3 Translation, Quaternion Rotation,
        Vector3 Scale, MeshPlan? Mesh);

    /// <summary>One read of one file: what the materials, skins and animations work with.</summary>
    internal sealed class Reading(ModelReadContext context)
    {
        readonly Brush _defaultBrush = new();
        readonly bool _animationOnly = (context.Hints & LoadHints.AnimationOnly) != 0;
        readonly string _folder = Path.GetDirectoryName(Path.GetFullPath(context.Path)) ?? "";
        readonly Dictionary<string, byte[]> _served = new(StringComparer.Ordinal);
        long _servedBytes;
        readonly Dictionary<int, MeshPlan> _plans = [];
        bool _skippedModes;

        /// <summary>The file, the hints, entity and texture making.</summary>
        public ModelReadContext Context { get; } = context;

        /// <summary>The file as the library read it. Its node graph has passed <see cref="CheckNodeGraph"/>; even so,
        /// ask a node only for its own properties and its children (see the class remarks), and ask the library
        /// inside <see cref="FromLibrary{T}"/>.</summary>
        public Gltf.ModelRoot Root { get; private set; } = null!;

        /// <summary>The entity of every node of the scene, by the node's index in the file
        /// (<c>LogicalIndex</c>). Nodes outside the scene have none.</summary>
        public Dictionary<int, Entity> EntityOfNode { get; } = [];

        /// <summary>Why each buffer or image file the model names was not read, in the order they were asked for
        /// (buffers before images); the library got no bytes for them.</summary>
        public List<string> NotServed { get; } = [];

        // ------------------------------------------------------------ where the materials, skins and animations come in

        /// <summary>The brush <paramref name="primitive"/>'s triangles are added with; it must live until the read
        /// ends. Here: a default white brush for every primitive (the materials replace this).</summary>
        internal Brush BrushFor(Gltf.MeshPrimitive primitive) => _defaultBrush;

        /// <summary>Called when a node's mesh has been built into <paramref name="model"/>:
        /// <paramref name="placed"/> lists every vertex copied into a surface, in the order they were added, with the
        /// index it had in the builder (<see cref="MeshBuilder.End"/>), and <paramref name="vertices"/> says which
        /// primitive each builder vertex came from and its index there. Later nodes of the tree do not exist yet.
        /// Here: nothing (the skins use it).</summary>
        internal void MeshNodeEnded(Model model, Gltf.Node node, List<(Surface Surface, int Source)> placed,
            List<VertexRange> vertices)
        {
        }

        /// <summary>Called when the whole tree stands under <paramref name="root"/>, every node's entity in
        /// <see cref="EntityOfNode"/>. Here: nothing (the animations use it).</summary>
        internal void TreeBuilt(Model root)
        {
        }

        // ------------------------------------------------------------ the read

        /// <summary>The file's tree, or null with the reason reported (the caller then frees what was made).</summary>
        public Model? File()
        {
            try
            {
                var root = Body();
                if (_skippedModes)
                    Context.Report("points and lines in the file are not drawn: only triangles, triangle strips and triangle fans are");
                return root;
            }
            catch (Refused e)
            {
                Context.Report(e.Message);
                return null;
            }
            finally
            {
                _defaultBrush.Free();   // the surfaces hold copies
            }
        }

        Model Body()
        {
            if (!GltfPrecheck.Check(Context.Data, out var problem))
                throw new Refused(problem!);
            var nodes = FromLibrary(ReadScene);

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
                    BuildMesh(model, read.Node, plan);
            }
            TreeBuilt(root);
            return root;
        }

        /// <summary>Everything read before the first entity is made: the file opened, its buffers and node graph
        /// checked, the scene's nodes in the order they are built (each before its children, children in file
        /// order) and the totals of what their meshes build.</summary>
        List<NodeRead> ReadScene()
        {
            Root = Open(Context.Data);
            for (var b = 0; b < Root.LogicalBuffers.Count; b++)
                if (Root.LogicalBuffers[b].Content is not { Length: > 0 })
                    throw new Refused(NotServed.Count > 0 ? NotServed[0] : $"buffer {b} of the file has no bytes");
            if (CheckNodeGraph(Root, out var parents) is { } problem)
                throw new Refused(problem);

            var nodes = new List<NodeRead>();
            long vertices = 0, triangles = 0;
            foreach (var n in SceneOrder(parents))
            {
                var node = Root.LogicalNodes[n];
                var (translation, rotation, scale) = TransformOf(node, n);
                var plan = node.Mesh is not { } mesh ? null : _animationOnly ? new MeshPlan() : PlanOf(mesh);
                nodes.Add(new NodeRead(n, parents[n], node, node.Name ?? "", translation, rotation, scale, plan));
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

        /// <summary>The library's file reader: the bytes of <paramref name="name"/>, or none with the reason noted in
        /// <see cref="NotServed"/>. Never throws, so that a missing image does not end the read.</summary>
        ArraySegment<byte> Serve(string? name)
        {
            if (ReadBeside(name, out var reason) is { } bytes)
                return new ArraySegment<byte>(bytes);
            NotServed.Add(reason);
            return new ArraySegment<byte>([]);
        }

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
                    reason = $"the file names \"{name}\", which is not a file beside the model: such names are not opened";
                    return null;
                }
                var path = FileNames.MatchExistingCase(Path.GetFullPath(Path.Combine(_folder, decoded)));
                if (!_served.TryGetValue(path, out var bytes))
                {
                    bytes = ModelLoader.ReadFile(path, ModelLoader.MaxFileBytes - Context.Data.Length - _servedBytes);
                    if (bytes is not null)
                    {
                        _served.Add(path, bytes);
                        _servedBytes += bytes.Length;
                    }
                }
                if (bytes is null)
                    reason = $"the file \"{name}\" beside the model is missing, cannot be read or is too large";
                return bytes;
            }
            catch (Exception e) when (e is ArgumentException or FormatException or IOException or NotSupportedException
                                          or UnauthorizedAccessException or System.Security.SecurityException)
            {
                reason = $"the file names \"{name}\", which is not a file name";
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

        /// <summary>The nodes of the scene, each before its children, a node's children in file order: the scene's
        /// own nodes first to last (see the class remarks, "The tree"). <paramref name="parents"/> is from
        /// <see cref="CheckNodeGraph"/>, which makes this walk finite.</summary>
        List<int> SceneOrder(int[] parents)
        {
            var roots = new List<int>();
            if (Root.LogicalScenes.Count > 0)
            {
                var listed = new HashSet<int>();
                foreach (var node in Root.DefaultScene.VisualChildren)
                {
                    var n = node.LogicalIndex;
                    if (parents[n] >= 0)
                        throw new Refused($"the scene lists node {n}, which is a child of node {parents[n]}");
                    if (!listed.Add(n))
                        throw new Refused($"the scene lists node {n} twice");
                    roots.Add(n);
                }
            }
            else
            {
                for (var n = 0; n < parents.Length; n++)
                    if (parents[n] < 0)
                        roots.Add(n);
            }

            var nodes = Root.LogicalNodes;
            var order = new List<int>();
            var stack = new Stack<int>();
            var children = new List<int>();
            for (var r = roots.Count - 1; r >= 0; r--) stack.Push(roots[r]);
            while (stack.Count > 0)
            {
                var n = stack.Pop();
                order.Add(n);
                children.Clear();
                foreach (var child in nodes[n].VisualChildren) children.Add(child.LogicalIndex);
                for (var c = children.Count - 1; c >= 0; c--) stack.Push(children[c]);
            }
            return order;
        }

        /// <summary>The node's local transform as a translation, a rotation (not of length zero) and a scale, in
        /// glTF's space.</summary>
        static (Vector3 Translation, Quaternion Rotation, Vector3 Scale) TransformOf(Gltf.Node node, int index)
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
            if (local.IsMatrix && !IsFinite(local.Matrix))
                throw new Refused($"node {index} has a matrix that is not finite numbers");
            if (!local.TryDecompose(out var scale, out var rotation, out var translation))
                throw new Refused($"node {index} has a matrix that is not a translation, a rotation and a scale");
            var length = rotation.Length();
            if (!IsFinite(scale) || !IsFinite(translation) || !float.IsFinite(length) || length == 0)
                throw new Refused($"node {index} has a transform that is not finite numbers");
            return (translation, rotation, scale);
        }

        static bool IsFinite(Vector2 v) => float.IsFinite(v.X) && float.IsFinite(v.Y);

        static bool IsFinite(Vector3 v) => float.IsFinite(v.X) && float.IsFinite(v.Y) && float.IsFinite(v.Z);

        static bool IsFinite(Vector4 v) => float.IsFinite(v.X) && float.IsFinite(v.Y) && float.IsFinite(v.Z) && float.IsFinite(v.W);

        static bool IsFinite(Matrix4x4 m) =>
            IsFinite(new Vector3(m.M11, m.M12, m.M13)) && IsFinite(new Vector3(m.M21, m.M22, m.M23))
            && IsFinite(new Vector3(m.M31, m.M32, m.M33)) && IsFinite(m.Translation);

        // ------------------------------------------------------------ meshes

        /// <summary>What <paramref name="mesh"/> builds, from its accessors' counts: no vertex or index is read.</summary>
        MeshPlan PlanOf(Gltf.Mesh mesh)
        {
            if (_plans.TryGetValue(mesh.LogicalIndex, out var plan))
                return plan;
            plan = new MeshPlan();
            _plans.Add(mesh.LogicalIndex, plan);
            foreach (var primitive in mesh.Primitives)
            {
                var mode = primitive.DrawPrimitiveType;
                if (mode is not (Gltf.PrimitiveType.TRIANGLES or Gltf.PrimitiveType.TRIANGLE_STRIP or Gltf.PrimitiveType.TRIANGLE_FAN))
                {
                    _skippedModes = true;
                    continue;
                }
                if (primitive.GetVertexAccessor(GltfNames.Position) is not { } position)
                    continue;
                var indices = primitive.GetIndexAccessor();
                var vertices = position.Count;
                var corners = indices?.Count ?? vertices;
                if (vertices < 0 || corners < 0)
                    throw new Refused($"mesh {mesh.LogicalIndex} has an accessor with a negative count");
                var triangles = mode == Gltf.PrimitiveType.TRIANGLES ? corners / 3 : Math.Max(corners - 2, 0);
                if (triangles == 0)
                    continue;
                plan.Primitives.Add(new PrimitivePlan(primitive, mode, position, indices, vertices, corners, triangles));
                plan.Vertices += vertices;
                plan.Triangles += triangles;
            }
            return plan;
        }

        void BuildMesh(Model model, Gltf.Node node, MeshPlan plan)
        {
            var builder = new MeshBuilder();
            var ranges = new List<VertexRange>(plan.Primitives.Count);
            var allHaveNormals = true;
            foreach (var p in plan.Primitives)
            {
                var (vertices, hasNormals) = FromLibrary(() => ReadVertices(p));
                var corners = FromLibrary(() => ReadCorners(p));
                var first = builder.VertexCount;
                foreach (ref readonly var vertex in vertices.AsSpan()) builder.AddVertex(vertex);
                ranges.Add(new VertexRange(p.Primitive, first, vertices.Length));
                allHaveNormals &= hasNormals;
                var brush = BrushFor(p.Primitive);
                for (var k = 0; k < corners.Length; k += 3)
                {
                    var (a, b, c) = GltfSpace.Corners(corners[k], corners[k + 1], corners[k + 2]);
                    builder.AddTriangle(first + a, first + b, first + c, brush);
                }
            }
            var placed = new List<(Surface Surface, int Source)>();
            builder.End(model, placed);
            if (!allHaveNormals)
                MeshOps.UpdateNormals(model);
            MeshNodeEnded(model, node, placed, ranges);
        }

        /// <summary>The values of one attribute, one per vertex of the primitive. The library's array is as long as
        /// the accessor says only when its buffer view holds that many.</summary>
        static IAccessorArray<T> Values<T>(IAccessorArray<T> values, int vertices, string attribute)
        {
            if (values.Count != vertices)
                throw new Refused($"a primitive has {values.Count} values of {attribute} in the file for {vertices} vertices");
            return values;
        }

        /// <summary>The primitive's vertices in the engine's space, and whether the file gives them normals.</summary>
        static (Surface.Vertex[] Vertices, bool HasNormals) ReadVertices(PrimitivePlan p)
        {
            var primitive = p.Primitive;
            var count = p.Vertices;
            var positions = Values(p.Position.AsVector3Array(), count, GltfNames.Position);
            var normals = primitive.GetVertexAccessor(GltfNames.Normal) is { } n ? Values(n.AsVector3Array(), count, GltfNames.Normal) : null;
            var coords0 = primitive.GetVertexAccessor(GltfNames.TexCoord0) is { } t0 ? Values(t0.AsVector2Array(), count, GltfNames.TexCoord0) : null;
            var coords1 = primitive.GetVertexAccessor(GltfNames.TexCoord1) is { } t1 ? Values(t1.AsVector2Array(), count, GltfNames.TexCoord1) : null;
            // three channels are given an alpha of one
            var colours = primitive.GetVertexAccessor(GltfNames.Color0) is { } c ? Values(c.AsColorArray(1), count, GltfNames.Color0) : null;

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
                    vertex.Argb = Argb(colour);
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
            {
                indices = accessor.AsIndicesArray();
                if (indices.Count != p.Corners)
                    throw new Refused($"a primitive has {indices.Count} indices in the file where its accessor says {p.Corners}");
            }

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

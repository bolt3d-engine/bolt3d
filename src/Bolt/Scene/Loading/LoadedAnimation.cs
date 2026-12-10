using Bolt.Scene.Animation;
using Bolt.Scene.Geom;

namespace Bolt.Scene.Loading;

/// <summary>
/// The animation a model file holds, as Blitz3D's loaders hand it to its animator (animator.cpp
/// <c>Animator(Object*, frames)</c>): the length in frames and, for every entity of the loaded tree, its keys. Plain
/// data for the animator, which plays it: <see cref="Attach"/> gives the root entity of the tree an
/// <see cref="Animator"/> built from it, also when the file has no keys (length 0, as Blitz3D's <c>AnimLength</c> of such
/// a mesh).
/// </summary>
/// <remarks>
/// <para><see cref="Nodes"/> are in animator.cpp <c>addObjs</c> order: the root, then each child's subtree in turn,
/// depth first. Each keeps three key lists as animation.cpp keeps them (<c>map&lt;int,Quat&gt;</c>): one key per frame,
/// sorted by frame, a key set again for the same frame replacing the earlier one. Frames are whole numbers as the file
/// gives them (the <c>.x</c> loader scales nothing: <c>AnimTicksPerSecond</c> is ignored, as in loader_x.cpp) and may be
/// negative.</para>
/// <para>Values are stored after the loader's conversion (<see cref="World.GetLoaderMatrix"/>): positions as
/// <see cref="BVector"/>, scales as <see cref="BVector"/> (loader_x.cpp makes every component positive, loader_3ds.cpp
/// keeps the signs), rotations as <see cref="BQuat"/> (w, then x, y, z): as the <c>.x</c> file stores them, not
/// normalized; for <c>.3ds</c> the accumulated axis-angle keys, normalized.</para>
/// </remarks>
internal sealed class LoadedAnimation
{
    public LoadedAnimation(int length, IReadOnlyList<LoadedNodeKeys> nodes, IReadOnlyList<LoadedSequence>? more = null)
    {
        Length = length;
        Nodes = nodes;
        MoreSequences = more ?? [];
    }

    /// <summary>Sequences 1, 2, ... after the first (<see cref="Length"/>, <see cref="Nodes"/>), for a file holding
    /// several animations; empty when it holds one.</summary>
    public IReadOnlyList<LoadedSequence> MoreSequences { get; }

    /// <summary>Blitz3D's <c>anim_len</c>: for <c>.x</c> the largest key frame read (0 without keys, and never below 0);
    /// for <c>.3ds</c> the keyframer header's length.</summary>
    public int Length { get; }

    /// <summary>Every entity of the tree with its keys (possibly none), root first (see remarks).</summary>
    public IReadOnlyList<LoadedNodeKeys> Nodes { get; }

    /// <summary>The animation a loader attached to <paramref name="root"/> (the data of its animator), or null; a copy's
    /// animator has none.</summary>
    public static LoadedAnimation? Of(Entity root) => root.Animator?.Loaded;

    /// <summary>Gives <paramref name="root"/> an animator playing <paramref name="animation"/> (replacing any): loader_x.cpp
    /// <c>e-&gt;setAnimator( d_new Animator( e,anim_len ) )</c>. Stopped and not posed; <see cref="ModelLoader.LoadAnimated"/>
    /// poses frame 0.</summary>
    public static void Attach(Entity root, LoadedAnimation animation) => root.Animator = new Animator(animation);

    /// <summary>A tree's animation with <paramref name="keys"/> for the entities that have some: every entity of
    /// <paramref name="root"/>'s tree in <c>addObjs</c> order.</summary>
    public static LoadedAnimation Build(Entity root, int length, IReadOnlyDictionary<Entity, LoadedNodeKeys> keys)
    {
        var nodes = new List<LoadedNodeKeys>();
        var stack = new Stack<Entity>();
        stack.Push(root);
        while (stack.Count > 0)
        {
            var e = stack.Pop();
            nodes.Add(keys.TryGetValue(e, out var k) ? k : new LoadedNodeKeys(e));
            var children = e.Children;
            for (var i = children.Count - 1; i >= 0; i--)
                stack.Push(children[i]);
        }
        return new LoadedAnimation(length, nodes);
    }
}

/// <summary>A further sequence of a <see cref="LoadedAnimation"/>: its length in frames and keys for the same entities
/// in the same order as <see cref="LoadedAnimation.Nodes"/>.</summary>
internal sealed record LoadedSequence(int Length, IReadOnlyList<LoadedNodeKeys> Nodes);

/// <summary>One entity's keys in a <see cref="LoadedAnimation"/> (animation.cpp <c>Animation</c>): frame to value,
/// sorted by frame, one per frame.</summary>
internal sealed class LoadedNodeKeys
{
    /// <summary>An entity without keys.</summary>
    public LoadedNodeKeys(Entity node) : this(node, [], [], [])
    {
    }

    LoadedNodeKeys(Entity node, SortedList<int, BVector> positions, SortedList<int, BVector> scales, SortedList<int, BQuat> rotations)
    {
        Node = node;
        Positions = positions;
        Scales = scales;
        Rotations = rotations;
    }

    /// <summary>The entity the keys move.</summary>
    public Entity Node { get; }

    public SortedList<int, BVector> Positions { get; }
    public SortedList<int, BVector> Scales { get; }
    public SortedList<int, BQuat> Rotations { get; }

    /// <summary>Collects keys in file order (a frame set again replaces its key) and sorts them once at the end, so a
    /// file listing its frames backwards costs no more than one listing them forwards.</summary>
    public sealed class Builder
    {
        readonly Dictionary<int, BVector> _positions = [];
        readonly Dictionary<int, BVector> _scales = [];
        readonly Dictionary<int, BQuat> _rotations = [];

        public void SetPosition(int frame, BVector value) => _positions[frame] = value;
        public void SetScale(int frame, BVector value) => _scales[frame] = value;
        public void SetRotation(int frame, BQuat value) => _rotations[frame] = value;

        public LoadedNodeKeys Build(Entity node) => new(node, new(_positions), new(_scales), new(_rotations));
    }
}

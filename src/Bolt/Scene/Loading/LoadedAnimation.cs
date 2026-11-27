using System.Runtime.CompilerServices;
using Bolt.Scene.Geom;

namespace Bolt.Scene.Loading;

/// <summary>
/// The animation a model file holds, as Blitz3D's loaders hand it to its animator (animator.cpp
/// <c>Animator(Object*, frames)</c>): the length in frames and, for every entity of the loaded tree, its keys. Plain
/// data for the animator, which plays it; attached to the root entity of a <see cref="ModelLoader.LoadAnimated"/> tree
/// (<see cref="Of"/>), also when the file has no keys (length 0, as Blitz3D's <c>AnimLength</c> of such a mesh).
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
    static readonly ConditionalWeakTable<Entity, LoadedAnimation> attached = [];

    public LoadedAnimation(int length, IReadOnlyList<LoadedNodeKeys> nodes)
    {
        Length = length;
        Nodes = nodes;
    }

    /// <summary>Blitz3D's <c>anim_len</c>: for <c>.x</c> the largest key frame read (0 without keys, and never below 0);
    /// for <c>.3ds</c> the keyframer header's length.</summary>
    public int Length { get; }

    /// <summary>Every entity of the tree with its keys (possibly none), root first (see remarks).</summary>
    public IReadOnlyList<LoadedNodeKeys> Nodes { get; }

    /// <summary>The animation attached to <paramref name="root"/> by a loader, or null.</summary>
    public static LoadedAnimation? Of(Entity root) => attached.TryGetValue(root, out var a) ? a : null;

    /// <summary>Attaches <paramref name="animation"/> to <paramref name="root"/> (replacing any).</summary>
    public static void Attach(Entity root, LoadedAnimation animation) => attached.AddOrUpdate(root, animation);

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

    /// <summary>animator.cpp <c>animate(1, 0, 0, 0)</c>, which bbLoadAnimMesh calls: <c>updateAnim</c> at time 0, so
    /// each entity with position, scale or rotation keys takes that kind's value at frame 0 (animation.cpp
    /// <c>getPosition</c>... at time 0).</summary>
    public void PoseAt(float time)
    {
        foreach (var n in Nodes)
        {
            if (n.Node.IsFreed)
                continue;
            if (n.Positions.Count > 0)
            {
                var p = LinearAt(n.Positions, time);
                n.Node.SetPosition(p.X, p.Y, p.Z);
            }
            if (n.Scales.Count > 0)
            {
                var s = LinearAt(n.Scales, time);
                n.Node.SetScale(s.X, s.Y, s.Z);
            }
            if (n.Rotations.Count > 0)
                n.Node.SetLocalRotation(SlerpAt(n.Rotations, time));
        }
    }

    /// <summary>The first key after frame <c>(int)time</c> (std::map <c>upper_bound</c>): its index, or the count.</summary>
    static int UpperBound<T>(SortedList<int, T> keys, float time)
    {
        var frame = (int)time;
        IList<int> frames = keys.Keys;
        int lo = 0, hi = frames.Count;
        while (lo < hi)
        {
            var mid = (lo + hi) >>> 1;
            if (frames[mid] <= frame) lo = mid + 1;
            else hi = mid;
        }
        return lo;
    }

    /// <summary>animation.cpp <c>getLinearValue</c>: before the first key its value, after the last the last's,
    /// between two keys the straight line.</summary>
    public static BVector LinearAt(SortedList<int, BVector> keys, float time)
    {
        var next = UpperBound(keys, time);
        if (next == 0) return keys.Values[0];
        var curr = next - 1;
        if (next == keys.Count) return keys.Values[curr];
        var delta = (time - keys.Keys[curr]) / (keys.Keys[next] - keys.Keys[curr]);
        return (keys.Values[next] - keys.Values[curr]) * delta + keys.Values[curr];
    }

    /// <summary>animation.cpp <c>getSlerpValue</c>: as <see cref="LinearAt"/>, by slerp between two keys.</summary>
    public static BQuat SlerpAt(SortedList<int, BQuat> keys, float time)
    {
        var next = UpperBound(keys, time);
        if (next == 0) return keys.Values[0];
        var curr = next - 1;
        if (next == keys.Count) return keys.Values[curr];
        var delta = (time - keys.Keys[curr]) / (keys.Keys[next] - keys.Keys[curr]);
        return keys.Values[curr].SlerpTo(keys.Values[next], delta);
    }
}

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

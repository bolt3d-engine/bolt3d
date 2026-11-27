using Bolt.Scene.Geom;

namespace Bolt.Scene.Animation;

/// <summary>
/// One entity's keys in one animation sequence: a port of blitz3d/animation.cpp <c>Animation</c>. Three key lists
/// (position, scale, rotation), each one key per whole frame, sorted by frame, a key set again for the same frame
/// replacing the earlier one; and the value at a time: before the first key the first key's value, after the last the
/// last's, between two keys the straight line (position, scale) or the slerp (rotation).
/// </summary>
/// <remarks>
/// <para>Blitz3D's <c>Animation</c> shares its key lists between copies and copies them on the first write. Here only the
/// keys an entity is collecting (<c>SetAnimKey</c>) are ever written; once an animator has taken them they are never
/// changed again, so animators and their copies share instances freely.</para>
/// <para>Which keys bracket a time: animation.cpp writes <c>upper_bound((int)time)</c>, but real Blitz3D 1.98 behaves as
/// if the time were compared with the frames without conversion (confirmed on Blitz3D 1.98: a time of -0.5 takes the
/// keys at -10 and 0, not 0 and 10; a NaN time takes the last key; -1e10 the first, 1e10 the last). That is what
/// <see cref="UpperBound{T}"/> does.</para>
/// </remarks>
internal sealed class AnimationKeys
{
    readonly SortedList<int, BVector> _positions;
    readonly SortedList<int, BVector> _scales;
    readonly SortedList<int, BQuat> _rotations;

    /// <summary>No keys.</summary>
    public AnimationKeys() : this([], [], [])
    {
    }

    /// <summary>Keys a loader read; the lists are taken, not copied, and must not change afterwards.</summary>
    public AnimationKeys(SortedList<int, BVector> positions, SortedList<int, BVector> scales, SortedList<int, BQuat> rotations)
    {
        _positions = positions;
        _scales = scales;
        _rotations = rotations;
    }

    /// <summary>animation.cpp <c>Animation(const Animation &amp;t, int first, int last)</c>: the keys of
    /// <paramref name="source"/> from frame <paramref name="first"/> to <paramref name="last"/> (both included), moved to
    /// start at frame 0.</summary>
    public AnimationKeys(AnimationKeys source, int first, int last) : this()
    {
        Extract(source._positions, _positions, first, last);
        Extract(source._scales, _scales, first, last);
        Extract(source._rotations, _rotations, first, last);
    }

    static void Extract<T>(SortedList<int, T> from, SortedList<int, T> into, int first, int last)
    {
        foreach (var (frame, value) in from)
        {
            if (frame < first || frame > last) continue;
            into[frame - first] = value;
        }
    }

    public int PositionKeyCount => _positions.Count;
    public int ScaleKeyCount => _scales.Count;
    public int RotationKeyCount => _rotations.Count;

    public void SetPositionKey(int frame, BVector position) => _positions[frame] = position;
    public void SetScaleKey(int frame, BVector scale) => _scales[frame] = scale;
    public void SetRotationKey(int frame, BQuat rotation) => _rotations[frame] = rotation;

    /// <summary>animation.cpp <c>getPosition</c>: (0, 0, 0) without keys.</summary>
    public BVector GetPosition(float time) => _positions.Count == 0 ? new BVector() : LinearAt(_positions, time);

    /// <summary>animation.cpp <c>getScale</c>: (1, 1, 1) without keys.</summary>
    public BVector GetScale(float time) => _scales.Count == 0 ? new BVector(1, 1, 1) : LinearAt(_scales, time);

    /// <summary>animation.cpp <c>getRotation</c>: the identity without keys.</summary>
    public BQuat GetRotation(float time) => _rotations.Count == 0 ? BQuat.Identity : SlerpAt(_rotations, time);

    /// <summary>The index of the first key whose frame is above <paramref name="time"/> (the count when none is), the
    /// comparison made as real Blitz3D makes it (see the remarks): exactly, and false for NaN.</summary>
    static int UpperBound<T>(SortedList<int, T> keys, float time)
    {
        IList<int> frames = keys.Keys;
        int lo = 0, hi = frames.Count;
        while (lo < hi)
        {
            var mid = (lo + hi) >>> 1;
            if ((double)time < frames[mid]) hi = mid;
            else lo = mid + 1;
        }
        return lo;
    }

    /// <summary>animation.cpp <c>getLinearValue</c>.</summary>
    static BVector LinearAt(SortedList<int, BVector> keys, float time)
    {
        var next = UpperBound(keys, time);
        if (next == 0) return keys.Values[0];
        var curr = next - 1;
        if (next == keys.Count) return keys.Values[curr];
        var delta = (time - keys.Keys[curr]) / (keys.Keys[next] - keys.Keys[curr]);
        return (keys.Values[next] - keys.Values[curr]) * delta + keys.Values[curr];
    }

    /// <summary>animation.cpp <c>getSlerpValue</c>.</summary>
    static BQuat SlerpAt(SortedList<int, BQuat> keys, float time)
    {
        var next = UpperBound(keys, time);
        if (next == 0) return keys.Values[0];
        var curr = next - 1;
        if (next == keys.Count) return keys.Values[curr];
        var delta = (time - keys.Keys[curr]) / (keys.Keys[next] - keys.Keys[curr]);
        return keys.Values[curr].SlerpTo(keys.Values[next], delta);
    }
}

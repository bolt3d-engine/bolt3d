using System.Numerics;
using Bolt.Scene.Geom;
using SharpGLTF.Reflection;
using Gltf = SharpGLTF.Schema2;

namespace Bolt.Scene.Loading;

/// <summary>
/// glTF animations as the sequences of the tree root's animator: animation i of the file is sequence i of the entity
/// <c>LoadAnimMesh</c> returns, keys at whole frames of 1/<see cref="GltfLimits.FramesPerSecond"/> s. One per read
/// (<see cref="GltfLoader.Reading"/>), made when the whole tree stands (<see cref="GltfLoader.Reading.TreeBuilt"/>);
/// the result is attached with <see cref="LoadedAnimation.Attach"/>. Not used for <see cref="LoadHints.Collapse"/>.
/// </summary>
/// <remarks>
/// <para><b>Which channels.</b> A channel on the translation, rotation or scale of a node of the loaded scene. One on
/// morph weights, on a node outside the scene, or on anything that is not a node is skipped without a word (its
/// accessors are not read). Where one animation has two channels on the same property of a node, the later one
/// counts.</para>
/// <para><b>Length.</b> A sequence is as long as the last key time of the channels it uses, times
/// <see cref="GltfLimits.FramesPerSecond"/>, rounded up after <see cref="Tolerance"/> is taken off, so that a
/// key at n/60 s written as a float (slightly more or less than that) is frame n. Time starts at 0. An animation
/// without such channels, and a file without animations, gives one sequence of length 0.</para>
/// <para><b>Keys.</b> Each channel is sampled at every frame f from 0 to the length, at f/60 s, as the glTF 2.0
/// specification interpolates (Appendix C): <c>STEP</c> the value of the last key at or before the time,
/// <c>LINEAR</c> the straight line between two keys (for a rotation the spherical one, the shorter way round),
/// <c>CUBICSPLINE</c> the cubic Hermite spline with the tangents scaled by the time between the two keys. A key
/// matches a frame within <see cref="Tolerance"/> (more for a later key). Before the first key the first value
/// holds, after the last the last. A rotation is made of length one after it is sampled. Each sample becomes a key in the engine's
/// space (<see cref="GltfSpace"/>); a property whose samples are all exactly equal keeps the key at frame 0 alone.
/// The interpolations are the loader's own: the glTF library's curve sampler does not scale a cubic spline's tangents
/// by the time between its keys, which the specification asks for.</para>
/// <para><b>Rest keys.</b> The engine's animator only touches properties that have keys, so a sequence that does not
/// move a property some other sequence moves would leave it wherever the previous one put it, where glTF expects it
/// at rest. So each sequence gets, for every (node, property) of a set that it does not move, one key at frame 0 with
/// the node's rest value as loaded: for an ordinary read the pairs some animation of the file moves; for
/// <see cref="LoadHints.AnimationOnly"/> (<see cref="Entity.LoadAnimSeq"/>) every node of the scene and all three
/// properties, so that sequences added to another tree put each of its bones the file has back at rest. The tree's
/// root, which a program places, never gets one.</para>
/// <para><b>Limits</b>, checked for the whole file before any channel is sampled: a sequence of more than
/// <see cref="GltfLimits.MaxAnimationFrames"/> frames; and more than <see cref="GltfLimits.MaxKeys"/> keys over all
/// sequences, counted as the length + 1 for each channel, the key times and values of each channel (a shared accessor
/// once for every channel that uses it, though it is read and held once), one for each rest key, and one for each
/// entity of the tree in each sequence (every sequence holds a key list for each, so a file of many small animations
/// is counted too). What a channel reads is counted before it is read.</para>
/// <para><b>Refused</b> (the file gives null): a key time that is negative or not a finite number, or times that
/// decrease; an input accessor that is not <c>SCALAR</c> floats or has no key; an output accessor that is not
/// <c>VEC3</c> (translation, scale) or <c>VEC4</c> (rotation), or whose count is not the number of keys (three times
/// that for <c>CUBICSPLINE</c>: in-tangent, value, out-tangent); an accessor its buffer view does not hold in full;
/// a value or tangent that is not a finite number, or a sample between finite keys that is not (a cubic spline can
/// overflow); a sampled rotation of length zero; the limits; and what makes the
/// library throw (an accessor, sampler or node the file does not have). The accessors' types and counts are checked
/// from their own numbers before their values are asked for, as the loader's vertex attributes are.</para>
/// </remarks>
internal sealed class GltfAnimations(GltfLoader.Reading reading)
{
    /// <summary>How far, in frames, a key time may be past a whole frame and still be that frame, near time 0 (see
    /// <see cref="Tolerance"/>).</summary>
    const double FrameTolerance = 1e-4;

    /// <summary>The part of a key's frame it may be past a whole frame and still be that frame: a float time's own
    /// error grows with the time (about 6e-8 of it), well inside this.</summary>
    const double RelativeFrameTolerance = 1e-6;

    /// <summary>How far a key at <paramref name="frame"/> (not negative) may be past a whole frame and still be that
    /// frame.</summary>
    static double Tolerance(double frame) => Math.Max(FrameTolerance, frame * RelativeFrameTolerance);

    /// <summary>Two rotations whose dot product is above this are interpolated along the straight line (normalized
    /// after): the sine of the angle between them is too small to divide by.</summary>
    const float NearlyOneRotation = 1 - 1e-6f;

    /// <summary>The node properties an animation moves.</summary>
    enum Property { Translation, Rotation, Scale }

    static readonly Property[] AllProperties = [Property.Translation, Property.Rotation, Property.Scale];

    /// <summary>What the read has cost so far, counted against <see cref="GltfLimits.MaxKeys"/> (<see cref="Spend"/>).</summary>
    long _keys;

    /// <summary>The key times in frames of each input accessor read, by its number: one accessor shared by many
    /// channels (a bone's translation, rotation and scale, usually) is read and held once.</summary>
    readonly Dictionary<int, double[]> _framesOfAccessor = [];

    /// <summary>A channel as the library gives it: the property (null: not one read here), the node's index (-1:
    /// none), the interpolation and the sampler's input and output accessor numbers (-1 when not asked for).</summary>
    readonly record struct ChannelRaw(Property? Property, int Node, Gltf.AnimationInterpolationMode Mode, int Input, int Output);

    /// <summary>A channel ready to be sampled: where it is in the file, the entity and property it moves, its
    /// interpolation, its key times in frames (not decreasing, at least one) and its output accessor (type and count
    /// checked).</summary>
    sealed record ChannelRead(int Animation, int Index, Entity Node, Property Property, Gltf.AnimationInterpolationMode Mode,
        double[] Frames, Gltf.Accessor Output);

    /// <summary>The file's animations over the tree under <paramref name="root"/>, every node's entity in
    /// <see cref="GltfLoader.Reading.EntityOfNode"/>.</summary>
    public LoadedAnimation Read(Model root)
    {
        var count = GltfLoader.FromLibrary(() => reading.Root.LogicalAnimations.Count);
        if (count == 0)
            return LoadedAnimation.Build(root, 0, new Dictionary<Entity, LoadedNodeKeys>());

        // everything is checked and counted before the first channel is sampled
        var entities = 1 + reading.EntityOfNode.Count;   // the root and every node of the scene
        var channels = new List<ChannelRead>[count];
        var lengths = new int[count];
        for (var a = 0; a < count; a++)
        {
            Spend(entities);
            (channels[a], lengths[a]) = ChannelsOf(a);
            Spend(channels[a].Count * (lengths[a] + 1L));
        }

        var rest = RestSet(channels);
        var moved = new HashSet<(Entity, Property)>[count];
        for (var a = 0; a < count; a++)
        {
            moved[a] = [.. channels[a].Select(c => (c.Node, c.Property))];
            Spend(rest.Count(pair => !moved[a].Contains(pair)));
        }

        var sequences = new LoadedAnimation[count];
        for (var a = 0; a < count; a++)
        {
            var builders = new Dictionary<Entity, LoadedNodeKeys.Builder>();
            LoadedNodeKeys.Builder BuilderOf(Entity e) => builders.TryGetValue(e, out var b) ? b : builders[e] = new();
            foreach (var channel in channels[a])
                Sample(channel, lengths[a], BuilderOf(channel.Node));
            foreach (var (entity, property) in rest)
                if (!moved[a].Contains((entity, property)))
                    SetRest(BuilderOf(entity), entity, property);
            sequences[a] = LoadedAnimation.Build(root, lengths[a],
                builders.ToDictionary(pair => pair.Key, pair => pair.Value.Build(pair.Key)));
        }
        return new LoadedAnimation(sequences[0].Length, sequences[0].Nodes,
            [.. sequences.Skip(1).Select(s => new LoadedSequence(s.Length, s.Nodes))]);
    }

    /// <summary>Adds <paramref name="count"/> to what the read costs (<see cref="_keys"/>, see the remarks,
    /// "Limits"); refused above <see cref="GltfLimits.MaxKeys"/>. Called before what it counts is made.</summary>
    void Spend(long count)
    {
        _keys += count;
        if (_keys > GltfLimits.MaxKeys)
            throw new GltfLoader.Refused($"the file's animations make more than the {GltfLimits.MaxKeys} keys read (a key "
                + "for every frame of every animated property, every key time and value a channel reads, and one for each "
                + "rest key and each node in each animation)");
    }

    /// <summary>The (node, property) pairs that get a rest key in every sequence that does not move them (see the
    /// remarks).</summary>
    List<(Entity, Property)> RestSet(List<ChannelRead>[] channels)
    {
        if ((reading.Context.Hints & LoadHints.AnimationOnly) != 0)
            return [.. reading.EntityOfNode.Values.SelectMany(e => AllProperties.Select(p => (e, p)))];
        var seen = new HashSet<(Entity, Property)>();
        var pairs = new List<(Entity, Property)>();
        foreach (var list in channels)
            foreach (var c in list)
                if (seen.Add((c.Node, c.Property)))
                    pairs.Add((c.Node, c.Property));
        return pairs;
    }

    static void SetRest(LoadedNodeKeys.Builder keys, Entity entity, Property property)
    {
        switch (property)
        {
            case Property.Translation: keys.SetPosition(0, entity.LocalPosition); break;
            case Property.Rotation: keys.SetRotation(0, entity.LocalRotation); break;
            default: keys.SetScale(0, entity.LocalScale); break;
        }
    }

    // ---------------------------------------------------------------- reading the channels

    /// <summary>The channels of animation <paramref name="a"/> that are sampled (the later of two on the same
    /// property), their times read and checked and their output accessors' types and counts checked, and the
    /// animation's length in frames.</summary>
    (List<ChannelRead> Channels, int Length) ChannelsOf(int a)
    {
        var raws = GltfLoader.FromLibrary(() => RawChannels(reading.Root.LogicalAnimations[a], a));
        var accessors = GltfLoader.FromLibrary(() => reading.Root.LogicalAccessors.Count);
        var used = new Dictionary<(Entity, Property), ChannelRead>();
        for (var c = 0; c < raws.Length; c++)
        {
            var raw = raws[c];
            if (raw.Property is not { } property || !reading.EntityOfNode.TryGetValue(raw.Node, out var entity))
                continue;
            foreach (var accessor in (ReadOnlySpan<int>)[raw.Input, raw.Output])
                if (accessor < 0 || accessor >= accessors)
                    throw new GltfLoader.Refused($"channel {c} of animation {a} names accessor {accessor}, which the file does not have");
            var frames = FramesOf(a, c, raw.Input);
            var output = Output(a, c, raw, property, frames.Length);
            used[(entity, property)] = new ChannelRead(a, c, entity, property, raw.Mode, frames, output);   // the later counts
        }
        double last = 0;
        foreach (var channel in used.Values)
            last = Math.Max(last, channel.Frames[^1]);   // times do not decrease
        var length = Math.Ceiling(last - Tolerance(last));
        if (length > GltfLimits.MaxAnimationFrames)
            throw new GltfLoader.Refused($"animation {a} is {length} frames long, more than the {GltfLimits.MaxAnimationFrames} "
                + $"frames read ({GltfLimits.FramesPerSecond} a second)");
        return ([.. used.Values], (int)Math.Max(length, 0));
    }

    /// <summary>Every channel of <paramref name="animation"/> as the library gives it; the sampler is asked for only
    /// on a channel whose property is read.</summary>
    static ChannelRaw[] RawChannels(Gltf.Animation animation, int a)
    {
        var channels = animation.Channels;
        var raws = new ChannelRaw[channels.Count];
        for (var c = 0; c < raws.Length; c++)
        {
            var channel = channels[c];
            Property? property = channel.TargetNodePath switch
            {
                Gltf.PropertyPath.translation => Property.Translation,
                Gltf.PropertyPath.rotation => Property.Rotation,
                Gltf.PropertyPath.scale => Property.Scale,
                _ => null,
            };
            var node = channel.TargetNode?.LogicalIndex ?? -1;
            if (property is null || node < 0)
            {
                raws[c] = new ChannelRaw(null, -1, default, -1, -1);
                continue;
            }
            // the sampler's own type is not public: its accessors are read through the library's reflection of it
            var sampler = channel.GetSamplerOrNull<float>()
                          ?? throw new GltfLoader.Refused($"channel {c} of animation {a} has no sampler");
            var fields = (IReflectionObject)sampler;
            raws[c] = new ChannelRaw(property, node, sampler.InterpolationMode,
                AccessorField(fields, GltfNames.SamplerInput, a, c), AccessorField(fields, GltfNames.SamplerOutput, a, c));
        }
        return raws;
    }

    static int AccessorField(IReflectionObject sampler, string name, int a, int c) =>
        sampler.TryGetField(name, out var field) && field.Value is int index
            ? index
            : throw new GltfLoader.Refused($"the sampler of channel {c} of animation {a} has no {name} accessor");

    /// <summary>The key times of a channel in frames, from its input accessor: checked to be <c>SCALAR</c> floats, at
    /// least one, before they are asked for; then finite, not negative and not decreasing.</summary>
    double[] FramesOf(int a, int c, int input)
    {
        var accessor = GltfLoader.FromLibrary(() => reading.Root.LogicalAccessors[input]);
        var (type, encoding, stated) = GltfLoader.FromLibrary(() => (accessor.Dimensions, accessor.Encoding, accessor.Count));
        if (type != Gltf.DimensionType.SCALAR || encoding != Gltf.EncodingType.FLOAT)
            throw new GltfLoader.Refused($"the key times of channel {c} of animation {a} are {type} {encoding}, not single floats");
        if (stated < 1)
            throw new GltfLoader.Refused($"channel {c} of animation {a} has no key");
        // counted for every channel, a shared accessor too (each channel is sampled over all its keys); read once
        Spend(stated);
        if (_framesOfAccessor.TryGetValue(input, out var cached))
            return cached;
        var (frames, held) = GltfLoader.FromLibrary(() =>
        {
            var values = accessor.AsScalarArray();
            var copy = new double[Math.Min(stated, values.Count)];
            for (var k = 0; k < copy.Length; k++) copy[k] = values[k];
            return (copy, values.Count);
        });
        if (held != stated)
            throw new GltfLoader.Refused($"the key times accessor of channel {c} of animation {a} says {stated} values, but the file holds {held}");
        for (var k = 0; k < frames.Length; k++)
        {
            var time = frames[k];
            if (!double.IsFinite(time) || time < 0)
                throw new GltfLoader.Refused($"key {k} of channel {c} of animation {a} has the time {(float)time}, which is negative or not a finite number");
            if (k > 0 && time * GltfLimits.FramesPerSecond < frames[k - 1])
                throw new GltfLoader.Refused($"the key times of channel {c} of animation {a} decrease at key {k}");
            frames[k] = time * GltfLimits.FramesPerSecond;
        }
        _framesOfAccessor.Add(input, frames);
        return frames;
    }

    /// <summary>The output accessor of a channel of <paramref name="keyCount"/> keys, its type and count checked
    /// (its values are not asked for here).</summary>
    Gltf.Accessor Output(int a, int c, in ChannelRaw raw, Property property, int keyCount)
    {
        var output = raw.Output;
        var accessor = GltfLoader.FromLibrary(() => reading.Root.LogicalAccessors[output]);
        var (type, stated) = GltfLoader.FromLibrary(() => (accessor.Dimensions, accessor.Count));
        var expected = property == Property.Rotation ? Gltf.DimensionType.VEC4 : Gltf.DimensionType.VEC3;
        if (type != expected)
            throw new GltfLoader.Refused($"the values of channel {c} of animation {a} are of type {type}, not {expected} as its "
                + $"{property.ToString().ToLowerInvariant()} must be");
        var values = (raw.Mode == Gltf.AnimationInterpolationMode.CUBICSPLINE ? 3L : 1L) * keyCount;
        if (stated != values)
            throw new GltfLoader.Refused($"channel {c} of animation {a} has {stated} values for {keyCount} keys "
                + $"({raw.Mode} needs {values})");
        Spend(stated);   // copied out when the channel is sampled
        return accessor;
    }

    /// <summary>The output values of <paramref name="channel"/> as four numbers each (x, y, z, 0 for a vector; x, y,
    /// z, w for a rotation), copied out of the library, all finite.</summary>
    static Vector4[] ValuesOf(ChannelRead channel)
    {
        var accessor = channel.Output;
        var stated = channel.Frames.Length * (channel.Mode == Gltf.AnimationInterpolationMode.CUBICSPLINE ? 3 : 1);
        var (values, held) = GltfLoader.FromLibrary(() =>
        {
            if (channel.Property == Property.Rotation)
            {
                var rotations = accessor.AsQuaternionArray();
                var copy = new Vector4[Math.Min(stated, rotations.Count)];
                for (var k = 0; k < copy.Length; k++) copy[k] = new Vector4(rotations[k].X, rotations[k].Y, rotations[k].Z, rotations[k].W);
                return (copy, rotations.Count);
            }
            var vectors = accessor.AsVector3Array();
            var vectorCopy = new Vector4[Math.Min(stated, vectors.Count)];
            for (var k = 0; k < vectorCopy.Length; k++) vectorCopy[k] = new Vector4(vectors[k], 0);
            return (vectorCopy, vectors.Count);
        });
        if (held != stated)
            throw new GltfLoader.Refused($"the values accessor of channel {channel.Index} of animation {channel.Animation} says "
                + $"{stated} values, but the file holds {held}");
        foreach (var v in values)
            if (!IsFinite(v))
                throw new GltfLoader.Refused($"channel {channel.Index} of animation {channel.Animation} has a value that is not a finite number");
        return values;
    }

    // ---------------------------------------------------------------- sampling

    /// <summary>Samples <paramref name="channel"/> at every frame from 0 to <paramref name="length"/> and gives
    /// <paramref name="keys"/> the samples in the engine's space (one key when they are all equal).</summary>
    static void Sample(ChannelRead channel, int length, LoadedNodeKeys.Builder keys)
    {
        var values = ValuesOf(channel);
        var rotation = channel.Property == Property.Rotation;
        var cubic = channel.Mode == Gltf.AnimationInterpolationMode.CUBICSPLINE;
        var frames = channel.Frames;
        var n = frames.Length;
        Vector4 ValueAt(int key) => values[cubic ? 3 * key + 1 : key];

        var samples = new Vector4[length + 1];
        var k = -1;   // the last key at or before the frame
        for (var f = 0; f <= length; f++)
        {
            while (k + 1 < n && frames[k + 1] - Tolerance(frames[k + 1]) <= f) k++;
            Vector4 v;
            if (k < 0) v = ValueAt(0);
            else if (k == n - 1 || channel.Mode == Gltf.AnimationInterpolationMode.STEP) v = ValueAt(k);
            else
            {
                var span = frames[k + 1] - frames[k];   // above 0: frames[k] - its tolerance <= f < frames[k + 1] - its tolerance
                var s = (float)Math.Clamp((f - frames[k]) / span, 0, 1);
                if (cubic)
                    v = Hermite(s, (float)(span / GltfLimits.FramesPerSecond), values[3 * k + 1], values[3 * k + 2],
                        values[3 * (k + 1) + 1], values[3 * (k + 1)]);
                else if (rotation)
                    v = Slerp(Unit(ValueAt(k), channel), Unit(ValueAt(k + 1), channel), s);
                else
                    v = Vector4.Lerp(ValueAt(k), ValueAt(k + 1), s);
            }
            // finite keys can still overflow between them (a cubic spline's large tangents)
            if (!IsFinite(v))
                throw new GltfLoader.Refused($"channel {channel.Index} of animation {channel.Animation} gives a value that is "
                    + $"not a finite number at frame {f}");
            samples[f] = rotation ? Unit(v, channel) : v;
        }

        var last = samples.AsSpan().ContainsAnyExcept(samples[0]) ? length : 0;
        for (var f = 0; f <= last; f++)
        {
            var v = samples[f];
            switch (channel.Property)
            {
                case Property.Translation: keys.SetPosition(f, GltfSpace.Point(new Vector3(v.X, v.Y, v.Z))); break;
                case Property.Rotation: keys.SetRotation(f, GltfSpace.Rotation(new Quaternion(v.X, v.Y, v.Z, v.W))); break;
                default: keys.SetScale(f, BVector.FromNumerics(new Vector3(v.X, v.Y, v.Z))); break;
            }
        }
    }

    /// <summary>The glTF 2.0 cubic spline between value <paramref name="v0"/> with out-tangent <paramref name="b0"/>
    /// and value <paramref name="v1"/> with in-tangent <paramref name="a1"/>, <paramref name="seconds"/> apart, at
    /// <paramref name="s"/> (0 to 1) of the way.</summary>
    static Vector4 Hermite(float s, float seconds, Vector4 v0, Vector4 b0, Vector4 v1, Vector4 a1)
    {
        float s2 = s * s, s3 = s2 * s;
        return (2 * s3 - 3 * s2 + 1) * v0 + seconds * (s3 - 2 * s2 + s) * b0 + (-2 * s3 + 3 * s2) * v1 + seconds * (s3 - s2) * a1;
    }

    /// <summary>The glTF 2.0 spherical linear interpolation between unit rotations <paramref name="a"/> and
    /// <paramref name="b"/> (x, y, z, w), the shorter way round.</summary>
    static Vector4 Slerp(Vector4 a, Vector4 b, float s)
    {
        var dot = Vector4.Dot(a, b);
        if (dot < 0)
        {
            b = -b;
            dot = -dot;
        }
        if (dot > NearlyOneRotation)
            return Vector4.Lerp(a, b, s);
        var angle = MathF.Acos(dot);
        var sin = MathF.Sin(angle);
        return MathF.Sin((1 - s) * angle) / sin * a + MathF.Sin(s * angle) / sin * b;
    }

    static bool IsFinite(Vector4 v) => float.IsFinite(v.X) && float.IsFinite(v.Y) && float.IsFinite(v.Z) && float.IsFinite(v.W);

    /// <summary><paramref name="q"/> (finite) made of length one, its length taken in double so that large parts do
    /// not overflow; refused when it has none.</summary>
    static Vector4 Unit(Vector4 q, ChannelRead channel)
    {
        var length = Math.Sqrt((double)q.X * q.X + (double)q.Y * q.Y + (double)q.Z * q.Z + (double)q.W * q.W);
        if (!(length > 0))
            throw new GltfLoader.Refused($"channel {channel.Index} of animation {channel.Animation} gives a rotation of length zero");
        return new Vector4((float)(q.X / length), (float)(q.Y / length), (float)(q.Z / length), (float)(q.W / length));
    }
}

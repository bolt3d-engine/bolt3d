using Bolt.Scene.Geom;
using Bolt.Scene.Loading;

namespace Bolt.Scene.Animation;

/// <summary>
/// Plays sequences of keys over a list of entities: a line-by-line port of blitz3d/animator.cpp. It belongs to the root
/// of what it animates (<see cref="Entity.Animator"/>), and holds, per entity of its list, that entity's keys for every
/// sequence; a sequence is a number of frames over those keys.
/// </summary>
/// <remarks>
/// <para>State as animator.cpp: the current sequence, mode (0 stopped, 1 loop, 2 ping-pong, 3 one-shot, any other value
/// plays without wrapping; bit 0x8000 while a transition runs), the sequence's length, time, speed, and the transition's
/// progress and speed. <see cref="Update"/> runs at the root's turn in <see cref="World.Update"/>.</para>
/// <para>Entities in the list that were freed are skipped (Blitz3D keeps a dangling pointer and its behaviour is
/// undefined); so is a slot a copy could not remap (see <see cref="Animator(Animator)"/>).</para>
/// <para>Comparisons that real Blitz3D's x87 code evaluates as true for NaN are reproduced where they were measured
/// (<c>!speed</c>, <c>trans&lt;=0</c>, the transition's <c>&lt;1</c>, the one-shot <c>&lt;0</c>; probe
/// <c>anim-nan</c>); the loop and ping-pong wraps give NaN either way.</para>
/// </remarks>
internal sealed class Animator
{
    const int ModeLoop = 1, ModePingPong = 2, ModeOneShot = 3, Transition = 0x8000;

    /// <summary>One entity's keys per sequence and its transition (animator.h <c>Anim</c>).</summary>
    sealed class Anim
    {
        public List<AnimationKeys> Keys = [];
        public bool Pos, Scl, Rot;
        public BVector SrcPos, DestPos, SrcScl, DestScl;
        public BQuat SrcRot, DestRot;
    }

    readonly List<int> _seqs;   // frames of each sequence (animator.h Seq)
    readonly List<Anim> _anims = [];
    readonly List<Entity?> _objs = [];

    int _seq, _mode, _seqLen;
    float _time, _speed, _transTime, _transSpeed;

    /// <summary>animator.cpp <c>Animator(Animator *t)</c>, made by <c>Object::copy</c>: the same sequences and keys over
    /// the copies of <paramref name="source"/>'s entities (each entity's <see cref="Entity.LastCopy"/>), stopped. An
    /// entity that was not copied with the tree keeps whatever its last copy was, as in Blitz3D. A freed entity (whose
    /// last copy may belong to an earlier copy: Blitz3D reads deleted memory there), one never copied, or one whose last
    /// copy was freed leaves an empty slot.</summary>
    public Animator(Animator source)
    {
        _seqs = [.. source._seqs];
        for (var k = 0; k < source._objs.Count; ++k)
        {
            _objs.Add(Live(source._objs[k]) && Live(source._objs[k]!.LastCopy) ? source._objs[k]!.LastCopy : null);
            _anims.Add(new Anim { Keys = [.. source._anims[k].Keys] });
        }
        Reset();
    }

    /// <summary>animator.cpp <c>Animator(Object *tree, int frames)</c>: animates <paramref name="tree"/> and its
    /// descendants as they are now (root, then each child's subtree in turn), with a first sequence of
    /// <paramref name="frames"/> made of the keys each of them has collected (<see cref="AddSeq"/>).</summary>
    public Animator(Entity tree, int frames)
    {
        _seqs = [];
        AddObjs(tree);
        for (var k = 0; k < _objs.Count; ++k) _anims.Add(new Anim());
        AddSeq(frames);
        Reset();
    }

    /// <summary>animator.cpp <c>Animator(const vector&lt;Object*&gt; &amp;objs, int frames)</c>: animates
    /// <paramref name="objects"/> (for a loader that animates a list it chose, as <c>.b3d</c> bones).</summary>
    public Animator(IReadOnlyList<Entity> objects, int frames)
    {
        _seqs = [];
        _objs.AddRange(objects);
        for (var k = 0; k < _objs.Count; ++k) _anims.Add(new Anim());
        AddSeq(frames);
        Reset();
    }

    /// <summary>The animator a loader builds for the tree it read (loader_x.cpp: keys set on each entity, then
    /// <c>Animator(root, anim_len)</c>): the nodes of <paramref name="loaded"/> in order, one sequence of
    /// <see cref="LoadedAnimation.Length"/> frames with their keys, then each of
    /// <see cref="LoadedAnimation.MoreSequences"/> in order as sequence 1, 2, ... A further sequence must list the same
    /// entities as the first, in the same order (<see cref="ArgumentException"/> otherwise).</summary>
    public Animator(LoadedAnimation loaded)
    {
        foreach (var more in loaded.MoreSequences)
        {
            if (more.Nodes.Count != loaded.Nodes.Count)
                throw new ArgumentException(
                    $"A further sequence has {more.Nodes.Count} nodes where the first has {loaded.Nodes.Count}.", nameof(loaded));
            for (var k = 0; k < more.Nodes.Count; ++k)
                if (!ReferenceEquals(more.Nodes[k].Node, loaded.Nodes[k].Node))
                    throw new ArgumentException($"Node {k} of a further sequence is another entity than node {k} of the first.",
                        nameof(loaded));
        }
        Loaded = loaded;
        _seqs = [loaded.Length];
        foreach (var n in loaded.Nodes)
        {
            _objs.Add(n.Node);
            _anims.Add(new Anim { Keys = [KeysOf(n)] });
        }
        foreach (var more in loaded.MoreSequences)
        {
            _seqs.Add(more.Length);
            for (var k = 0; k < _anims.Count; ++k)
                _anims[k].Keys.Add(KeysOf(more.Nodes[k]));
        }
        Reset();

        static AnimationKeys KeysOf(LoadedNodeKeys n) => new(n.Positions, n.Scales, n.Rotations);
    }

    /// <summary>The loader's data this animator was built from (null otherwise, copies included).</summary>
    public LoadedAnimation? Loaded { get; }

    /// <summary>animator.h <c>animSeq</c>.</summary>
    public int AnimSeq => _seq;

    /// <summary>animator.h <c>animLen</c>: the length of the sequence last played or set (0 before).</summary>
    public int AnimLen => _seqLen;

    /// <summary>animator.h <c>animTime</c>.</summary>
    public float AnimTime => _time;

    /// <summary>animator.h <c>animating</c>: playing or in a transition.</summary>
    public bool Animating => _mode != 0;

    /// <summary>animator.h <c>numSeqs</c>.</summary>
    public int SequenceCount => _seqs.Count;

    /// <summary>animator.h <c>getObjects</c> (an empty slot is null).</summary>
    public IReadOnlyList<Entity?> Objects => _objs;

    static bool Live(Entity? e) => e is { IsFreed: false };

    void Reset()
    {
        _seq = _mode = _seqLen = 0;
        _time = _speed = _transTime = _transSpeed = 0;
    }

    void AddObjs(Entity obj)
    {
        _objs.Add(obj);
        foreach (var child in obj.Children)
            AddObjs(child);
    }

    /// <summary>animator.cpp <c>addSeq</c>: a new sequence of <paramref name="frames"/> made of the keys each entity has
    /// collected, which it then starts collecting afresh.</summary>
    public void AddSeq(int frames)
    {
        _seqs.Add(frames);
        for (var k = 0; k < _objs.Count; ++k)
        {
            var obj = _objs[k];
            _anims[k].Keys.Add(Live(obj) ? obj!.TakeCollectedKeys() : new AnimationKeys());
        }
    }

    /// <summary>animator.cpp <c>addSeqs</c>: every sequence of <paramref name="source"/>, each entity here taking the keys
    /// of the first entity there with the same name (exact comparison), or none.</summary>
    public void AddSeqs(Animator source)
    {
        // animator.cpp searches the source's entities by name for every entity and sequence; the first of each name
        // is found once here.
        var firstOfName = new Dictionary<string, int>(StringComparer.Ordinal);
        for (var j = 0; j < source._objs.Count; ++j)
            if (Live(source._objs[j])) firstOfName.TryAdd(source._objs[j]!.Name, j);
        var from = new int[_objs.Count];
        for (var k = 0; k < _objs.Count; ++k)
            from[k] = Live(_objs[k]) && firstOfName.TryGetValue(_objs[k]!.Name, out var j) ? j : -1;

        for (var n = 0; n < source._seqs.Count; ++n)
        {
            _seqs.Add(source._seqs[n]);
            for (var k = 0; k < _objs.Count; ++k)
                _anims[k].Keys.Add(from[k] < 0 ? new AnimationKeys() : source._anims[from[k]].Keys[n]);
        }
    }

    /// <summary>animator.cpp <c>extractSeq</c>: a new sequence of <c>last - first</c> frames from the keys of sequence
    /// <paramref name="seq"/> between those frames. False (nothing added) for a sequence that does not exist, where
    /// Blitz3D reads past its lists and crashes.</summary>
    public bool ExtractSeq(int first, int last, int seq)
    {
        if (seq < 0 || seq >= _seqs.Count) return false;
        _seqs.Add(last - first);
        for (var k = 0; k < _objs.Count; ++k)
        {
            var keys = _anims[k].Keys[seq];
            _anims[k].Keys.Add(new AnimationKeys(keys, first, last));
        }
        return true;
    }

    void UpdateAnim()
    {
        for (var k = 0; k < _objs.Count; ++k)
        {
            var obj = _objs[k];
            if (!Live(obj)) continue;
            var keys = _anims[k].Keys[_seq];
            if (keys.PositionKeyCount != 0) obj!.SetLocalPosition(keys.GetPosition(_time));
            if (keys.ScaleKeyCount != 0) obj!.SetLocalScale(keys.GetScale(_time));
            if (keys.RotationKeyCount != 0) obj!.SetLocalRotation(keys.GetRotation(_time));
        }
    }

    void UpdateTrans()
    {
        for (var k = 0; k < _objs.Count; ++k)
        {
            var obj = _objs[k];
            if (!Live(obj)) continue;
            var anim = _anims[k];
            if (anim.Pos) obj!.SetLocalPosition((anim.DestPos - anim.SrcPos) * _transTime + anim.SrcPos);
            if (anim.Scl) obj!.SetLocalScale((anim.DestScl - anim.SrcScl) * _transTime + anim.SrcScl);
            if (anim.Rot) obj!.SetLocalRotation(anim.SrcRot.SlerpTo(anim.DestRot, _transTime));
        }
    }

    void BeginTrans()
    {
        for (var k = 0; k < _objs.Count; ++k)
        {
            var obj = _objs[k];
            var anim = _anims[k];
            if (!Live(obj))
            {
                anim.Pos = anim.Scl = anim.Rot = false;
                continue;
            }
            var keys = anim.Keys[_seq];
            if (anim.Pos = keys.PositionKeyCount != 0)
            {
                anim.SrcPos = obj!.LocalPosition;
                anim.DestPos = keys.GetPosition(_time);
            }
            if (anim.Scl = keys.ScaleKeyCount != 0)
            {
                anim.SrcScl = obj!.LocalScale;
                anim.DestScl = keys.GetScale(_time);
            }
            if (anim.Rot = keys.RotationKeyCount != 0)
            {
                anim.SrcRot = obj!.LocalRotation;
                anim.DestRot = keys.GetRotation(_time);
            }
        }
    }

    /// <summary>animator.cpp <c>setAnimTime</c>: stops and poses sequence <paramref name="seq"/> at
    /// <paramref name="time"/> wrapped into the sequence (<c>fmod</c>, then made positive; NaN for a sequence of 0
    /// frames). Ignored for <paramref name="seq"/> below 0 or above the count, as in Blitz3D; also ignored for
    /// <paramref name="seq"/> equal to the count, where Blitz3D reads past its lists and crashes.</summary>
    public void SetAnimTime(float time, int seq)
    {
        if (seq < 0 || seq >= _seqs.Count) return;

        _mode = 0;
        _speed = 0;
        _seq = seq;
        _seqLen = _seqs[_seq];

        // Ok, mod the anim time!
        _time = FMod(time, _seqLen);
        if (_time < 0) _time += _seqLen;

        UpdateAnim();
    }

    /// <summary>animator.cpp <c>animate</c>. Mode 0 with speed 0 stops; a sequence that does not exist is ignored; the
    /// time starts at 0 (at the end for a negative speed). Without a transition the entities are posed at once (and
    /// speed 0 stops again); with one they blend from where they are to that pose over <paramref name="trans"/>
    /// frames.</summary>
    public void Animate(int mode, float speed, int seq, float trans)
    {
        if (mode == 0 && BGeom.IsZeroX87(speed)) { _mode = 0; return; }   // measured: Animate e,1,NaN stops at once

        if (seq < 0 || seq >= _seqs.Count) return;

        _seq = seq;
        _mode = mode;
        _seqLen = _seqs[_seq];
        _speed = speed;
        _time = _speed >= 0 ? 0 : _seqLen;

        if (LessOrEqualX87(trans, 0))
        {
            UpdateAnim();
            if (BGeom.IsZeroX87(_speed)) _mode = 0;
            return;
        }

        _mode |= Transition;
        _transTime = 0;
        _transSpeed = 1 / trans;
        BeginTrans();
    }

    /// <summary>animator.cpp <c>update</c>: advances the transition or the time by <paramref name="elapsed"/> and poses
    /// the entities.</summary>
    public void Update(float elapsed)
    {
        if (_mode == 0) return;

        if ((_mode & Transition) != 0)
        {
            _transTime += _transSpeed * elapsed;
            if (BGeom.LessX87(_transTime, 1))   // measured: a NaN elapsed mid-transition poses NaN and stays in it
            {
                UpdateTrans();
                return;
            }
            _mode &= 0x7fff;
            if (_mode == 0 || BGeom.IsZeroX87(_speed))   // measured: a transition with a NaN speed stops when it ends
            {
                UpdateAnim();
                _mode = 0;
                return;
            }
        }

        // do anim...
        _time += _speed * elapsed;

        switch (_mode)
        {
            case ModeLoop:
                _time = FMod(_time, _seqLen);
                if (_time < 0) _time += _seqLen;
                break;
            case ModePingPong:
                _time = FMod(_time, _seqLen * 2);
                if (_time < 0) _time += _seqLen * 2;
                if (_time >= _seqLen) { _time = _seqLen - (_time - _seqLen); _speed = -_speed; }
                break;
            case ModeOneShot:
                if (BGeom.LessX87(_time, 0)) { _time = 0; _mode = 0; }   // measured: a NaN time ends at 0
                else if (_time >= _seqLen) { _time = _seqLen; _mode = 0; }
                break;
        }

        UpdateAnim();
    }

    /// <summary>C++ <c>a &lt;= b</c> as the Blitz3D 1.98 binary evaluates it: true when either side is NaN (measured:
    /// <c>Animate e,1,1,0,NaN</c> poses at once, as with no transition).</summary>
    static bool LessOrEqualX87(float a, float b) => !(a > b);

    /// <summary>C's <c>fmod</c> in double, as animator.cpp calls it with a float and an int.</summary>
    static float FMod(float x, int y) => (float)((double)x % y);
}

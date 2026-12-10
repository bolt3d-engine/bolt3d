using Bolt.Scene.Animation;
using Bolt.Scene.Geom;
using Bolt.Scene.Loading;

namespace Bolt.Scene;

/// <summary>
/// Animation on any entity: the entity's own keys (Blitz3D's <c>SetAnimKey</c>) and its animator (object.cpp
/// <c>anim</c>, <c>animator</c>), with the logic of the animation command bodies of bbruntime/bbblitz3d.cpp.
/// </summary>
/// <remarks>
/// <para>An entity has an animation (<see cref="HasAnimation"/>) after <see cref="AddAnimSeq"/>, or when it is the root of
/// a tree loaded by <see cref="ModelLoader.LoadAnimated"/>. The animator moves the entity and its descendants as they
/// were when it was made (a child added later is not animated by it), and plays at the entity's turn in
/// <see cref="World.Update"/>, before its collisions. Only the entity that has the animation answers these members:
/// a child of a loaded model has none of its own.</para>
/// <para>Times are in frames; one <see cref="World.Update"/> advances the time by its elapsed value times the speed.</para>
/// </remarks>
public abstract partial class Entity
{
    AnimationKeys? _collectedKeys;

    /// <summary>object.cpp <c>animator</c>: what animates this entity's tree, or null. Set by loaders and
    /// <see cref="AddAnimSeq"/>; a copy gets its own (see <see cref="Copy"/>).</summary>
    internal Animator? Animator { get; set; }

    /// <summary>object.cpp <c>last_copy</c>: the copy made of this entity by the last <see cref="Copy"/> that copied it
    /// (null before), through which a copied animator finds the entities it animates.</summary>
    internal Entity? LastCopy { get; private set; }

    internal BVector LocalPosition => _localPos;
    internal BVector LocalScale => _localScale;
    internal BQuat LocalRotation => _localRot;

    /// <summary>The keys this entity has collected with <see cref="SetAnimKey"/> since the last sequence took them; this
    /// entity starts collecting afresh (animator.cpp <c>addSeq</c>: <c>getAnimation</c>, then
    /// <c>setAnimation(Animation())</c>).</summary>
    internal AnimationKeys TakeCollectedKeys()
    {
        var keys = _collectedKeys ?? new AnimationKeys();
        _collectedKeys = null;
        return keys;
    }

    /// <summary>object.cpp <c>copy</c>: remembers <paramref name="copy"/> as this entity's last copy, before the
    /// children are copied.</summary>
    void RememberCopy(Entity copy) => LastCopy = copy;

    /// <summary>Called when this entity is freed: it no longer names a copy, so no later animator copy can be remapped
    /// through it onto a tree it does not belong to.</summary>
    void ForgetCopy() => LastCopy = null;

    /// <summary>object.cpp <c>copy</c>, after the children: the copy's animator over the copied entities (made once the
    /// whole tree is copied, see <see cref="CopyTree"/>).</summary>
    void CopyAnimatorTo(Entity copy)
    {
        if (Animator is not null) copy.Animator = new Animator(Animator);
    }

    /// <summary>object.cpp <c>animate</c>, the start of <c>beginUpdate</c>.</summary>
    void AdvanceAnimation(float elapsed) => Animator?.Update(elapsed);

    // ------------------------------------------------------------------ commands (bbblitz3d.cpp)

    /// <summary>Whether this entity has an animation (an animator): the other members below need one.</summary>
    public bool HasAnimation
    {
        get { ThrowIfFreed(); return Animator is not null; }
    }

    /// <summary>The number of sequences (0 without an animation). Sequence numbers run from 0 to one less.</summary>
    public int AnimSeqCount
    {
        get { ThrowIfFreed(); return Animator?.SequenceCount ?? 0; }
    }

    /// <summary>Blitz3D's <c>SetAnimKey</c>: keys at <paramref name="frame"/> holding this entity's current local
    /// position, rotation and scale (each when its flag is set), collected for the next <see cref="AddAnimSeq"/> of this
    /// entity or of an ancestor making its first animation. A key set again at the same frame replaces it.</summary>
    public void SetAnimKey(int frame, bool position = true, bool rotation = true, bool scale = true)
    {
        ThrowIfFreed();
        var keys = _collectedKeys ??= new AnimationKeys();
        if (position) keys.SetPositionKey(frame, _localPos);
        if (rotation) keys.SetRotationKey(frame, _localRot);
        if (scale) keys.SetScaleKey(frame, _localScale);
    }

    /// <summary>Blitz3D's <c>AddAnimSeq</c>: a new sequence of <paramref name="length"/> frames made of the keys collected
    /// so far by every entity the animation moves. The first call gives this entity its animation, over itself and its
    /// descendants as they are now. Returns the new sequence's number. Nothing is posed or played.</summary>
    public int AddAnimSeq(int length)
    {
        ThrowIfFreed();
        if (Animator is { } a) a.AddSeq(length);
        else Animator = new Animator(this, length);
        return Animator.SequenceCount - 1;
    }

    /// <summary>Blitz3D's <c>ExtractAnimSeq</c>: a new sequence from the keys of <paramref name="sequence"/> between frames
    /// <paramref name="first"/> and <paramref name="last"/>, moved to start at frame 0, <c>last - first</c> frames long
    /// (negative when <paramref name="last"/> is below <paramref name="first"/>, as in Blitz3D). Returns its number; -1
    /// without an animation, and -1 with nothing added for a <paramref name="sequence"/> that does not exist (real
    /// Blitz3D crashes there).</summary>
    public int ExtractAnimSeq(int first, int last, int sequence = 0)
    {
        ThrowIfFreed();
        if (Animator is not { } a) return -1;
        return a.ExtractSeq(first, last, sequence) ? a.SequenceCount - 1 : -1;
    }

    /// <summary>Blitz3D's <c>LoadAnimSeq</c>: adds every sequence of the model file at <paramref name="path"/> (read with
    /// the loader's "animation only" hint: no geometry, no textures), each entity of this animation taking the keys of
    /// the first node of the file with the same name (exactly), or none. The file's entities are freed. Returns the
    /// number of the last sequence (unchanged when the file cannot be read or has no animation); -1 without an
    /// animation, and then the file is not read.</summary>
    public int LoadAnimSeq(string path, string? currentDirectory = null)
    {
        ThrowIfFreed();
        ArgumentNullException.ThrowIfNull(path);
        if (Animator is not { } a) return -1;
        if (ModelLoader.Read(World, path, LoadHints.AnimationOnly, currentDirectory, command: ModelLoader.LoadAnimSeqCommand) is { } t)
        {
            try
            {
                if (t.Animator is { } p) a.AddSeqs(p);
            }
            finally
            {
                t.Free();
            }
        }
        return a.SequenceCount - 1;
    }

    /// <summary>Blitz3D's <c>Animate</c>: plays <paramref name="sequence"/> from its start (from its end for a negative
    /// <paramref name="speed"/>) in <paramref name="mode"/> 1 loop, 2 ping-pong or 3 one-shot (0 poses the start and
    /// stops; mode 0 with speed 0 only stops), blending over <paramref name="transition"/> frames from the current pose
    /// when it is above 0. A <paramref name="sequence"/> that does not exist is ignored. False without an animation
    /// (Blitz3D: the runtime error "Entity has no animation").</summary>
    public bool Animate(int mode = 1, float speed = 1, int sequence = 0, float transition = 0)
    {
        ThrowIfFreed();
        if (Animator is not { } a) return false;
        a.Animate(mode, speed, sequence, transition);
        return true;
    }

    /// <summary>Blitz3D's <c>SetAnimTime</c>: stops and poses <paramref name="sequence"/> at <paramref name="time"/>
    /// wrapped into the sequence. A <paramref name="sequence"/> that does not exist is ignored (Blitz3D crashes for one
    /// equal to <see cref="AnimSeqCount"/>). False without an animation (Blitz3D: the runtime error "Entity has not
    /// animation").</summary>
    public bool SetAnimTime(float time, int sequence = 0)
    {
        ThrowIfFreed();
        if (Animator is not { } a) return false;
        a.SetAnimTime(time, sequence);
        return true;
    }

    /// <summary>Blitz3D's <c>AnimSeq</c>: the sequence last played or set (0 before), -1 without an animation.</summary>
    public int AnimSeq
    {
        get { ThrowIfFreed(); return Animator?.AnimSeq ?? -1; }
    }

    /// <summary>Blitz3D's <c>AnimLength</c>: the length in frames of the sequence last played or set (0 before any, a
    /// loaded model's first sequence after loading), -1 without an animation.</summary>
    public int AnimLength
    {
        get { ThrowIfFreed(); return Animator?.AnimLen ?? -1; }
    }

    /// <summary>Blitz3D's <c>AnimTime</c>: the current time in frames (NaN for a sequence of 0 frames once played),
    /// -1 without an animation.</summary>
    public float AnimTime
    {
        get { ThrowIfFreed(); return Animator?.AnimTime ?? -1; }
    }

    /// <summary>Blitz3D's <c>Animating</c>: whether a sequence or a transition is playing.</summary>
    public bool Animating
    {
        get { ThrowIfFreed(); return Animator?.Animating ?? false; }
    }
}

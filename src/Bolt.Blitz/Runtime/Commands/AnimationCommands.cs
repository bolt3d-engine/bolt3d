using Bolt.Scene;

namespace Bolt.Blitz;

/// <summary>The animation commands of bbblitz3d.cpp: SetAnimKey, AddAnimSeq, ExtractAnimSeq, Animate, SetAnimTime and the
/// reads AnimSeq, AnimTime, AnimLength, Animating (LoadAnimSeq is in <see cref="LoadingCommands"/>). Thin: the scene layer's
/// animator (<see cref="Entity.Animate"/> and the other members) does the work and plays at UpdateWorld. Only the entity
/// that has the animation (the root of a loaded model, or the entity AddAnimSeq was called on) answers: a child of it has
/// none.
///
/// Errors: Animate and SetAnimTime on an entity without an animation raise Blitz3D's texts ("Entity has no animation",
/// "Entity has not animation", sic), which it raises in both builds. SetAnimTime with a sequence number equal to the
/// number of sequences, and ExtractAnimSeq from a sequence that does not exist, crash real Blitz3D (it reads past its
/// list); Bolt raises "Animation sequence does not exist". Other sequence numbers out of range are ignored, as in Blitz3D.
/// Values confirmed on Blitz3D 1.98 (Bolt.Blitz.SmokeTests World3DAnimationTests).</summary>
[BlitzCommands]
public static class AnimationCommands
{
    const string NoSequence = "Animation sequence does not exist";

    static Blitz3DState S(BlitzRuntime runtime) => Blitz3DState.Of(runtime);

    static Entity E(BlitzRuntime runtime, int entity) => S(runtime).Entity(entity);

    /// <summary>SetAnimKey: keys at the frame from the entity's current local position, rotation and scale (each when its
    /// flag is not 0), for the next AddAnimSeq of the entity or of an ancestor making its first animation.</summary>
    [BlitzCommand] public static void SetAnimKey(BlitzRuntime runtime, int entity, int frame, int pos_key = 1, int rot_key = 1,
        int scale_key = 1) =>
        E(runtime, entity).SetAnimKey(frame, pos_key != 0, rot_key != 0, scale_key != 0);

    /// <summary>AddAnimSeq: a sequence of the keys collected so far; the first one gives the entity its animation over
    /// itself and its descendants. Returns the sequence's number.</summary>
    [BlitzCommand] public static int AddAnimSeq(BlitzRuntime runtime, int entity, int length) =>
        E(runtime, entity).AddAnimSeq(length);

    /// <summary>ExtractAnimSeq: a new sequence from frames first..last of the given one; its number, or -1 without an
    /// animation.</summary>
    [BlitzCommand] public static int ExtractAnimSeq(BlitzRuntime runtime, int entity, int first_frame, int last_frame,
        int anim_seq = 0)
    {
        var e = E(runtime, entity);
        if (e.HasAnimation && (anim_seq < 0 || anim_seq >= e.AnimSeqCount))
            throw new BlitzRuntimeException(NoSequence);
        return e.ExtractAnimSeq(first_frame, last_frame, anim_seq);
    }

    /// <summary>Animate: plays the sequence in mode 1 loop, 2 ping-pong, 3 one-shot (0 stops), blending over the
    /// transition.</summary>
    [BlitzCommand] public static void Animate(BlitzRuntime runtime, int entity, int mode = 1, float speed = 1, int sequence = 0,
        float transition = 0)
    {
        if (!E(runtime, entity).Animate(mode, speed, sequence, transition))
            throw new BlitzRuntimeException("Entity has no animation");
    }

    /// <summary>SetAnimTime: stops and poses the sequence at the time (wrapped into the sequence).</summary>
    [BlitzCommand] public static void SetAnimTime(BlitzRuntime runtime, int entity, float time, int anim_seq = 0)
    {
        var e = E(runtime, entity);
        if (!e.HasAnimation)
            throw new BlitzRuntimeException("Entity has not animation");
        if (anim_seq == e.AnimSeqCount)
            throw new BlitzRuntimeException(NoSequence);
        e.SetAnimTime(time, anim_seq);
    }

    /// <summary>AnimSeq: the sequence last played or set; -1 without an animation.</summary>
    [BlitzCommand] public static int AnimSeq(BlitzRuntime runtime, int entity) => E(runtime, entity).AnimSeq;

    /// <summary>AnimTime: the time in frames; -1 without an animation. A sequence of 0 frames played in a looping mode or
    /// set gives NaN (Blitz3D's result, kept, with a debug warning).</summary>
    [BlitzCommand] public static float AnimTime(BlitzRuntime runtime, int entity)
    {
        var time = E(runtime, entity).AnimTime;
        if (float.IsNaN(time))
            S(runtime).WarnOnce(nameof(AnimTime), "AnimTime produced NaN: the sequence has 0 frames, or a time or speed was NaN");
        return time;
    }

    /// <summary>AnimLength: the length of the sequence last played or set; -1 without an animation.</summary>
    [BlitzCommand] public static int AnimLength(BlitzRuntime runtime, int entity) => E(runtime, entity).AnimLength;

    /// <summary>Animating: 1 while a sequence or a transition plays.</summary>
    [BlitzCommand] public static int Animating(BlitzRuntime runtime, int entity) => E(runtime, entity).Animating ? 1 : 0;
}

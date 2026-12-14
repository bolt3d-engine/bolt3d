using Bolt.Scene;

namespace Bolt.Blitz;

/// <summary>The MD2 commands of bbblitz3d.cpp: LoadMD2, AnimateMD2, MD2AnimTime, MD2AnimLength and MD2Animating. Thin: the
/// scene layer's <see cref="World.LoadMd2"/> reads the file and <see cref="Md2Model"/> keeps the model's own clock, which
/// UpdateWorld advances (apart from the entity animation of Animate and AnimTime, which an MD2 model does not have). The file
/// name follows <see cref="BlitzPath"/> (relative to the run's current directory, which ChangeDir moves); a missing or
/// unreadable file, one that is not an MD2 file, or one with no frames gives 0. An MD2 model is a model (EntityClass
/// "MD2"; EntityTexture, EntityColor and the other model commands apply) but not a mesh.
///
/// Errors: the four commands on a model take debugMD2's checks, "Entity is not a model" then "Entity is not an MD2
/// Model". Values confirmed on Blitz3D 1.98 (Bolt.Blitz.SmokeTests World3DMd2Tests).</summary>
[BlitzCommands]
public static class Md2Commands
{
    static Blitz3DState S(BlitzRuntime runtime) => Blitz3DState.Of(runtime);

    /// <summary>The MD2 model of a handle (debugMD2): "Entity does not exist", then "Entity is not a model", then
    /// "Entity is not an MD2 Model".</summary>
    static Md2Model M(BlitzRuntime runtime, int md2) =>
        S(runtime).Model(md2) as Md2Model ?? throw new BlitzRuntimeException("Entity is not an MD2 Model");

    /// <summary>LoadMD2: the file's model under the parent (checked first: debugParent), stopped at frame 0; 0 when the
    /// file cannot be loaded, also when the loader fails unexpectedly or runs out of memory
    /// (<see cref="LoadingCommands.Guarded"/>, with a debug warning).</summary>
    [BlitzCommand] public static int LoadMD2(BlitzRuntime runtime, string file, int parent = 0)
    {
        var state = S(runtime);
        var p = state.Parent(parent);
        return state.HandleOf(LoadingCommands.Guarded(state, nameof(LoadMD2), file,
            () => state.World.LoadMd2(BlitzPath.ResolveForReading(runtime, file), p), () => null));
    }

    /// <summary>AnimateMD2: plays frames first_frame..last_frame in mode 1 loop, 2 ping-pong, 3 one-shot (0 stops),
    /// blending from the pose drawn over <paramref name="transition"/> updates.</summary>
    [BlitzCommand] public static void AnimateMD2(BlitzRuntime runtime, int md2, int mode = 1, float speed = 1,
        int first_frame = 0, int last_frame = 9999, float transition = 0) =>
        M(runtime, md2).AnimateMd2(mode, speed, first_frame, last_frame, transition);

    /// <summary>MD2AnimTime: the current frame with its fraction. A NaN elapsed time given to UpdateWorld, or a speed
    /// times it that is not a number, gives NaN (Blitz3D's result, kept, with a debug warning).</summary>
    [BlitzCommand] public static float MD2AnimTime(BlitzRuntime runtime, int md2)
    {
        var time = M(runtime, md2).Md2AnimTime;
        if (float.IsNaN(time))
            S(runtime).WarnOnce(nameof(MD2AnimTime),
                "MD2AnimTime produced NaN: an UpdateWorld elapsed time, or the speed times it, was NaN");
        return time;
    }

    /// <summary>MD2AnimLength: the number of frames in the file.</summary>
    [BlitzCommand] public static int MD2AnimLength(BlitzRuntime runtime, int md2) => M(runtime, md2).Md2AnimLength;

    /// <summary>MD2Animating: 1 while playing or blending a transition.</summary>
    [BlitzCommand] public static int MD2Animating(BlitzRuntime runtime, int md2) => M(runtime, md2).Md2Animating ? 1 : 0;
}

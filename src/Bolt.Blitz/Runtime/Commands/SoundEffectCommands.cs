using Bolt.Audio;

namespace Bolt.Blitz;

/// <summary>Bolt's own sound commands: muffling a channel, and a reverb everything is heard in. Amounts run from 0 to 1
/// (outside values are cut to that, NaN is 0). Channels are resolved as the other channel commands do.</summary>
[BlitzCommands(Extension = true)]
public static class SoundEffectCommands
{
    static BlitzAudio A(BlitzRuntime runtime) => BlitzAudio.Of(runtime);

    [BlitzCommand] public static void ChannelLowPass(BlitzRuntime runtime, int channel, float amount)
    {
        if (A(runtime).Channel(channel) is { } c) c.LowPass = amount;
        WarnWithoutEffects(runtime);
    }

    [BlitzCommand] public static void ChannelHighPass(BlitzRuntime runtime, int channel, float amount)
    {
        if (A(runtime).Channel(channel) is { } c) c.HighPass = amount;
        WarnWithoutEffects(runtime);
    }

    [BlitzCommand] public static void ChannelReverb(BlitzRuntime runtime, int channel, float amount)
    {
        if (A(runtime).Channel(channel) is { } c) c.ReverbSend = amount;
        WarnWithoutEffects(runtime);
    }

    [BlitzCommand] public static void SoundReverb(BlitzRuntime runtime, int sound, float amount)
    {
        if (A(runtime).Sound(sound) is { } s) s.Sound.ReverbSend = amount;
        WarnWithoutEffects(runtime);
    }

    [BlitzCommand] public static void WorldReverb(BlitzRuntime runtime, string preset, float mix = 1)
    {
        var name = ReverbNames.Canonical(preset) ?? throw new BlitzRuntimeException(
            $"WorldReverb: there is no reverb \"{preset}\". The names are {string.Join(", ", ReverbNames.All)}, or \"\" for none");
        A(runtime).SetWorldReverb(name, mix);
        WarnWithoutEffects(runtime);
    }

    /// <summary>A sound device that cannot filter or reverberate plays everything as it is; said once, in debug mode.
    /// With no device at all, or with <c>--mute</c>, nothing is heard anyway, and nothing is said.</summary>
    static void WarnWithoutEffects(BlitzRuntime runtime)
    {
        if (runtime.Options.Mute) return;
        var state = Blitz3DState.Of(runtime);
        if (state.WouldWarn("sound effects") && !A(runtime).HasEffects)
            state.WarnOnce("sound effects", "The sound device has no sound effects: filters and reverb are not heard");
    }
}

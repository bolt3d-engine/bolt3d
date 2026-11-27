namespace Bolt.Blitz;

/// <summary>The sound commands of bbaudio.cpp, plus CreateListener and EmitSound of bbblitz3d.cpp. Thin: <c>Bolt.Audio</c>
/// plays; <see cref="BlitzAudio"/> resolves handles with Blitz3D's debug-mode messages ("Sound does not exist"; Bolt's own
/// "Channel does not exist" where Blitz3D has no check) and keeps the run's sound state. A 0 sound or channel is ignored by
/// every command, as in bbaudio.cpp. Without a sound device, or with <see cref="BlitzRunOptions.Mute"/>, everything plays
/// silently and ends on time.</summary>
[BlitzCommands]
public static class AudioCommands
{
    static BlitzAudio A(BlitzRuntime runtime) => BlitzAudio.Of(runtime);

    // ----- sounds -----

    [BlitzCommand] public static int LoadSound(BlitzRuntime runtime, string filename) => A(runtime).Load(filename, is3D: false);

    /// <summary>Load3DSound: mixed to one channel (FSOUND_FORCEMONO), for EmitSound.</summary>
    [BlitzCommand] public static int Load3DSound(BlitzRuntime runtime, string filename) => A(runtime).Load(filename, is3D: true);

    [BlitzCommand] public static void FreeSound(BlitzRuntime runtime, int sound) => A(runtime).Free(sound);

    [BlitzCommand] public static void LoopSound(BlitzRuntime runtime, int sound)
    {
        if (A(runtime).Sound(sound) is { } s) s.Sound.Loop = true;
    }

    /// <summary>SoundPitch: the rate in hertz new channels play at (0 or below: the file's own rate).</summary>
    [BlitzCommand] public static void SoundPitch(BlitzRuntime runtime, int sound, int pitch)
    {
        if (A(runtime).Sound(sound) is { } s) s.Sound.Pitch = pitch;
    }

    [BlitzCommand] public static void SoundVolume(BlitzRuntime runtime, int sound, float volume)
    {
        if (A(runtime).Sound(sound) is { } s) s.Sound.Volume = volume;
    }

    [BlitzCommand] public static void SoundPan(BlitzRuntime runtime, int sound, float pan)
    {
        if (A(runtime).Sound(sound) is { } s) s.Sound.Pan = pan;
    }

    [BlitzCommand] public static int PlaySound(BlitzRuntime runtime, int sound)
    {
        var audio = A(runtime);
        return audio.Sound(sound) is { } s ? audio.Play(s) : 0;
    }

    /// <summary>PlayMusic: see <see cref="BlitzAudio.PlayMusic"/>.</summary>
    [BlitzCommand] public static int PlayMusic(BlitzRuntime runtime, string midifile) => A(runtime).PlayMusic(midifile);

    /// <summary>PlayCDTrack: Bolt plays no CD audio; 0, with the no-effect warning (Blitz3D returns its CD channel, which
    /// always counts as playing).</summary>
    [BlitzCommand] public static int PlayCDTrack(BlitzRuntime runtime, int track, int mode = 1)
    {
        Blitz3DState.Of(runtime).WarnNoEffect(nameof(PlayCDTrack));
        return 0;
    }

    // ----- channels -----

    [BlitzCommand] public static void StopChannel(BlitzRuntime runtime, int channel) => A(runtime).Channel(channel)?.Stop();

    [BlitzCommand] public static void PauseChannel(BlitzRuntime runtime, int channel) => A(runtime).Channel(channel)?.Pause();

    [BlitzCommand] public static void ResumeChannel(BlitzRuntime runtime, int channel) => A(runtime).Channel(channel)?.Resume();

    /// <summary>ChannelPitch: the rate in hertz; 0 holds the channel still, and it keeps playing (confirmed on Blitz3D 1.98).</summary>
    [BlitzCommand] public static void ChannelPitch(BlitzRuntime runtime, int channel, int pitch)
    {
        if (A(runtime).Channel(channel) is { } c) c.Pitch = pitch;
    }

    [BlitzCommand] public static void ChannelVolume(BlitzRuntime runtime, int channel, float volume)
    {
        if (A(runtime).Channel(channel) is { } c) c.Volume = volume;
    }

    [BlitzCommand] public static void ChannelPan(BlitzRuntime runtime, int channel, float pan)
    {
        if (A(runtime).Channel(channel) is { } c) c.Pan = pan;
    }

    /// <summary>ChannelPlaying: 1 from PlaySound until the sound has ended or been stopped (a paused channel, or one held
    /// at pitch 0, still plays); 0 for 0 and for a channel whose sound was freed.</summary>
    [BlitzCommand] public static int ChannelPlaying(BlitzRuntime runtime, int channel) =>
        A(runtime).Channel(channel) is { IsPlaying: true } ? 1 : 0;

    // ----- 3D -----

    /// <summary>CreateListener: a listener entity (EntityClass "Listener") whose place RenderWorld gives to the sound
    /// system; only one at a time.</summary>
    [BlitzCommand] public static int CreateListener(BlitzRuntime runtime, int parent, float rolloff_factor = 1, float doppler_scale = 1,
        float distance_scale = 1)
    {
        var state = Blitz3DState.Of(runtime);
        var p = state.Parent(parent);
        return state.HandleOf(A(runtime).CreateListener(state.World, p, rolloff_factor, doppler_scale, distance_scale));
    }

    /// <summary>EmitSound: checks the entity, then that a listener exists ("No Listener created"); a 0 sound gives 0.</summary>
    [BlitzCommand] public static int EmitSound(BlitzRuntime runtime, int sound, int entity)
    {
        var e = Blitz3DState.Of(runtime).Entity(entity);
        var audio = A(runtime);
        if (!audio.HasListener)
            throw new BlitzRuntimeException("No Listener created");
        return audio.Sound(sound) is { } s ? audio.Emit(s, e) : 0;
    }
}

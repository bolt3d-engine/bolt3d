using System.Numerics;
using Bolt.Audio;
using Bolt.Scene;

namespace Bolt.Blitz;

/// <summary>A sound handle's object: the loaded sound, and whether it came from Load3DSound (Blitz3D's FMOD loads
/// LoadSound's sounds with FSOUND_2D, so EmitSound places only Load3DSound's).</summary>
internal sealed class BlitzSound(Sound sound, bool is3D)
{
    public Sound Sound { get; } = sound;
    public bool Is3D { get; } = is3D;
}

/// <summary>A channel handle's object. Music keeps its handle when PlayMusic restarts the same file, so the channel can
/// change; null when a restart could not play.</summary>
internal sealed class BlitzChannel(Channel? channel)
{
    public Channel? Channel { get; set; } = channel;
}

/// <summary>The sound state of one run (the globals of bbaudio.cpp and gxaudio.cpp, and the listener and emitters of
/// bbblitz3d.cpp): sound and channel handles in the run's <see cref="HandleTable"/>, the music cache by file name, the
/// listener entity and the channels emitted from entities. Get it with <see cref="Of"/>.
/// <para>
/// The device is <see cref="AudioDevice.Default"/>, shared by the process and left open after the run. The run touches it
/// only once a sound command runs (then <see cref="BlitzRunOptions.Mute"/> applies, and is put back at the end). At the
/// end of the run every sound is freed, every channel (music included) stopped and the listener put back to FMOD's
/// defaults.
/// </para>
/// <para>
/// Channel handles: a channel that has finished stays a channel for the whole run (ChannelPlaying 0, every command does
/// nothing), but its entry in the handle table is let go at a later PlaySound or EmitSound, once the number of channel
/// entries has doubled since the last sweep (at least <see cref="MinSweep"/>), so a long run does not pile them up. What
/// is kept of a let-go channel is one bit (which handles were channels), so that its handle still answers as a finished
/// channel rather than "Channel does not exist".
/// </para>
/// </summary>
internal sealed class BlitzAudio : IDisposable
{
    /// <summary>The fewest channel entries the handle table holds before finished ones are let go.</summary>
    internal const int MinSweep = 64;

    /// <summary>The names gxaudio.cpp <c>playFile</c> streams that Bolt plays too (lower-cased name contains one).</summary>
    static readonly string[] Streamed = [".wav", ".mp2", ".mp3", ".ogg"];

    /// <summary>The names gxaudio.cpp streams that Bolt does not play.</summary>
    static readonly string[] StreamedElsewhere = [".raw", ".wma", ".asf"];

    BlitzRuntime? runtime;
    bool begun;
    AudioDevice? mutedDevice;
    bool wasMuted;
    bool reverbUsed;

    readonly HashSet<int> sounds = new();
    readonly List<Bolt.Audio.Sound> ownSounds = new();                       // Bolt's own (LoadOwn), with no handles
    readonly List<Bolt.Audio.Channel> ownChannels = new();
    readonly List<int> channels = new();                                     // PlaySound and EmitSound channels
    readonly Dictionary<string, int> songs = new(StringComparer.Ordinal);   // lower-cased PlayMusic name -> handle
    readonly List<ulong> wasChannel = new();                                 // one bit per handle ever given to a channel
    int sweepAt = MinSweep;

    readonly List<Emitter> emitters = new();
    ListenerEntity? listener;   // the one CreateListener made (bbblitz3d.cpp's listener)
    bool listenerUsed;
    World? watched;             // the world whose frees are followed (EntityFreeing)

    sealed class Emitter(Channel channel, Entity entity)
    {
        public Channel Channel { get; } = channel;
        public Entity Entity { get; } = entity;
    }

    /// <summary>The run's sound state.</summary>
    internal static BlitzAudio Of(BlitzRuntime runtime)
    {
        var state = runtime.State<BlitzAudio>();
        state.runtime ??= runtime;
        return state;
    }

    BlitzRuntime Runtime => runtime ?? throw new InvalidOperationException("BlitzAudio is used through BlitzAudio.Of.");

    HandleTable Handles => Runtime.Handles;

    /// <summary>The first use of sound in the run: <see cref="BlitzRunOptions.Mute"/> takes effect.</summary>
    void Begin()
    {
        if (begun)
            return;
        begun = true;
        if (!Runtime.Options.Mute)
            return;
        mutedDevice = AudioDevice.Default;
        wasMuted = mutedDevice.Mute;
        mutedDevice.Mute = true;
    }

    // ----- sounds -----

    /// <summary>LoadSound and Load3DSound: the file (BlitzPath rules), 2D or mixed to mono; 0 when it does not load.</summary>
    internal int Load(string file, bool is3D)
    {
        Begin();
        if (Bolt.Audio.Sound.Load(BlitzPath.ResolveForReading(Runtime, file), forceMono: is3D) is not { } sound)
            return 0;
        var handle = Handles.Add(new BlitzSound(sound, is3D));
        sounds.Add(handle);
        return handle;
    }

    /// <summary>A sound for Bolt's own use (a GUI theme's sounds): loaded as LoadSound loads one, but with no handle, so
    /// the program's handles are not touched; freed with the run's sounds. Null when it does not load.</summary>
    internal Bolt.Audio.Sound? LoadOwn(string file)
    {
        Begin();
        if (Bolt.Audio.Sound.Load(BlitzPath.ResolveForReading(Runtime, file), forceMono: false) is not { } sound)
            return null;
        ownSounds.Add(sound);
        return sound;
    }

    /// <summary>Plays a sound of <see cref="LoadOwn"/> on a channel with no handle; stopped at the end of the run.</summary>
    internal void PlayOwn(Bolt.Audio.Sound sound)
    {
        ownChannels.RemoveAll(c => !c.IsPlaying);
        ownChannels.Add(sound.Play());
    }

    /// <summary>The sound of a handle; null for 0 (bbaudio.cpp ignores a 0 sound); otherwise "Sound does not exist"
    /// (debugSound), for a freed sound too.</summary>
    internal BlitzSound? Sound(int handle)
    {
        if (handle == 0)
            return null;
        return Handles.TryGet<BlitzSound>(handle, out var sound)
            ? sound
            : throw new BlitzRuntimeException("Sound does not exist");
    }

    /// <summary>FreeSound: stops its channels and frees it; the handle no longer exists.</summary>
    internal void Free(int handle)
    {
        if (Sound(handle) is not { } sound)
            return;
        sounds.Remove(handle);
        Handles.Remove(handle);
        sound.Sound.Dispose();
    }

    // ----- channels -----

    /// <summary>PlaySound: a new channel with the sound's settings.</summary>
    internal int Play(BlitzSound sound) => AddChannel(sound.Sound.Play());

    /// <summary>The channel of a handle; null for 0 and for a channel that has finished and been let go (both do nothing,
    /// as a finished channel does). A handle that never was a channel (a sound's, say) is "Channel does not exist":
    /// Blitz3D has no check here (a bad handle crashes it).</summary>
    internal Channel? Channel(int handle)
    {
        if (handle == 0)
            return null;
        if (Handles.TryGet<BlitzChannel>(handle, out var channel))
            return channel.Channel;
        if (WasChannel(handle))
            return null;
        throw new BlitzRuntimeException("Channel does not exist");
    }

    /// <summary>How many channel entries the handle table holds (sound, emitted and music channels).</summary>
    internal int ChannelHandleCount => channels.Count + songs.Count;

    int AddChannel(Channel channel)
    {
        var handle = Handles.Add(new BlitzChannel(channel));
        MarkChannel(handle);
        channels.Add(handle);
        if (channels.Count >= sweepAt)
            Sweep();
        return handle;
    }

    /// <summary>Lets go of the entries of channels that have finished (their handles stay channels: see
    /// <see cref="WasChannel"/>), and of emitters whose channel has finished.</summary>
    void Sweep()
    {
        channels.RemoveAll(handle =>
        {
            if (Handles.TryGet<BlitzChannel>(handle, out var c) && c.Channel is { IsPlaying: true })
                return false;
            Handles.Remove(handle);
            return true;
        });
        emitters.RemoveAll(e => !e.Channel.IsPlaying);
        sweepAt = Math.Max(MinSweep, channels.Count * 2);
    }

    void MarkChannel(int handle)
    {
        var word = handle >> 6;
        while (wasChannel.Count <= word)
            wasChannel.Add(0);
        wasChannel[word] |= 1UL << (handle & 63);
    }

    bool WasChannel(int handle)
    {
        if (handle <= 0 || (handle >> 6) >= wasChannel.Count)
            return false;
        return (wasChannel[handle >> 6] & (1UL << (handle & 63))) != 0;
    }

    // ----- effects -----

    /// <summary>Whether the sound device can filter and reverberate (asking makes it the run's first use of sound).</summary>
    internal bool HasEffects
    {
        get
        {
            Begin();
            return AudioDevice.Default.HasEffects;
        }
    }

    /// <summary>WorldReverb, with a name already checked.</summary>
    internal void SetWorldReverb(string preset, float mix)
    {
        Begin();
        reverbUsed = true;
        AudioDevice.Default.SetReverb(preset, mix);
    }

    // ----- music -----

    /// <summary>PlayMusic (gxaudio.cpp playFile): one channel per lower-cased name, restarted when the name is played again
    /// (the same handle is returned, confirmed on Blitz3D 1.98). WAV, MP3, MP2 and OGG stream; a missing file gives 0
    /// silently, as in Blitz3D; any other kind (tracker music, MIDI, WMA, …) gives 0 with a debug warning once per
    /// extension.</summary>
    internal int PlayMusic(string file)
    {
        var key = file.ToLowerInvariant();
        var path = BlitzPath.ResolveForReading(Runtime, file);
        if (songs.TryGetValue(key, out var cached) && Handles.TryGet<BlitzChannel>(cached, out var song))
        {
            Begin();
            song.Channel?.Stop();
            song.Channel = Music.Play(path);
            return cached;
        }
        if (!File.Exists(path))
            return 0;
        Begin();
        if (Music.Play(path) is not { } channel)
        {
            if (!Streamed.Any(key.Contains))
            {
                var extension = StreamedElsewhere.FirstOrDefault(key.Contains) ?? Path.GetExtension(key);
                if (extension.Length == 0)
                    extension = "extension-less";
                Blitz3DState.Of(Runtime).WarnOnce("PlayMusic " + extension, $"PlayMusic cannot play {extension} files in Bolt");
            }
            return 0;
        }
        var handle = Handles.Add(new BlitzChannel(channel));
        MarkChannel(handle);
        songs[key] = handle;
        return handle;
    }

    /// <summary>A movie's sound (OpenMovie): the MPEG audio of the stream, which is then owned, as a music channel that
    /// does not loop; null when it does not play. The channel is not a handle and not one of this run's channels: the
    /// movie stops it. As every sound command, the first use makes <see cref="BlitzRunOptions.Mute"/> apply.</summary>
    internal Channel? PlayMovieSound(Stream stream)
    {
        Begin();
        return Music.PlayMpegAudio(stream);
    }

    // ----- 3D -----

    /// <summary>Whether the listener CreateListener made is alive (bbEmitSound's "No Listener created" check). Freeing
    /// any listener entity, a copy included, clears it (bbblitz3d.cpp erase: <c>if( e->getListener() ) listener=0;</c>).</summary>
    internal bool HasListener => listener is { IsFreed: false };

    /// <summary>CreateListener (bbCreateListener, Listener's constructor): only one at a time ("Listener already created");
    /// sets rolloff, doppler and distance scale on the device's listener and places it as a new entity is, at the origin
    /// facing +Z (the constructor pushes before the entity gets its parent); RenderWorld then follows it.</summary>
    internal ListenerEntity CreateListener(World world, Entity? parent, float rolloff, float doppler, float distance)
    {
        if (HasListener)
            throw new BlitzRuntimeException("Listener already created");
        Begin();
        Watch(world);
        var device = AudioDevice.Default.Listener;
        device.Rolloff = rolloff;
        device.Doppler = doppler;
        device.DistanceScale = distance;
        device.Set(Vector3.Zero, Vector3.Zero, Vector3.UnitZ, Vector3.UnitY);
        var created = world.CreateListener(parent);
        listener = created;
        listenerUsed = true;
        return created;
    }

    /// <summary>EmitSound (object.cpp emitSound): a sound from Load3DSound plays where the entity is, moving at its
    /// velocity, and follows it at each RenderWorld; any other sound plays as PlaySound does (FMOD 3 does not place a
    /// sample loaded with FSOUND_2D).</summary>
    internal int Emit(BlitzSound sound, Entity entity)
    {
        if (!sound.Is3D)
            return Play(sound);
        Watch(entity.World);
        var channel = sound.Sound.Play3D(entity.WorldMatrix.Translation, entity.Velocity);
        emitters.Add(new Emitter(channel, entity));
        return AddChannel(channel);
    }

    /// <summary>Follows the frees of <paramref name="world"/> (the run's current one; an earlier world is let go).</summary>
    void Watch(World world)
    {
        if (watched == world)
            return;
        if (watched is not null)
            watched.EntityFreeing -= OnEntityFreeing;
        watched = world;
        world.EntityFreeing += OnEntityFreeing;
    }

    /// <summary>An entity of the watched world is being freed, still readable. A listener (any, a copy included) clears
    /// "the listener" and puts the device's listener back at the origin, still, facing +Z with up (0,1,1) (~Listener;
    /// Blitz3D's vector, normalised by Bolt.Audio; rolloff and the rest stay). An emitting entity leaves its playing
    /// channels where it is now, with no velocity (~Object sets velocity 0 and calls updateSounds, visible or not).</summary>
    void OnEntityFreeing(Entity entity)
    {
        if (entity is ListenerEntity)
        {
            listener = null;
            AudioDevice.Default.Listener.Set(Vector3.Zero, Vector3.Zero, Vector3.UnitZ, new Vector3(0, 1, 1));
        }
        if (emitters.Count == 0)
            return;
        Vector3? at = null;
        emitters.RemoveAll(e =>
        {
            if (e.Entity != entity)
                return false;
            at ??= entity.WorldMatrix.Translation;
            e.Channel.SetPosition(at.Value, Vector3.Zero);
            return true;
        });
    }

    /// <summary>What RenderWorld does for sound (Object::updateSounds in beginRender, Listener::renderListener after the
    /// render): each playing emitted channel follows its entity while the entity is visible; the last visible listener
    /// entity in tree order places the device's listener. Nothing happens in a run that has used no sound.</summary>
    internal void Render(World world)
    {
        if (!begun)
            return;
        emitters.RemoveAll(e =>
        {
            if (!e.Channel.IsPlaying || e.Entity.IsFreed)   // freed: already placed when it was freed
                return true;
            if (e.Entity.IsVisible)
                e.Channel.SetPosition(e.Entity.WorldMatrix.Translation, e.Entity.Velocity);
            return false;
        });

        if (!listenerUsed)
            return;
        ListenerEntity? heard = null;
        foreach (var l in world.Listeners)
            if (l.IsVisible)
                heard = l;
        if (heard is not null)
            Place(heard);
    }

    static void Place(ListenerEntity entity)
    {
        var m = entity.WorldMatrix;   // rows: the X, Y and Z axes, then the position
        AudioDevice.Default.Listener.Set(m.Translation, entity.Velocity, new Vector3(m.M31, m.M32, m.M33),
            new Vector3(m.M21, m.M22, m.M23));
    }

    // ----- the end of the run -----

    /// <summary>Stops every channel, frees every sound, puts the listener back to FMOD's defaults and the device's mute
    /// back as it was; the device itself stays open for the next run.</summary>
    public void Dispose()
    {
        if (!begun)
            return;
        begun = false;
        foreach (var handle in channels.Concat(songs.Values))
        {
            if (Handles.TryGet<BlitzChannel>(handle, out var channel))
                channel.Channel?.Stop();
            Handles.Remove(handle);
        }
        channels.Clear();
        songs.Clear();
        emitters.Clear();
        foreach (var channel in ownChannels)
            channel.Stop();
        ownChannels.Clear();
        foreach (var sound in ownSounds)
            sound.Dispose();
        ownSounds.Clear();
        if (watched is not null)
        {
            watched.EntityFreeing -= OnEntityFreeing;
            watched = null;
        }
        foreach (var handle in sounds)
        {
            if (Handles.TryGet<BlitzSound>(handle, out var sound))
                sound.Sound.Dispose();
            Handles.Remove(handle);
        }
        sounds.Clear();
        if (reverbUsed)
        {
            AudioDevice.Default.SetReverb("", 0);
            reverbUsed = false;
        }
        if (listenerUsed)
        {
            var device = AudioDevice.Default.Listener;
            device.Set(Vector3.Zero, Vector3.Zero, Vector3.UnitZ, Vector3.UnitY);
            device.Rolloff = device.Doppler = device.DistanceScale = 1;
            listener = null;
            listenerUsed = false;
        }
        if (mutedDevice is not null)
        {
            mutedDevice.Mute = wasMuted;
            mutedDevice = null;
        }
    }
}

using System.Numerics;
using System.Text;
using Bolt.Audio;

namespace Bolt.Blitz.SmokeTests;

/// <summary>CreateListener and EmitSound (bbblitz3d.cpp, listener.cpp, object.cpp <c>emitSound</c>/<c>updateSounds</c>) on
/// <c>Bolt.Audio</c>'s null backend with a manual clock: silent, and what the sound system was told is read back. The
/// listener is an entity of its own class (EntityClass "Listener", confirmed on Blitz3D 1.98 and compared again with
/// BOLT_ORACLE=1). At each RenderWorld the listener entity's world position, velocity, forward (+Z axis) and up (+Y axis)
/// reach the device's listener, and each playing emitted channel follows its entity while the entity is visible; a channel
/// whose entity was freed keeps playing where the entity was last seen, with no velocity. Sound is never compared with
/// real Blitz3D: the rest follows the C++ source.</summary>
[Collection(WindowCollection.Name)]
[Trait("Category", "Gpu")]
public sealed class World3DAudioTests : IDisposable
{
    static readonly Type Probe = typeof(ListenerProbe);
    readonly string dir = Path.Combine(Path.GetTempPath(), "bolt-audio3d-" + Guid.NewGuid().ToString("N"));
    readonly NullAudioBackend backend;

    public World3DAudioTests()
    {
        Directory.CreateDirectory(dir);
        AudioDevice.UseBackend(() => new NullAudioBackend(manualClock: true), streamThread: false);
        backend = (NullAudioBackend)AudioDevice.Default.Backend;
        File.WriteAllBytes(Wav, SilentWav(1.0));
        ListenerProbe.Seen.Clear();
        ListenerProbe.Channels.Clear();
    }

    public void Dispose()
    {
        AudioDevice.UseNullBackend();
        try { Directory.Delete(dir, true); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }

    string Wav => Path.Combine(dir, "quiet.wav");

    static byte[] SilentWav(double seconds)
    {
        const int rate = 22050;
        var data = new byte[(int)(seconds * rate) * 2];
        using var m = new MemoryStream();
        using var w = new BinaryWriter(m);
        w.Write(Encoding.ASCII.GetBytes("RIFF")); w.Write(36 + data.Length); w.Write(Encoding.ASCII.GetBytes("WAVEfmt "));
        w.Write(16); w.Write((short)1); w.Write((short)1); w.Write(rate); w.Write(rate * 2); w.Write((short)2); w.Write((short)16);
        w.Write(Encoding.ASCII.GetBytes("data")); w.Write(data.Length); w.Write(data);
        w.Flush();
        return m.ToArray();
    }

    static string Run(string source) => GraphicsRun.Run(source, null, Probe).Output;

    static void Near(Vector3 expected, Vector3 actual) =>
        Assert.True(Vector3.Distance(expected, actual) < 1e-4f, $"expected {expected}, got {actual}");

    /// <summary>Blitz3D's EntityClass of a listener is "Listener"; a copy is a listener too (listener.h's clone).</summary>
    [Fact]
    public void A_listener_is_an_entity_of_class_Listener() =>
        Assert.Equal("Listener Listener\n", GraphicsRun.Output("""
            Graphics3D 160,120,0,2
            cam=CreateCamera()
            lis=CreateListener(cam)
            Print EntityClass(lis)+" "+EntityClass(CopyEntity(lis))
            """));

    [Fact]
    public void Only_one_listener_until_it_is_freed()
    {
        Assert.Equal("Listener already created", GraphicsRun.Fails("""
            Graphics3D 160,120,0,2
            a=CreateListener(0) : b=CreateListener(0)
            """).BlitzMessage);
        Assert.Equal("ok\n", Run("""
            Graphics3D 160,120,0,2
            a=CreateListener(0) : FreeEntity a : b=CreateListener(0)
            Graphics3D 160,120,0,2
            c=CreateListener(0)
            Print "ok"
            """));
    }

    /// <summary>Freeing any listener, a copy included, clears "the listener" (bbblitz3d.cpp erase: <c>if(
    /// e->getListener() ) listener=0;</c>), so CreateListener works again; and ~Listener resets the sound system's
    /// listener at once, at FreeEntity.</summary>
    [Fact]
    public void Freeing_a_copy_of_the_listener_clears_the_listener_too()
    {
        Assert.Equal("ok\n", Run("""
            Graphics3D 160,120,0,2
            cam=CreateCamera() : PositionEntity cam,1,2,3
            l=CreateListener(cam) : RenderWorld
            ProbeListener
            l2=CopyEntity(l) : FreeEntity l2
            ProbeListener
            l3=CreateListener(cam)
            Print "ok"
            """));
        Near(new Vector3(1, 2, 3), ListenerProbe.Seen[0].Position);
        Near(Vector3.Zero, ListenerProbe.Seen[1].Position);
        Near(Vector3.Normalize(new Vector3(0, 1, 1)), ListenerProbe.Seen[1].Up);
        Assert.Equal("No Listener created", GraphicsRun.Fails("""
            Graphics3D 160,120,0,2
            c=CreateCube() : l=CreateListener(0) : l2=CopyEntity(l) : FreeEntity l2
            x=EmitSound(0,c)
            """).BlitzMessage);
    }

    [Fact]
    public void CreateListener_checks_the_3D_mode_and_the_parent()
    {
        Assert.Equal("3D Graphics mode not set", GraphicsRun.Fails("Graphics 160,120,0,2 : a=CreateListener(0)").BlitzMessage);
        Assert.Equal("Parent entity does not exist", GraphicsRun.Fails("Graphics3D 160,120,0,2 : a=CreateListener(77)").BlitzMessage);
    }

    [Fact]
    public void EmitSound_checks_the_entity_then_the_listener_then_the_sound()
    {
        Assert.Equal("Entity does not exist", GraphicsRun.Fails("Graphics3D 160,120,0,2 : x=EmitSound(0,99)").BlitzMessage);
        Assert.Equal("No Listener created", GraphicsRun.Fails("Graphics3D 160,120,0,2 : c=CreateCube() : x=EmitSound(0,c)").BlitzMessage);
        Assert.Equal("0\n", Run("Graphics3D 160,120,0,2 : c=CreateCube() : l=CreateListener(0) : Print EmitSound(0,c)"));
        Assert.Equal("Sound does not exist",
            GraphicsRun.Fails("Graphics3D 160,120,0,2 : c=CreateCube() : l=CreateListener(0) : x=EmitSound(c,c)").BlitzMessage);
    }

    /// <summary>CreateListener sets rolloff, doppler and distance scale and places the listener at the origin; RenderWorld then
    /// follows its parent: position, forward (+Z) and up (+Y) of its world transform.</summary>
    [Fact]
    public void The_listener_follows_its_entity_at_RenderWorld()
    {
        Run("""
            Graphics3D 160,120,0,2
            cam=CreateCamera() : PositionEntity cam,1,2,3
            lis=CreateListener(cam,2,3,4)
            ProbeListener
            TurnEntity cam,0,90,0 : PositionEntity cam,5,0,0
            ProbeListener
            RenderWorld
            ProbeListener
            """);
        var (created, moved, rendered) = (ListenerProbe.Seen[0], ListenerProbe.Seen[1], ListenerProbe.Seen[2]);
        Assert.Equal((2f, 3f, 4f), (created.Rolloff, created.Doppler, created.DistanceScale));
        Near(Vector3.Zero, created.Position);           // Listener's constructor pushes before the entity gets its parent
        Near(Vector3.Zero, moved.Position);             // nothing reaches the sound system before RenderWorld
        Near(new Vector3(5, 0, 0), rendered.Position);
        Near(new Vector3(-1, 0, 0), rendered.Forward);  // yaw 90 turns +Z to -X
        Near(Vector3.UnitY, rendered.Up);
    }

    /// <summary>~Listener puts the listener back at the origin facing +Z with up (0,1,1) (normalised by Bolt.Audio); the end
    /// of the run puts back FMOD's defaults for the next run.</summary>
    [Fact]
    public void A_freed_listener_and_the_end_of_the_run_reset_the_listener()
    {
        Run("""
            Graphics3D 160,120,0,2
            lis=CreateListener(0,2,2,2) : PositionEntity lis,4,5,6 : TurnEntity lis,0,45,0
            RenderWorld
            ProbeListener
            FreeEntity lis
            RenderWorld
            ProbeListener
            """);
        var (placed, freed) = (ListenerProbe.Seen[0], ListenerProbe.Seen[1]);
        Near(new Vector3(4, 5, 6), placed.Position);
        Near(Vector3.Normalize(new Vector3(-1, 0, 1)), placed.Forward);
        Near(Vector3.Zero, freed.Position);
        Near(Vector3.UnitZ, freed.Forward);
        Near(Vector3.Normalize(new Vector3(0, 1, 1)), freed.Up);   // Listener reports up as given (normalised)
        Assert.Equal(2f, freed.Rolloff);                               // ~Listener leaves the options alone
        var listener = AudioDevice.Default.Listener;
        Assert.Equal((1f, 1f, 1f), (listener.Rolloff, listener.Doppler, listener.DistanceScale));
        Near(Vector3.UnitY, listener.Up);
    }

    /// <summary>A 3D sound emitted from an entity plays where the entity is; at each RenderWorld it follows the entity while
    /// the entity is visible (not while hidden), with the entity's velocity; once the entity is freed it keeps playing where
    /// it was last seen, still. Positions reach OpenAL with Z negated.</summary>
    [Fact]
    public void An_emitted_channel_follows_its_entity_while_visible_and_survives_it()
    {
        static Vector3 Al(float x, float y, float z) => new(x, y, -z);
        Run($"""
            Graphics3D 160,120,0,2
            lis=CreateListener(0)
            s=Load3DSound("{Wav}") : LoopSound s
            cube=CreateCube() : PositionEntity cube,5,0,1
            ch=EmitSound(s,cube)
            ProbeChannel ch
            PositionEntity cube,6,0,2 : RenderWorld
            ProbeChannel ch
            UpdateWorld : MoveEntity cube,0,0,1 : UpdateWorld : RenderWorld
            ProbeChannel ch
            HideEntity cube : PositionEntity cube,9,9,9 : RenderWorld
            ProbeChannel ch
            ShowEntity cube : RenderWorld
            ProbeChannel ch
            FreeEntity cube : RenderWorld
            ProbeChannel ch
            Print ChannelPlaying(ch)
            """);
        var seen = ListenerProbe.Channels;
        Assert.All(seen, c => Assert.True(c.Is3D));
        Near(Al(5, 0, 1), seen[0].Position);
        Near(Al(6, 0, 2), seen[1].Position);
        Near(Al(6, 0, 3), seen[2].Position);
        Near(Al(0, 0, 1), seen[2].Velocity);   // one unit per update
        Near(Al(6, 0, 3), seen[3].Position);   // hidden: not followed
        Near(Al(9, 9, 9), seen[4].Position);
        Near(Al(9, 9, 9), seen[5].Position);   // freed: stays, still
        Near(Vector3.Zero, seen[5].Velocity);
        Assert.True(seen[5].Playing);
    }

    /// <summary>~Object (object.cpp 22-26): when an emitting entity is freed its channels get its position at that moment,
    /// with velocity 0, even when it is hidden or no RenderWorld came since it moved; a parent's free carries its
    /// children's emitters along.</summary>
    [Fact]
    public void A_freed_emitter_leaves_its_channel_where_it_was_at_the_free()
    {
        static Vector3 Al(float x, float y, float z) => new(x, y, -z);
        Run($"""
            Graphics3D 160,120,0,2
            lis=CreateListener(0)
            s=Load3DSound("{Wav}") : LoopSound s
            cube=CreateCube() : ch=EmitSound(s,cube)
            HideEntity cube : PositionEntity cube,7,7,7
            FreeEntity cube
            ProbeChannel ch
            p=CreatePivot() : PositionEntity p,10,0,0
            kid=CreateCube(p) : PositionEntity kid,1,2,3
            ch2=EmitSound(s,kid)
            MoveEntity kid,1,0,0
            FreeEntity p
            ProbeChannel ch2
            """);
        Near(Al(7, 7, 7), ListenerProbe.Channels[0].Position);
        Near(Vector3.Zero, ListenerProbe.Channels[0].Velocity);
        Assert.True(ListenerProbe.Channels[0].Playing);
        Near(Al(12, 2, 3), ListenerProbe.Channels[1].Position);
    }

    /// <summary>A sound loaded with LoadSound is 2D in Blitz3D (FSOUND_2D): EmitSound plays it without positioning.</summary>
    [Fact]
    public void EmitSound_of_a_2D_sound_plays_it_unpositioned()
    {
        Run($"""
            Graphics3D 160,120,0,2
            lis=CreateListener(0)
            s=LoadSound("{Wav}")
            cube=CreateCube() : PositionEntity cube,5,0,0
            ch=EmitSound(s,cube)
            ProbeChannel ch
            """);
        Assert.False(ListenerProbe.Channels[0].Is3D);
    }

    /// <summary>A velocity that is not finite (an update with elapsed 0) is passed on as Blitz3D does; Bolt.Audio counts its
    /// non-finite parts as 0, so nothing fails.</summary>
    [Fact]
    public void A_non_finite_velocity_does_no_harm() =>
        Assert.Equal("1\n", Run($"""
            Graphics3D 160,120,0,2
            lis=CreateListener(0)
            s=Load3DSound("{Wav}")
            cube=CreateCube()
            ch=EmitSound(s,cube)
            MoveEntity cube,1,0,0 : MoveEntity lis,0,1,0 : UpdateWorld 0 : RenderWorld
            Print ChannelPlaying(ch)
            """));
}

/// <summary>Probe commands for <see cref="World3DAudioTests"/>.</summary>
public static class ListenerProbe
{
    internal sealed record ListenerState(Vector3 Position, Vector3 Forward, Vector3 Up, float Rolloff, float Doppler, float DistanceScale);

    internal sealed record ChannelState(bool Is3D, bool Playing, Vector3 Position, Vector3 Velocity);

    internal static List<ListenerState> Seen { get; } = new();
    internal static List<ChannelState> Channels { get; } = new();

    [BlitzCommand] public static void ProbeListener(BlitzRuntime runtime)
    {
        var l = AudioDevice.Default.Listener;
        Seen.Add(new ListenerState(l.Position, l.Forward, l.Up, l.Rolloff, l.Doppler, l.DistanceScale));
    }

    /// <summary>What the null backend was told for the channel's source (in OpenAL's coordinates).</summary>
    [BlitzCommand] public static void ProbeChannel(BlitzRuntime runtime, int channel)
    {
        var c = BlitzAudio.Of(runtime).Channel(channel)!;
        var backend = (NullAudioBackend)AudioDevice.Default.Backend;
        var source = c.Source >= 0 ? backend.GetSource(c.Source) : null;
        Channels.Add(new ChannelState(c.Is3D, c.IsPlaying, source?.SpatialPosition ?? default, source?.SpatialVelocity ?? default));
    }
}

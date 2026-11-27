namespace Bolt.Audio.Tests;

/// <summary>
/// A bounded fuzz run of the third-party decoders (NLayer for MP3, NVorbis for Ogg Vorbis) through the paths a program
/// reaches them by: <see cref="Sound.Load"/> and <see cref="Music.Play(string, bool)"/>, on the silent backend. Damaged
/// copies of the two tone fixtures (bits flipped, runs overwritten, pieces repeated, cut short) are made in memory from
/// a fixed seed, so every run tries the same inputs and a failure names the one that caused it. Each input must either
/// load and play to an end or be reported as not loaded: no exception may escape, none may take longer than
/// <see cref="TimeLimit"/>, and none may allocate more than <see cref="AllocationBudget"/>.
/// <para>300 inputs a file by default (a few seconds); set BOLT_AUDIO_FUZZ_ITERATIONS for a longer run.</para>
/// </summary>
public sealed class DecoderFuzzTests : IDisposable
{
    private const int Seed = 20261127;
    private const int DefaultIterations = 300;

    /// <summary>The longest one input may take, loaded and then streamed to its end. The fixtures take milliseconds.</summary>
    private static readonly TimeSpan TimeLimit = TimeSpan.FromSeconds(10);

    /// <summary>The most one input may allocate, loading and streaming together. The fixtures decode to about 20 KB;
    /// a damaged header may claim up to two channels at 705,600 Hz, whose first buffers are a few megabytes.</summary>
    private const long AllocationBudget = 64L << 20;

    /// <summary>How long a looping stream is played before it is stopped, in seconds of sound, and the most it may
    /// allocate meanwhile: every time round the decoder starts over and reads the headers again (about 0.6 MB for the
    /// Ogg fixture), and a damaged copy may hold only a few milliseconds of sound.</summary>
    private const double LoopSeconds = 10;
    private const long LoopAllocationBudget = 512L << 20;

    /// <summary>The most sound one streamed input may give before it counts as endless: the fixtures hold 0.2 s.</summary>
    private const double MusicSecondsLimit = 120;

    private readonly string _folder = Path.Combine(Path.GetTempPath(), "bolt-audio-fuzz-" + Guid.NewGuid().ToString("N"));

    /// <summary>An input's thread did not come back within <see cref="TimeLimit"/> and cannot be stopped.</summary>
    private bool _hung;

    public DecoderFuzzTests() => Directory.CreateDirectory(_folder);

    public void Dispose()
    {
        TestAudio.UseNull(); // closes the device the test used, so files are let go
        try
        {
            Directory.Delete(_folder, recursive: true);
        }
        catch (Exception e) when (_hung && e is IOException or UnauthorizedAccessException)
        {
            // The thread that hung is still inside the decoder with its file open: the hang is the failure to report,
            // not this. The folder stays behind in the temp directory.
        }
    }

    private static int Iterations =>
        int.TryParse(Environment.GetEnvironmentVariable("BOLT_AUDIO_FUZZ_ITERATIONS"), out var n) && n > 0 ? n : DefaultIterations;

    [Theory]
    [InlineData("tone440.mp3", 0)]
    [InlineData("tone880.ogg", 1)]
    public void Every_damaged_copy_loads_and_plays_to_an_end_or_fails_to_load(string name, int fileIndex)
    {
        var original = File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Data", name));
        var extension = Path.GetExtension(name);
        var loaded = 0;
        var played = 0;
        for (var i = 0; i < Iterations; i++)
        {
            var random = new Random(Seed + 2 * i + fileIndex);
            var bytes = Damage(original, random, out var what);
            // Half the damaged Ogg files get their page checksums put right, so the damage reaches the Vorbis decoder
            // instead of being thrown out with its page.
            if (extension == ".ogg" && i % 2 == 0)
            {
                OggPages.FixChecksums(bytes);
                what += ", page checksums put right";
            }
            var input = $"{name} input {i} (seed {Seed}: {what}; {bytes.Length} bytes)";
            var path = Path.Combine(_folder, "fuzz" + extension);
            File.WriteAllBytes(path, bytes);

            var backend = TestAudio.UseNull();
            (bool Loaded, bool Played, long Allocated) result = default;
            Exception? thrown = null;
            var loop = i % 4 == 3;
            // A thread of its own (a background one), so that an input the decoder hangs on fails the test instead of
            // hanging it.
            var work = new Thread(() =>
            {
                try
                {
                    result = LoadAndPlay(path, backend, loop);
                }
                catch (Exception e)
                {
                    thrown = e;
                }
            }) { IsBackground = true, Name = "Bolt.Audio fuzz input" };
            work.Start();
            _hung = !work.Join(TimeLimit);
            Assert.False(_hung, $"{input}: still decoding after {TimeLimit.TotalSeconds} s. HANG: its thread cannot be stopped and "
                + "runs on to the end of this test process, holding its file open and using the shared audio device; failures of "
                + "tests that run after this one may be caused by it. Fix this one first.");
            Assert.True(thrown is null, $"{input}: {thrown}");
            var budget = loop ? LoopAllocationBudget : AllocationBudget;
            Assert.True(result.Allocated <= budget, $"{input}: allocated {result.Allocated:N0} bytes");
            if (result.Loaded) loaded++;
            if (result.Played) played++;
        }

        // The run is only worth something if the damage is mild enough for a fair share to reach the decoders' insides
        // (nine tenths of the Ogg fixture are its headers, which do not survive much).
        Assert.True(loaded >= Iterations / 30, $"only {loaded} of {Iterations} damaged copies of {name} loaded");
        Assert.True(played >= Iterations / 30, $"only {played} of {Iterations} damaged copies of {name} played");
    }

    /// <summary>What a program does with a sound file: loads it whole, then streams it until it ends (a looping stream,
    /// which never ends by itself, for a while and then stopped). Runs on the calling thread, whose allocations it
    /// counts.</summary>
    private static (bool Loaded, bool Played, long Allocated) LoadAndPlay(string path, NullAudioBackend backend, bool loop)
    {
        var before = GC.GetAllocatedBytesForCurrentThread();
        var device = AudioDevice.Default;
        const double step = 0.25;

        var sound = Sound.Load(path);
        if (sound is not null)
        {
            Assert.InRange(sound.ChannelCount, 1, 2);
            Assert.InRange(sound.SampleRate, AudioFile.MinSampleRate, AudioFile.MaxSampleRate);
            Assert.True(sound.FrameCount > 0);
            Assert.True(sound.Play().IsPlaying);
            sound.Dispose();
        }

        var channel = Music.Play(path, loop);
        var played = channel is not null;
        if (channel is not null)
        {
            Assert.Null(Music.LastError);
            var rounds = (int)((loop ? LoopSeconds : MusicSecondsLimit) / step);
            for (var round = 0; round < rounds && channel.IsPlaying; round++)
            {
                lock (device.Gate) backend.Advance(step);
                device.PumpStreams();
            }
            if (loop) channel.Stop();
            Assert.False(channel.IsPlaying, $"still playing after {rounds * step} s of sound");
            device.PumpStreams(); // lets the stream, and with it the file, go
        }
        else
        {
            Assert.NotNull(Music.LastError);
        }
        return (sound is not null, played, GC.GetAllocatedBytesForCurrentThread() - before);
    }

    /// <summary>A damaged copy, and what was done to it.</summary>
    private static byte[] Damage(byte[] original, Random random, out string what)
    {
        var bytes = (byte[])original.Clone();
        switch (random.Next(7))
        {
            case 0:
            {
                var flips = random.Next(1, 5);
                for (var k = 0; k < flips; k++) bytes[random.Next(bytes.Length)] ^= (byte)(1 << random.Next(8));
                what = $"{flips} bits flipped";
                break;
            }
            case 1:
            {
                var flips = random.Next(1, 17);
                for (var k = 0; k < flips; k++) bytes[random.Next(Math.Min(64, bytes.Length))] ^= (byte)(1 << random.Next(8));
                what = $"{flips} bits flipped in the first 64 bytes";
                break;
            }
            case 2:
            {
                var length = random.Next(bytes.Length);
                bytes = bytes[..length];
                what = $"cut to {length} bytes";
                break;
            }
            case 3:
            {
                var start = random.Next(bytes.Length);
                var run = Math.Min(random.Next(1, 33), bytes.Length - start);
                random.NextBytes(bytes.AsSpan(start, run));
                what = $"{run} random bytes at {start}";
                break;
            }
            case 4:
            {
                var start = random.Next(bytes.Length);
                var run = Math.Min(random.Next(1, 65), bytes.Length - start);
                var fill = random.Next(2) == 0 ? (byte)0 : (byte)0xFF;
                bytes.AsSpan(start, run).Fill(fill);
                what = $"{run} bytes of {fill:X2} at {start}";
                break;
            }
            case 5:
            {
                var from = random.Next(bytes.Length);
                var run = Math.Min(random.Next(1, 257), bytes.Length - from);
                var at = random.Next(bytes.Length + 1);
                bytes = [.. bytes.AsSpan(0, at), .. bytes.AsSpan(from, run), .. bytes.AsSpan(at)];
                what = $"{run} bytes from {from} repeated at {at}";
                break;
            }
            default:
            {
                var length = random.Next(bytes.Length / 2, bytes.Length);
                bytes = bytes[..length];
                var flips = random.Next(1, 9);
                for (var k = 0; k < flips; k++) bytes[random.Next(bytes.Length)] ^= (byte)(1 << random.Next(8));
                what = $"cut to {length} bytes and {flips} bits flipped";
                break;
            }
        }
        return bytes;
    }
}

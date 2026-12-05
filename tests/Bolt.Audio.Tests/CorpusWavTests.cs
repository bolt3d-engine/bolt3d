using System.Buffers.Binary;
using System.Text;

namespace Bolt.Audio.Tests;

/// <summary>The WAV samples shipped with Blitz3D, from the corpus cache that the Blitz tests fetch.</summary>
internal static class CorpusSamples
{
    private const string Commit = "6beb288cb5962393684a59a4a44ac11524894939";

    public static string Folder
    {
        get
        {
            var root = Environment.GetEnvironmentVariable("BOLT_CORPUS_DIR");
            if (string.IsNullOrWhiteSpace(root))
                root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Bolt", "corpus", Commit);
            return Path.Combine(root, "_release", "samples");
        }
    }

    public static bool Present => Directory.Exists(Folder);
}

/// <summary>A fact that needs the Blitz3D corpus: skipped when it has not been fetched.</summary>
public sealed class CorpusFactAttribute : FactAttribute
{
    public CorpusFactAttribute()
    {
        if (!CorpusSamples.Present) Skip = "the Blitz3D corpus is not in the cache: run the Bolt.Blitz tests once to fetch it";
    }
}

public class CorpusWavTests
{
    [CorpusFact]
    public void Every_corpus_wav_reads_with_the_frame_count_its_header_gives()
    {
        AudioDevice.UseNullBackend();
        var files = Directory.EnumerateFiles(CorpusSamples.Folder, "*.wav", new EnumerationOptions { RecurseSubdirectories = true, MatchCasing = MatchCasing.CaseInsensitive }).Order().ToList();
        Assert.Equal(30, files.Count);

        int pcm = 0, mp3 = 0, stereo = 0, eightBit = 0;
        foreach (var path in files)
        {
            var bytes = File.ReadAllBytes(path);
            var header = Header.Parse(bytes);
            var content = WavReader.Read(bytes);
            if (header.Tag == 0x55)
            {
                Assert.IsType<WavMp3>(content);
                using (var decoded = Sound.Load(path)) Assert.NotNull(decoded);
                mp3++;
                continue;
            }

            var audio = Assert.IsType<WavPcm>(content).Audio;
            Assert.Equal(header.Channels, audio.Channels);
            Assert.Equal(header.Rate, audio.SampleRate);
            Assert.True(header.Frames == audio.FrameCount, $"{path}: header {header.Frames} frames, read {audio.FrameCount}");
            using var sound = Sound.Load(path);
            Assert.NotNull(sound);
            pcm++;
            if (header.Channels == 2) stereo++;
            if (header.Bits == 8) eightBit++;
        }

        Assert.Equal(29, pcm);
        Assert.Equal(1, mp3);
        Assert.True(stereo >= 1);
        Assert.True(eightBit >= 1);
    }

    /// <summary>A second, deliberately simple reading of a WAV header, as the check on the reader.</summary>
    private readonly record struct Header(int Tag, int Channels, int Rate, int Bits, long Frames)
    {
        public static Header Parse(byte[] file)
        {
            int tag = 0, channels = 0, rate = 0, bits = 0, block = 1;
            long dataBytes = 0;
            long pos = 12;
            while (pos + 8 <= file.Length)
            {
                var id = Encoding.ASCII.GetString(file, (int)pos, 4);
                long size = BinaryPrimitives.ReadUInt32LittleEndian(file.AsSpan((int)pos + 4));
                var body = (int)pos + 8;
                if (id == "fmt ")
                {
                    tag = BinaryPrimitives.ReadUInt16LittleEndian(file.AsSpan(body));
                    channels = BinaryPrimitives.ReadUInt16LittleEndian(file.AsSpan(body + 2));
                    rate = BinaryPrimitives.ReadInt32LittleEndian(file.AsSpan(body + 4));
                    bits = BinaryPrimitives.ReadUInt16LittleEndian(file.AsSpan(body + 14));
                    block = Math.Max(1, channels * bits / 8);
                }
                else if (id == "data")
                {
                    dataBytes = Math.Min(size, file.Length - body);
                }
                pos = body + size + (size & 1);
            }
            return new Header(tag, channels, rate, bits, dataBytes / block);
        }
    }
}

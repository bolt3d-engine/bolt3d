namespace Bolt.Audio;

/// <summary>The kinds of sound file this library decodes.</summary>
internal enum AudioKind { Unknown, Wav, Mp3, Ogg }

/// <summary>
/// Tells sound files apart and opens their decoders. The content decides first (a RIFF WAVE header, an Ogg page, an ID3
/// tag or an MPEG audio frame header at the start); only when the start is not recognised does the file's extension
/// decide. MPEG audio inside a WAV file (format tag 0x55) is decoded as MP3. Broken, truncated or hostile files give
/// null or the sound up to where it breaks, never an exception.
/// </summary>
internal static class AudioFile
{
    /// <summary>The longest decoded sound <see cref="Decode"/> keeps in memory: 2^28 samples (512 MB, about 50 minutes
    /// of 44.1 kHz stereo). A file that decodes to more fails to load.</summary>
    internal const int MaxDecodedSamples = 1 << 28;

    /// <summary>The lowest and highest sample rates a sound may claim: FMOD 3's playback frequency range, 100 to 705,600
    /// Hz. A file claiming a rate outside it is refused, so that no buffer is ever sized from an absurd claim.</summary>
    internal const int MinSampleRate = 100, MaxSampleRate = 705_600;

    public static bool SupportedChannels(int channels) => channels is 1 or 2;

    public static bool SupportedRate(int rate) => rate is >= MinSampleRate and <= MaxSampleRate;

    /// <summary>Mono or stereo at a rate in <see cref="MinSampleRate"/>..<see cref="MaxSampleRate"/>.</summary>
    public static bool SupportedFormat(int channels, int rate) => SupportedChannels(channels) && SupportedRate(rate);

    /// <summary>The kind the first bytes of a file show; <see cref="AudioKind.Unknown"/> when they show none.</summary>
    public static AudioKind Sniff(ReadOnlySpan<byte> head)
    {
        if (WavReader.IsWav(head)) return AudioKind.Wav;
        if (head.StartsWith("OggS"u8)) return AudioKind.Ogg;
        if (head.StartsWith("ID3"u8) || IsMpegFrameHeader(head)) return AudioKind.Mp3;
        return AudioKind.Unknown;
    }

    /// <summary>The kind a file's extension names.</summary>
    public static AudioKind ByName(string path) => Path.GetExtension(path).ToLowerInvariant() switch
    {
        ".wav" => AudioKind.Wav,
        ".mp3" or ".mp2" or ".mp1" => AudioKind.Mp3,
        ".ogg" => AudioKind.Ogg,
        _ => AudioKind.Unknown,
    };

    /// <summary>An MPEG audio frame header: 11 sync bits, a version and layer that exist, a bit rate index that is not
    /// "bad" and a sample rate index that is not reserved.</summary>
    private static bool IsMpegFrameHeader(ReadOnlySpan<byte> head) =>
        head.Length >= 4 && head[0] == 0xFF && (head[1] & 0xE0) == 0xE0
        && (head[1] & 0x18) != 0x08 && (head[1] & 0x06) != 0 && (head[2] & 0xF0) != 0xF0 && (head[2] & 0x0C) != 0x0C;

    /// <summary>A whole file decoded into memory; null when it is not a sound this library decodes, decodes to
    /// nothing, or decodes to more than <see cref="MaxDecodedSamples"/>.</summary>
    public static PcmAudio? Decode(byte[] file, string path)
    {
        var kind = Sniff(file);
        if (kind == AudioKind.Unknown) kind = ByName(path);
        if (kind == AudioKind.Wav)
        {
            switch (WavReader.Read(file))
            {
                case WavPcm pcm: return pcm.Audio;
                case WavMp3 mp3: return ReadAll(Mp3Decoder.Open(new MemoryStream(file, mp3.Offset, mp3.Length, writable: false)));
                default: return null;
            }
        }
        var stream = new MemoryStream(file, writable: false);
        return kind switch
        {
            AudioKind.Mp3 => ReadAll(Mp3Decoder.Open(stream)),
            AudioKind.Ogg => ReadAll(VorbisDecoder.Open(stream)),
            _ => null,
        };
    }

    /// <summary>
    /// A decoder streaming the file from disk (a WAV file is read into memory first, being uncompressed and so already
    /// in its final form); null with the reason in <paramref name="error"/> when the file cannot be opened or is not a
    /// sound this library decodes.
    /// </summary>
    public static IAudioDecoder? OpenFile(string path, out string? error)
    {
        error = null;
        FileStream file;
        try
        {
            file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            error = $"cannot open {path}: {e.Message}";
            return null;
        }

        IAudioDecoder? decoder = null;
        try
        {
            Span<byte> head = stackalloc byte[12];
            head = head[..file.ReadAtLeast(head, head.Length, throwOnEndOfStream: false)];
            file.Position = 0;
            var kind = Sniff(head);
            if (kind == AudioKind.Unknown) kind = ByName(path);
            decoder = kind switch
            {
                AudioKind.Wav => OpenWav(file),
                AudioKind.Mp3 => Mp3Decoder.Open(file),
                AudioKind.Ogg => VorbisDecoder.Open(file),
                _ => null,
            };
            if (kind is AudioKind.Wav or AudioKind.Unknown) file.Dispose();
        }
        catch (Exception e) when (e is IOException or OutOfMemoryException)
        {
            file.Dispose();
            decoder?.Dispose();
            decoder = null;
        }
        if (decoder is null) error = "not a sound file Bolt can decode";
        return decoder;
    }

    private static IAudioDecoder? OpenWav(FileStream file)
    {
        if (file.Length > Sound.MaxFileBytes) return null;
        var bytes = new byte[file.Length];
        file.ReadExactly(bytes);
        return WavReader.Read(bytes) switch
        {
            WavPcm pcm => new PcmDecoder(pcm.Audio),
            WavMp3 mp3 => Mp3Decoder.Open(new MemoryStream(bytes, mp3.Offset, mp3.Length, writable: false)),
            _ => null,
        };
    }

    /// <summary>Everything the decoder gives, up to where its data ends or breaks; null when that is nothing or too
    /// much. Disposes the decoder.</summary>
    private static PcmAudio? ReadAll(IAudioDecoder? decoder)
    {
        if (decoder is null) return null;
        using (decoder)
        {
            // One second to begin with; the decoders only report rates up to MaxSampleRate, and the clamp holds anyway.
            var samples = new short[Math.Clamp((long)decoder.Channels * decoder.SampleRate, 4096, 2 * MaxSampleRate)];
            var count = 0;
            while (true)
            {
                if (count == samples.Length)
                {
                    if (count >= MaxDecodedSamples) return null;
                    Array.Resize(ref samples, (int)Math.Min((long)count * 2, MaxDecodedSamples));
                }
                int n;
                try
                {
                    n = decoder.Read(samples.AsSpan(count, (samples.Length - count) / decoder.Channels * decoder.Channels));
                }
                catch (Exception e) when (e is not OutOfMemoryException)
                {
                    // Deliberately broad (third-party decoders on damaged data): the sound ends where the damage starts.
                    break;
                }
                if (n == 0) break;
                count += n;
            }
            if (count == 0) return null;
            Array.Resize(ref samples, count);
            return new PcmAudio(decoder.Channels, decoder.SampleRate, samples);
        }
    }
}

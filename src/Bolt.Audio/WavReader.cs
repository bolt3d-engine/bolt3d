using System.Buffers.Binary;

namespace Bolt.Audio;

/// <summary>What a WAV file holds, as far as the reader understands it.</summary>
internal abstract record WavContent;

/// <summary>PCM samples, decoded.</summary>
internal sealed record WavPcm(PcmAudio Audio) : WavContent;

/// <summary>MPEG layer 3 data in a WAV wrapper (format tag 0x55): the bytes of the data chunk, for an MP3 decoder.</summary>
internal sealed record WavMp3(int Offset, int Length) : WavContent;

/// <summary>
/// Reads RIFF WAVE files: PCM 8-bit unsigned and 16-bit signed, mono and stereo, also behind the extensible format tag
/// (0xFFFE) with a PCM subformat. Chunks may come in any order with others between them; odd-sized chunks are padded. A
/// data chunk that claims more than the file holds is cut to what is there. Every size is checked against the file
/// before it is used, so a broken or hostile file gives null, never a large allocation or an exception.
/// </summary>
internal static class WavReader
{
    private const int TagPcm = 1, TagMp3 = 0x55, TagExtensible = 0xFFFE;

    /// <summary>The tail of every KSDATAFORMAT_SUBTYPE GUID after its first four bytes: -0000-0010-8000-00AA00389B71.</summary>
    private static ReadOnlySpan<byte> SubformatTail => [0x00, 0x00, 0x10, 0x00, 0x80, 0x00, 0x00, 0xAA, 0x00, 0x38, 0x9B, 0x71];

    /// <summary>True when the bytes start like a RIFF WAVE file.</summary>
    public static bool IsWav(ReadOnlySpan<byte> file) =>
        file.Length >= 12 && file[..4].SequenceEqual("RIFF"u8) && file.Slice(8, 4).SequenceEqual("WAVE"u8);

    /// <summary>The file's content, or null when it is not a WAV file this reader supports.</summary>
    public static WavContent? Read(ReadOnlySpan<byte> file)
    {
        if (!IsWav(file)) return null;

        int fmtOffset = -1, fmtLength = 0, dataOffset = -1, dataLength = 0;
        long pos = 12;
        while (pos + 8 <= file.Length)
        {
            var id = file.Slice((int)pos, 4);
            long size = BinaryPrimitives.ReadUInt32LittleEndian(file.Slice((int)pos + 4, 4));
            var body = (int)pos + 8;
            var available = file.Length - body;
            if (id.SequenceEqual("fmt "u8) && fmtOffset < 0)
            {
                if (size > available) return null;
                fmtOffset = body;
                fmtLength = (int)size;
            }
            else if (id.SequenceEqual("data"u8) && dataOffset < 0)
            {
                dataOffset = body;
                dataLength = (int)Math.Min(size, available);
            }
            pos = body + size + (size & 1); // long arithmetic: a huge size ends the walk rather than wrapping
        }
        if (fmtOffset < 0 || dataOffset < 0 || fmtLength < 16) return null;

        var fmt = file.Slice(fmtOffset, fmtLength);
        int tag = BinaryPrimitives.ReadUInt16LittleEndian(fmt);
        int channels = BinaryPrimitives.ReadUInt16LittleEndian(fmt[2..]);
        var rate = BinaryPrimitives.ReadInt32LittleEndian(fmt[4..]);
        int bits = BinaryPrimitives.ReadUInt16LittleEndian(fmt[14..]);
        if (tag == TagExtensible)
        {
            if (fmtLength < 40 || !fmt.Slice(28, 12).SequenceEqual(SubformatTail)) return null;
            tag = BinaryPrimitives.ReadUInt16LittleEndian(fmt[24..]);
            if (BinaryPrimitives.ReadUInt16LittleEndian(fmt[26..]) != 0) return null;
        }

        if (tag == TagMp3) return dataLength > 0 ? new WavMp3(dataOffset, dataLength) : null;
        if (tag != TagPcm || channels is not (1 or 2) || bits is not (8 or 16) || !AudioFile.SupportedRate(rate)) return null;

        var frameBytes = channels * bits / 8;
        var frames = dataLength / frameBytes;
        if (frames == 0) return null;

        var data = file.Slice(dataOffset, frames * frameBytes);
        var samples = new short[frames * channels];
        if (bits == 8)
            for (var i = 0; i < samples.Length; i++) samples[i] = (short)((data[i] - 128) << 8);
        else
            for (var i = 0; i < samples.Length; i++) samples[i] = BinaryPrimitives.ReadInt16LittleEndian(data[(2 * i)..]);
        return new WavPcm(new PcmAudio(channels, rate, samples));
    }
}

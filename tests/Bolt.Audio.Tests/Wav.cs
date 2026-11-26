using System.Buffers.Binary;
using System.Text;

namespace Bolt.Audio.Tests;

/// <summary>Builds WAV files chunk by chunk, including broken ones.</summary>
internal sealed class Wav
{
    private readonly MemoryStream _body = new();

    /// <summary>A plain PCM file: RIFF header, "fmt " and "data".</summary>
    public static byte[] Pcm(int channels, int rate, int bits, byte[] data) =>
        new Wav().Fmt(1, channels, rate, bits).Chunk("data", data).ToBytes();

    /// <summary>A 16-bit file whose samples are the given values (interleaved).</summary>
    public static byte[] Pcm16(int channels, int rate, params short[] samples)
    {
        var data = new byte[samples.Length * 2];
        for (var i = 0; i < samples.Length; i++) BinaryPrimitives.WriteInt16LittleEndian(data.AsSpan(i * 2), samples[i]);
        return Pcm(channels, rate, 16, data);
    }

    /// <summary>A 16-bit file of silence lasting <paramref name="seconds"/>, mono unless told otherwise.</summary>
    public static byte[] Silence(double seconds, int rate = 8000, int channels = 1) =>
        Pcm(channels, rate, 16, new byte[(int)Math.Round(seconds * rate) * 2 * channels]);

    public Wav Fmt(int tag, int channels, int rate, int bits, byte[]? extra = null)
    {
        var block = channels * bits / 8;
        var fmt = new byte[16 + (extra?.Length ?? 0)];
        BinaryPrimitives.WriteUInt16LittleEndian(fmt.AsSpan(0), (ushort)tag);
        BinaryPrimitives.WriteUInt16LittleEndian(fmt.AsSpan(2), (ushort)channels);
        BinaryPrimitives.WriteInt32LittleEndian(fmt.AsSpan(4), rate);
        BinaryPrimitives.WriteInt32LittleEndian(fmt.AsSpan(8), rate * block);
        BinaryPrimitives.WriteUInt16LittleEndian(fmt.AsSpan(12), (ushort)block);
        BinaryPrimitives.WriteUInt16LittleEndian(fmt.AsSpan(14), (ushort)bits);
        extra?.CopyTo(fmt, 16);
        return Chunk("fmt ", fmt);
    }

    /// <summary>An extensible format (tag 0xFFFE) whose subformat GUID starts with <paramref name="subTag"/>.</summary>
    public Wav FmtExtensible(int subTag, int channels, int rate, int bits)
    {
        var extra = new byte[24];
        BinaryPrimitives.WriteUInt16LittleEndian(extra.AsSpan(0), 22);
        BinaryPrimitives.WriteUInt16LittleEndian(extra.AsSpan(2), (ushort)bits);
        BinaryPrimitives.WriteUInt32LittleEndian(extra.AsSpan(4), channels == 1 ? 4u : 3u);
        // KSDATAFORMAT_SUBTYPE_PCM is 00000001-0000-0010-8000-00AA00389B71; its first two bytes are the format tag.
        byte[] guid = [0, 0, 0, 0, 0x00, 0x00, 0x10, 0x00, 0x80, 0x00, 0x00, 0xAA, 0x00, 0x38, 0x9B, 0x71];
        BinaryPrimitives.WriteUInt16LittleEndian(guid, (ushort)subTag);
        guid.CopyTo(extra, 8);
        return Fmt(0xFFFE, channels, rate, bits, extra);
    }

    /// <summary>A chunk with its true size, padded to an even length.</summary>
    public Wav Chunk(string id, byte[] body) => Chunk(id, body, (uint)body.Length);

    /// <summary>A chunk whose size field says <paramref name="declaredSize"/>, whatever the body really is.</summary>
    public Wav Chunk(string id, byte[] body, uint declaredSize)
    {
        _body.Write(Encoding.ASCII.GetBytes(id));
        Span<byte> size = stackalloc byte[4];
        BinaryPrimitives.WriteUInt32LittleEndian(size, declaredSize);
        _body.Write(size);
        _body.Write(body);
        if ((body.Length & 1) != 0) _body.WriteByte(0);
        return this;
    }

    public byte[] ToBytes()
    {
        var body = _body.ToArray();
        var file = new byte[12 + body.Length];
        Encoding.ASCII.GetBytes("RIFF").CopyTo(file, 0);
        BinaryPrimitives.WriteUInt32LittleEndian(file.AsSpan(4), (uint)(4 + body.Length));
        Encoding.ASCII.GetBytes("WAVE").CopyTo(file, 8);
        body.CopyTo(file, 12);
        return file;
    }
}

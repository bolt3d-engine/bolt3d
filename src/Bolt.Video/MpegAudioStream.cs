namespace Bolt.Video;

/// <summary>
/// The audio of an MPEG program stream (a movie's MPEG audio, layer 2 normally) as a forward-only stream of bytes,
/// ready for an MPEG audio decoder. It owns the underlying stream. An ID3v2 tag header anywhere in the audio that claims
/// more than <see cref="MaxTagBytes"/> is defused: its 'I' is handed out as 0x00. An MPEG audio decoder that meets a tag
/// while it looks for a frame allocates by the size the tag claims (NLayer: twice it), and a movie's audio holds no tag.
/// </summary>
public sealed class MpegAudioStream : Stream
{
    /// <summary>How far into the file the first audio packet is looked for.</summary>
    public const int ProbeBytes = 1 << 20;

    /// <summary>The largest ID3v2 tag size handed out as it is; the header of a larger tag is defused.</summary>
    public const int MaxTagBytes = 64 * 1024;

    private readonly MpegDemuxer _demuxer;
    private readonly byte[] _packet = new byte[65535];
    private int _packetLength;
    private int _packetPosition;
    private long _handedOut;
    // The bytes taken from the packets and not yet handed out, as a ring: at most a tag header's length, so that a byte
    // is handed out only once the bytes after it that decide whether it starts a large tag are known.
    private const int TagHeaderBytes = 10, RingMask = 15;
    private readonly byte[] _held = new byte[RingMask + 1];
    private int _heldStart, _heldCount;
    private bool _audioEnded;

    private MpegAudioStream(MpegDemuxer demuxer) => _demuxer = demuxer;

    /// <summary>The audio of the movie file, or null when it cannot be opened, is not MPEG or has no audio packet early on.</summary>
    public static MpegAudioStream? Open(string path)
    {
        FileStream file;
        try
        {
            file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            return null;
        }
        return Open(file);
    }

    /// <summary>The audio of the program stream, which is then owned; null (the stream disposed) when it is not MPEG or has no
    /// audio packet in the first <see cref="ProbeBytes"/>.</summary>
    public static MpegAudioStream? Open(Stream source)
    {
        MpegAudioStream? audio = null;
        try
        {
            audio = new MpegAudioStream(new MpegDemuxer(source));
            if (audio._demuxer.LooksLikeMpeg && !audio._demuxer.IsBareVideo && audio.FillPacket(ProbeBytes)) return audio;
        }
        catch
        {
            if (audio is null) source.Dispose();
            else audio.Dispose();
            throw;
        }
        audio.Dispose();
        return null;
    }

    public override bool CanRead => true;
    public override bool CanSeek => false;
    public override bool CanWrite => false;
    public override long Length => throw new NotSupportedException();

    /// <summary>The number of bytes handed out so far.</summary>
    public override long Position
    {
        get => _handedOut;
        set => throw new NotSupportedException();
    }

    public override int Read(byte[] buffer, int offset, int count) => Read(buffer.AsSpan(offset, count));

    public override int Read(Span<byte> buffer)
    {
        var total = 0;
        while (total < buffer.Length)
        {
            FillHeld();
            if (_heldCount == 0) break;
            var b = _held[_heldStart];
            buffer[total++] = b == (byte)'I' && HoldsLargeTagHeader() ? (byte)0 : b;
            _heldStart = (_heldStart + 1) & RingMask;
            _heldCount--;
        }
        _handedOut += total;
        return total;
    }

    public override void Flush() { }
    public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
    public override void SetLength(long value) => throw new NotSupportedException();
    public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

    protected override void Dispose(bool disposing)
    {
        if (disposing) _demuxer.Dispose();
        base.Dispose(disposing);
    }

    /// <summary>Takes bytes from the packets until a tag header's length is held or the audio ends.</summary>
    private void FillHeld()
    {
        while (_heldCount < TagHeaderBytes && !_audioEnded)
        {
            if (_packetPosition == _packetLength && !FillPacket())
            {
                _audioEnded = true;
                return;
            }
            _held[(_heldStart + _heldCount) & RingMask] = _packet[_packetPosition++];
            _heldCount++;
        }
    }

    private byte Held(int index) => _held[(_heldStart + index) & RingMask];

    /// <summary>The held bytes start with an ID3v2 tag header ("ID3", two version bytes below 0xFF, flags, four size bytes
    /// below 0x80) whose syncsafe size is above <see cref="MaxTagBytes"/>.</summary>
    private bool HoldsLargeTagHeader()
    {
        if (_heldCount < TagHeaderBytes || Held(0) != 'I' || Held(1) != 'D' || Held(2) != '3' || Held(3) == 0xFF ||
            Held(4) == 0xFF) return false;
        var size = 0;
        for (var i = 6; i < TagHeaderBytes; i++)
        {
            var b = Held(i);
            if (b >= 0x80) return false;
            size = (size << 7) | b;
        }
        return size > MaxTagBytes;
    }

    /// <summary>Loads the next audio packet; false at the end of the data, or when more than <paramref name="byteLimit"/>
    /// bytes were taken from the source without finding one (the probe).</summary>
    private bool FillPacket(long byteLimit = long.MaxValue)
    {
        _packetPosition = 0;
        _packetLength = 0;
        while (_demuxer.BytesRead <= byteLimit && _demuxer.TryReadPacket(out var stream, out var payload))
        {
            if (stream != MpegDemuxer.AudioStream) continue;
            payload.CopyTo(_packet);
            _packetLength = payload.Length;
            return true;
        }
        return false;
    }
}

namespace Bolt.Video;

/// <summary>
/// The audio of an MPEG program stream (a movie's MPEG audio, layer 2 normally) as a forward-only stream of bytes,
/// ready for an MPEG audio decoder. It owns the underlying stream.
/// </summary>
public sealed class MpegAudioStream : Stream
{
    /// <summary>How far into the file the first audio packet is looked for.</summary>
    public const int ProbeBytes = 1 << 20;

    private readonly MpegDemuxer _demuxer;
    private readonly byte[] _packet = new byte[65535];
    private int _packetLength;
    private int _packetPosition;
    private long _handedOut;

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

    /// <summary>The audio of the program stream, which is then owned; null (the stream disposed) when it is not MPEG, has no
    /// audio packet in the first <see cref="ProbeBytes"/>, or its audio starts with "ID3": an ID3v2 tag, which a movie's
    /// audio stream never holds and which an MPEG audio decoder may allocate by the size it claims (the guard against
    /// that needs a stream that can seek).</summary>
    public static MpegAudioStream? Open(Stream source)
    {
        MpegAudioStream? audio = null;
        try
        {
            audio = new MpegAudioStream(new MpegDemuxer(source));
            if (audio._demuxer.LooksLikeMpeg && !audio._demuxer.IsBareVideo && audio.FillPacket(ProbeBytes) &&
                !audio.StartsWithTag()) return audio;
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
            if (_packetPosition == _packetLength && !FillPacket()) break;
            var n = Math.Min(buffer.Length - total, _packetLength - _packetPosition);
            _packet.AsSpan(_packetPosition, n).CopyTo(buffer[total..]);
            _packetPosition += n;
            total += n;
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

    /// <summary>The first audio bytes are "ID3", or the whole first packet (never empty) is the start of it.</summary>
    private bool StartsWithTag()
    {
        var head = _packet.AsSpan(0, Math.Min(_packetLength, 3));
        return "ID3"u8.StartsWith(head);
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

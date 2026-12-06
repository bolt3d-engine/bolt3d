namespace Bolt.Video;

/// <summary>
/// Plays an MPEG-1 movie file: opens and validates it, turns a time into the frame due, catches up by skipping
/// frames (or, after a long stall in a stream with frequent I pictures, jumping to one), and contains every failure
/// that the movie's content can cause: a damaged or hostile file opens as null or ends the movie, it never throws.
/// </summary>
public sealed class MoviePlayer : IDisposable
{
    /// <summary>The smallest and the largest width and height accepted.</summary>
    public const int MinSide = 16, MaxSide = 2048;

    /// <summary>The size limit of one coded picture, the capacity of the video bit buffer.</summary>
    public const int MaxCodedPictureBytes = 2 << 20;

    /// <summary>How far into the file the sequence header must be found.</summary>
    public const int ProbeBytes = 1 << 20;

    /// <summary>Further behind than this many seconds: jump to an intra picture instead of decoding every frame, when the
    /// stream has shown its I pictures at most this far apart.</summary>
    public const double JumpSeconds = 1.0;

    private readonly MpegDemuxer _demuxer;
    private readonly MpegVideoDecoder _decoder;
    private byte[] _rgba = [];
    private MpegFrame? _frame;
    private bool _converted;
    private bool _disposed;

    private MoviePlayer(MpegDemuxer demuxer, MpegVideoDecoder decoder)
    {
        _demuxer = demuxer;
        _decoder = decoder;
    }

    /// <summary>Opens the movie file for reading (sharing it for reading); null when it is not a playable movie.</summary>
    public static MoviePlayer? Open(string path, int maxSide = MaxSide)
    {
        FileStream stream;
        try
        {
            stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // Deliberately broad: a missing file, a folder, a bad path or a locked file all just mean "not playable".
            return null;
        }
        return Open(stream, maxSide);
    }

    /// <summary>Opens a movie from a stream, which the player owns (it is disposed in every case); null when not playable.</summary>
    public static MoviePlayer? Open(Stream source, int maxSide = MaxSide)
    {
        MpegDemuxer? demuxer = null;
        try
        {
            // While looking for the sequence header the demuxer stops at the limit, however many packets it skips.
            demuxer = new MpegDemuxer(source) { ReadLimit = ProbeBytes };
            if (!demuxer.LooksLikeMpeg)
            {
                demuxer.Dispose();
                return null;
            }
            var buffer = new BitBuffer(MaxCodedPictureBytes);
            var decoder = new MpegVideoDecoder(buffer, Math.Min(maxSide, MaxSide));
            var player = new MoviePlayer(demuxer, decoder);
            buffer.Load = player.Load;
            if (decoder.ReadHeader())
            {
                demuxer.ReadLimit = long.MaxValue;
                if (decoder.Decode() is { } first)
                {
                    player._rgba = new byte[decoder.Width * decoder.Height * 4];
                    player._frame = first;
                    return player;
                }
            }
            demuxer.Dispose();
            return null;
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // Deliberately broad: whatever the movie's content or the stream does, an unplayable file is a null.
            DisposeQuietly(demuxer ?? (IDisposable)source);
            return null;
        }
    }

    /// <summary>The picture size in pixels.</summary>
    public int Width => _decoder.Width;

    /// <inheritdoc cref="Width"/>
    public int Height => _decoder.Height;

    /// <summary>Frames per second.</summary>
    public double FrameRate => _decoder.FrameRate;

    /// <summary>True once the movie has no frame later than the current one, or after a failure or <see cref="Dispose"/>.</summary>
    public bool Ended { get; private set; }

    /// <summary>The index of the current frame; 0 after <see cref="Open(string, int)"/>.</summary>
    public long Frame { get; private set; }

    /// <summary>How many times <see cref="Advance"/> jumped to an intra picture (for tests).</summary>
    internal int Jumps { get; private set; }

    /// <summary>The decoder's <see cref="MpegVideoDecoder.LargestIntraDistance"/> (for tests).</summary>
    internal long LargestIntraDistance => _decoder.LargestIntraDistance;

    /// <summary>
    /// Brings the movie to the given time in seconds: shows the frame due then, which is later than the current one,
    /// or does nothing for a time that is not later (or NaN or negative). False once the movie has ended.
    /// </summary>
    public bool Advance(double seconds)
    {
        if (Ended || _disposed) return false;
        if (double.IsNaN(seconds) || seconds < 0) return true;
        var scaled = Math.Floor(seconds * FrameRate + 1e-6);
        if (!(scaled < 9.0e18))
        {
            Ended = true; // +Infinity or beyond the range of long: past the end
            return false;
        }
        var due = (long)scaled;
        if (due <= Frame) return true;

        try
        {
            // The decoder reuses its frame stores: keep the pixels of the current frame before it moves on.
            EnsureConverted();
            // Jump only when the I pictures passed so far came at least every JumpSeconds, so one is close before the
            // due frame; otherwise (one I picture so far, or long groups) decode through.
            var jumpFrames = (long)Math.Ceiling(JumpSeconds * FrameRate);
            var intraDistance = _decoder.LargestIntraDistance;
            if (due - _decoder.NextFrame > jumpFrames && intraDistance > 0 && intraDistance <= jumpFrames)
            {
                Jumps++;
                if (!_decoder.JumpToIntra(due - jumpFrames))
                {
                    Ended = true;
                    return false;
                }
            }
            while (_decoder.NextFrame < due)
            {
                if (_decoder.Skip()) continue;
                Ended = true;
                return false;
            }
            var index = _decoder.NextFrame;
            if (_decoder.Decode() is not { } frame)
            {
                Ended = true;
                return false;
            }
            _frame = frame;
            _converted = false;
            Frame = index;
            return true;
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // Deliberately broad (damaged data, a failing stream): the movie ends where it breaks.
            Ended = true;
            return false;
        }
    }

    /// <summary>RGBA pixels of the current frame; empty after <see cref="Dispose"/>.</summary>
    public ReadOnlySpan<byte> Pixels
    {
        get
        {
            if (_disposed) return default;
            EnsureConverted();
            return _rgba;
        }
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        Ended = true;
        _frame = null;
        _rgba = [];
        DisposeQuietly(_demuxer);
    }

    private void EnsureConverted()
    {
        if (_converted || _frame is null) return;
        FrameConverter.ToRgba(_frame, _rgba);
        _converted = true;
    }

    /// <summary>The decoder's pull: the next video payload, until the demuxer runs out.</summary>
    private bool Load(BitBuffer buffer)
    {
        while (_demuxer.TryReadPacket(out var stream, out var payload))
        {
            if (stream != MpegDemuxer.VideoStream) continue;
            buffer.Write(payload);
            return true;
        }
        buffer.SignalEnd();
        return false;
    }

    private static void DisposeQuietly(IDisposable disposable)
    {
        try
        {
            disposable.Dispose();
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // Closing a stream that is already failing must not hide the reason the movie is not playable.
        }
    }
}

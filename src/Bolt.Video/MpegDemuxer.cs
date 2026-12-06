// Ported from pl_mpeg (https://github.com/phoboslab/pl_mpeg), MIT licence, copyright Dominic Szablewski.
//
// SPDX-License-Identifier: MIT
//
// Permission is hereby granted, free of charge, to any person obtaining a copy
// of this software and associated documentation files (the "Software"), to deal
// in the Software without restriction, including without limitation the rights
// to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
// copies of the Software, and to permit persons to whom the Software is
// furnished to do so, subject to the following conditions:
//
// The above copyright notice and this permission notice shall be included in all
// copies or substantial portions of the Software.
//
// THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
// IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
// FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
// AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
// LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
// OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
// SOFTWARE.

namespace Bolt.Video;

/// <summary>
/// Splits an MPEG-1 program stream (or a bare video elementary stream) into the payloads of its first video and first
/// audio stream (pl_mpeg's plm_demux, without seeking, time stamps or probing). Whatever the file holds, it never
/// throws: damaged or truncated data ends the packets or is scanned over.
/// </summary>
internal sealed class MpegDemuxer : IDisposable
{
    public const int VideoStream = 0xE0, AudioStream = 0xC0;
    public const int ReadBufferBytes = 64 * 1024;

    private const int MaxPacketBytes = 65535;
    private const int StartPack = 0xBA;
    private const int StartSequence = 0xB3;

    private readonly Stream _source;
    private readonly BitBuffer _buffer = new(4 * ReadBufferBytes);
    private readonly byte[] _chunk = new byte[ReadBufferBytes];
    private bool _sourceDone;
    private bool _finished;

    /// <summary>A demuxer over the stream, which it then owns.</summary>
    public MpegDemuxer(Stream source)
    {
        _source = source;
        _buffer.Load = LoadChunk;
        var head = _buffer.PeekBytes(4);
        if (head.Length == 4 && head[0] == 0 && head[1] == 0 && head[2] == 1)
        {
            IsBareVideo = head[3] == StartSequence;
            LooksLikeMpeg = IsBareVideo || head[3] == StartPack;
        }
        _finished = !LooksLikeMpeg;
    }

    /// <summary>The data starts with 00 00 01 B3 (a sequence header): video without a program stream.</summary>
    public bool IsBareVideo { get; }

    /// <summary>The data starts with a pack header (00 00 01 BA) or is a bare video stream.</summary>
    public bool LooksLikeMpeg { get; }

    /// <summary>The number of bytes taken from the source so far.</summary>
    public long BytesRead { get; private set; }

    /// <summary>Once more than this many bytes were taken from the source, no further packet is read (the end).
    /// Checked for every packet, also those that are skipped; unlimited by default.</summary>
    public long ReadLimit { get; set; } = long.MaxValue;

    /// <summary>
    /// The next video or audio payload (at most 65535 bytes, or <see cref="ReadBufferBytes"/> for bare video) and its
    /// stream; false at the end. The payload is valid until the next call.
    /// </summary>
    public bool TryReadPacket(out int stream, out ReadOnlySpan<byte> payload)
    {
        stream = 0;
        payload = default;
        if (_finished) return false;
        if (IsBareVideo)
        {
            payload = _buffer.TakeBytes(ReadBufferBytes);
            stream = VideoStream;
            _finished = payload.IsEmpty;
            return !_finished;
        }
        while (true)
        {
            if (BytesRead > ReadLimit) return Finish();
            var code = _buffer.NextStartCode();
            if (code == -1) return Finish();
            if (code is VideoStream or AudioStream)
            {
                switch (ReadPacket(out payload))
                {
                    case Packet.Data:
                        stream = code;
                        return true;
                    case Packet.End:
                        return Finish();
                }
            }
            else if (code > StartPack)
            {
                // The system header and the packets of every other stream carry a length: skip them whole.
                if (!_buffer.Has(16)) return Finish();
                var length = _buffer.Read(16);
                if (!_buffer.Has(length * 8)) return Finish();
                _buffer.Skip(length * 8);
            }
        }
    }

    public void Dispose() => _source.Dispose();

    private bool Finish()
    {
        _finished = true;
        return false;
    }

    private enum Packet { Data, Skip, End }

    /// <summary>Reads the rest of a video or audio packet (as plm_demux_decode_packet does): the length, stuffing, the
    /// P-STD field and the time stamps, which are read past.</summary>
    private Packet ReadPacket(out ReadOnlySpan<byte> payload)
    {
        payload = default;
        if (!_buffer.Has(16)) return Packet.End;
        var length = _buffer.Read(16);
        while (length > 0 && _buffer.PeekBytes(1) is [0xFF])
        {
            _buffer.Skip(8);
            length--;
        }
        if (length == 0) return Packet.Skip;
        var header = _buffer.PeekBytes(Math.Min(length, 12));
        if (header.IsEmpty) return Packet.End;

        var at = (header[0] >> 6) == 1 ? 2 : 0; // the P-STD buffer size
        if (at >= header.Length) return Packet.Skip;
        switch ((header[at] >> 4) & 3)
        {
            case 3: at += 10; break; // presentation and decoding time stamps
            case 2: at += 5; break;  // presentation time stamp
            case 0: at += 1; break;  // none
            default: return Packet.Skip; // invalid
        }
        var size = length - at;
        if (at > header.Length || size <= 0) return Packet.Skip;
        _buffer.Skip(at * 8);
        if (!_buffer.Has(size * 8)) return Packet.End;
        payload = _buffer.ReadBytes(size);
        return Packet.Data;
    }

    private bool LoadChunk(BitBuffer buffer)
    {
        if (_sourceDone) return false;
        try
        {
            var count = _source.Read(_chunk, 0, _chunk.Length);
            if (count > 0)
            {
                BytesRead += count;
                buffer.Write(_chunk.AsSpan(0, count));
                return true;
            }
        }
        catch (IOException)
        {
            // A source that fails is treated like one that ends.
        }
        _sourceDone = true;
        return false;
    }
}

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

using System.Buffers.Binary;

namespace Bolt.Video;

/// <summary>
/// A bit reader over a growing byte buffer (pl_mpeg's plm_buffer). Bytes arrive through <see cref="Write"/> or
/// through the <see cref="Load"/> callback when the reader runs dry. Bytes already read are discarded when new ones
/// are written, and the buffer never grows beyond the limit given at construction.
/// </summary>
internal sealed class BitBuffer
{
    private readonly int _maxBytes;
    private byte[] _bytes;
    private int _length;
    private long _bitIndex;
    private bool _signalledEnd;
    private bool _keepReadBytes;
    private long _written;

    /// <summary>A buffer that holds at most <paramref name="maxBytes"/> unread bytes.</summary>
    public BitBuffer(int maxBytes)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(maxBytes, 1);
        _maxBytes = maxBytes;
        _bytes = new byte[Math.Min(maxBytes, 4096)];
    }

    /// <summary>Called when more bytes are needed; it writes some and returns true, or writes nothing and returns false (the end).</summary>
    public Func<BitBuffer, bool>? Load;

    /// <summary>True once <see cref="SignalEnd"/> was called and every bit has been read.</summary>
    public bool Ended => _signalledEnd && _bitIndex == (long)_length * 8;

    /// <summary>Appends bytes after dropping the bytes already read; fails when the unread bytes would exceed the limit.</summary>
    public void Write(ReadOnlySpan<byte> bytes)
    {
        if (!_keepReadBytes) DiscardReadBytes();
        if (bytes.Length > _maxBytes - _length) throw new InvalidDataException("coded data exceeds the limit");
        if (bytes.Length > _bytes.Length - _length)
        {
            var size = _bytes.Length;
            while (size - _length < bytes.Length) size = (int)Math.Min((long)size * 2, _maxBytes);
            Array.Resize(ref _bytes, size);
        }
        bytes.CopyTo(_bytes.AsSpan(_length));
        _length += bytes.Length;
        _written += bytes.Length;
        _signalledEnd = false;
    }

    /// <summary>True once <see cref="SignalEnd"/> was called (and nothing written since): no more bytes will come.</summary>
    public bool EndSignalled => _signalledEnd;

    /// <summary>Declares that no more bytes will be written.</summary>
    public void SignalEnd() => _signalledEnd = true;

    /// <summary>Forgets everything buffered.</summary>
    public void Clear()
    {
        _length = 0;
        _bitIndex = 0;
        _signalledEnd = false;
    }

    /// <summary>True when at least <paramref name="bits"/> unread bits are buffered, asking <see cref="Load"/> for more as needed.</summary>
    public bool Has(int bits)
    {
        while ((long)_length * 8 - _bitIndex < bits)
        {
            if (Load is null) return false;
            var before = _written;
            if (!Load(this) || _written == before) return false;
        }
        return true;
    }

    /// <summary>Reads 0 to 32 bits, the first bit read being the most significant.</summary>
    public int Read(int bits)
    {
        // The usual case: the bits lie in the next four buffered bytes.
        var byteIndex = (int)(_bitIndex >> 3);
        if (bits is > 0 and <= 25 && byteIndex <= _length - 4)
        {
            var word = BinaryPrimitives.ReadUInt32BigEndian(_bytes.AsSpan(byteIndex, 4));
            var shift = (int)(_bitIndex & 7);
            _bitIndex += bits;
            return (int)((word << shift) >> (32 - bits));
        }
        ArgumentOutOfRangeException.ThrowIfNegative(bits);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(bits, 32);
        if (!Has(bits)) throw new EndOfStreamException();
        uint value = 0;
        while (bits > 0)
        {
            var current = _bytes[_bitIndex >> 3];
            var remaining = 8 - (int)(_bitIndex & 7);
            var take = Math.Min(remaining, bits);
            var part = (current >> (remaining - take)) & (0xFF >> (8 - take));
            value = (uint)(((ulong)value << take) | (uint)part);
            _bitIndex += take;
            bits -= take;
        }
        return unchecked((int)value);
    }

    /// <summary>Reads one bit (the same as <c>Read(1)</c>, quicker while the bit is already buffered).</summary>
    public int ReadBit()
    {
        if (_bitIndex < (long)_length << 3)
        {
            var bit = (_bytes[_bitIndex >> 3] >> (7 - (int)(_bitIndex & 7))) & 1;
            _bitIndex++;
            return bit;
        }
        return Read(1);
    }

    /// <summary>Like <see cref="Read"/>, but the reader does not move.</summary>
    public int Peek(int bits)
    {
        var value = Read(bits);
        _bitIndex -= bits;
        return value;
    }

    /// <summary>Moves the reader on; throws <see cref="EndOfStreamException"/> when fewer bits are available.</summary>
    public void Skip(int bits)
    {
        if (bits >= 0 && _bitIndex + bits <= (long)_length << 3)
        {
            _bitIndex += bits;
            return;
        }
        ArgumentOutOfRangeException.ThrowIfNegative(bits);
        if (!Has(bits)) throw new EndOfStreamException();
        _bitIndex += bits;
    }

    /// <summary>Moves the reader to the next byte border.</summary>
    public void Align() => _bitIndex = (_bitIndex + 7) & ~7L;

    /// <summary>
    /// Moves to the next 00 00 01 and returns the byte after it, the reader being placed behind it; -1 (reader near
    /// the end) when there is none.
    /// </summary>
    public int NextStartCode()
    {
        Align();
        while (Has(32))
        {
            var start = (int)(_bitIndex >> 3);
            var span = _bytes.AsSpan(start, _length - start);
            var at = span.IndexOf(StartCodePrefix);
            if (at >= 0 && at + 3 < span.Length)
            {
                _bitIndex = (long)(start + at + 4) * 8;
                return span[at + 3];
            }
            // Keep the last three bytes: they may be the beginning of a start code.
            var advance = at >= 0 ? at : span.Length - 3;
            _bitIndex += (long)advance * 8;
        }
        return -1;
    }

    private static ReadOnlySpan<byte> StartCodePrefix => [0, 0, 1];

    /// <summary>Moves behind the next start code with the given value; false when the data ends first.</summary>
    public bool FindStartCode(int code)
    {
        while (true)
        {
            var current = NextStartCode();
            if (current == code) return true;
            if (current == -1) return false;
        }
    }

    /// <summary>True when a start code with the given value lies ahead; the reader does not move.</summary>
    public bool HasStartCode(int code) => LookAhead(buffer => buffer.FindStartCode(code));

    /// <summary>
    /// Runs <paramref name="scan"/> on this buffer, then moves the reader back to where it was. The bytes the scan
    /// reads are kept meanwhile (those read before the scan are dropped), so a long scan can hit the limit (<see cref="InvalidDataException"/>).
    /// </summary>
    public T LookAhead<T>(Func<BitBuffer, T> scan)
    {
        // Drop what was read before the scan: when the scan is the only caller that loads (a decoder that looks ahead
        // for the next picture before decoding this one), a Write during it keeps read bytes and they would pile up.
        if (!_keepReadBytes) DiscardReadBytes();
        var previous = _bitIndex;
        var previousKeep = _keepReadBytes;
        _keepReadBytes = true;
        try
        {
            return scan(this);
        }
        finally
        {
            _bitIndex = previous;
            _keepReadBytes = previousKeep;
        }
    }

    /// <summary>True when the next <paramref name="bits"/> bits are available and not all zero; the reader does not move.</summary>
    public bool PeekNonZero(int bits) => Has(bits) && Peek(bits) != 0;

    /// <summary>
    /// The next <paramref name="count"/> bytes without moving the reader, or an empty span when fewer are available.
    /// The reader must be on a byte border. The span is valid until the next call that can load or write.
    /// </summary>
    public ReadOnlySpan<byte> PeekBytes(int count)
    {
        RequireAligned();
        if (count == 0 || !Has(checked(count * 8))) return default;
        return _bytes.AsSpan((int)(_bitIndex >> 3), count);
    }

    /// <summary>Like <see cref="PeekBytes"/> but moves the reader behind the bytes; throws when they are not all there.</summary>
    public ReadOnlySpan<byte> ReadBytes(int count)
    {
        var bytes = PeekBytes(count);
        if (count > 0 && bytes.IsEmpty) throw new EndOfStreamException();
        _bitIndex += (long)count * 8;
        return bytes;
    }

    /// <summary>Up to <paramref name="max"/> of the bytes available now (loading when none are); empty at the end. Moves the reader.</summary>
    public ReadOnlySpan<byte> TakeBytes(int max)
    {
        RequireAligned();
        if (max <= 0 || !Has(8)) return default;
        var start = (int)(_bitIndex >> 3);
        var count = Math.Min(max, _length - start);
        _bitIndex += (long)count * 8;
        return _bytes.AsSpan(start, count);
    }

    private void RequireAligned()
    {
        if ((_bitIndex & 7) != 0) throw new InvalidOperationException("the reader is not on a byte border");
    }

    private void DiscardReadBytes()
    {
        var read = (int)(_bitIndex >> 3);
        if (read == 0) return;
        if (read < _length) Buffer.BlockCopy(_bytes, read, _bytes, 0, _length - read);
        _length -= read;
        _bitIndex -= (long)read * 8;
    }
}

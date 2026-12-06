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

using static Bolt.Video.MpegVideoTables;

namespace Bolt.Video;

/// <summary>
/// Decodes MPEG-1 video (pl_mpeg's plm_video): I, P and B pictures from a <see cref="BitBuffer"/> that is fed with the
/// video stream, frames given in display order. Damaged data shows as <see cref="InvalidDataException"/>,
/// <see cref="EndOfStreamException"/>, <see cref="IndexOutOfRangeException"/> or <see cref="ArgumentException"/>;
/// after one the decoder holds no consistent pictures and should be dropped.
/// </summary>
internal sealed class MpegVideoDecoder
{
    /// <summary>The smallest width and height accepted.</summary>
    public const int MinSide = 16;

    private const int PictureIntra = 1, PicturePredictive = 2, PictureB = 3;
    private const int StartPicture = 0x00, StartSliceFirst = 0x01, StartSliceLast = 0xAF;
    private const int StartUserData = 0xB2, StartSequence = 0xB3, StartExtension = 0xB5;

    /// <summary>The sequence header after its start code: 64 bits and at most two quantiser matrices.</summary>
    private const int SequenceHeaderBits = 64 + 2 * 64 * 8;

    private static readonly double[] FrameRates = [0, 24000.0 / 1001, 24, 25, 30000.0 / 1001, 30, 50, 60000.0 / 1001, 60];

    private readonly BitBuffer _buffer;
    private readonly int _maxSide;
    private readonly byte[] _intraQuantMatrix = new byte[64];
    private readonly byte[] _nonIntraQuantMatrix = new byte[64];
    private readonly int[] _block = new int[64];
    private readonly int[] _dcPredictor = new int[3];

    // The three frame stores as in pl_mpeg: the picture being decoded and the two latest reference pictures.
    private MpegFrame _current = null!, _forward = null!, _backward = null!;
    // The references the picture being decoded predicts from.
    private MpegFrame _predictForward = null!, _predictBackward = null!;
    private bool _hasHeader;
    private int _startCode = -1;
    private bool _referenceWaiting;
    private long _picturesRead;
    // The pictures whose type was looked at (by stream position), and the display index of the latest I picture: open
    // while B pictures right behind it still add to it, closed by the next I or P picture.
    private long _picturesNoted;
    private long _intraDisplay = -1, _closedIntraDisplay = -1;
    private bool _intraOpen;

    private int _mbWidth, _mbHeight, _mbSize;
    private int _pictureType;
    private MotionState _motionForward, _motionBackward;
    private int _quantizerScale;
    private bool _sliceBegin;
    private int _macroblockAddress, _mbRow, _mbCol;
    private bool _macroblockIntra;

    private struct MotionState
    {
        public bool FullPel, IsSet;
        public int RSize, H, V;
    }

    /// <summary>A decoder reading from the buffer; pictures wider or higher than <paramref name="maxSide"/> are refused.</summary>
    public MpegVideoDecoder(BitBuffer buffer, int maxSide)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(maxSide, MinSide);
        _buffer = buffer;
        _maxSide = maxSide;
    }

    /// <summary>The display size; 0 until the sequence header was read.</summary>
    public int Width { get; private set; }

    /// <inheritdoc cref="Width"/>
    public int Height { get; private set; }

    /// <summary>Frames per second; 0 until the sequence header was read.</summary>
    public double FrameRate { get; private set; }

    /// <summary>The display index of the frame the next <see cref="Decode"/> gives (or <see cref="Skip"/> passes).</summary>
    public long NextFrame { get; private set; }

    /// <summary>
    /// The largest distance in frames (display indices) between consecutive I pictures passed so far, by
    /// <see cref="Decode"/>, <see cref="Skip"/> and <see cref="JumpToIntra"/> alike; 0 until two I pictures were seen. An
    /// I picture's display index is known once the B pictures right behind it have been passed.
    /// </summary>
    public long LargestIntraDistance { get; private set; }

    /// <summary>
    /// Reads the sequence header unless that was done; false when there is none in the data (yet). Throws
    /// <see cref="InvalidDataException"/>, before allocating anything, for a size outside <see cref="MinSide"/> to the
    /// limit, a frame-rate code outside 1 to 8, or an extension start code right after the header (MPEG-2).
    /// </summary>
    public bool ReadHeader()
    {
        if (_hasHeader) return true;
        if (_startCode != StartSequence) _startCode = _buffer.FindStartCode(StartSequence) ? StartSequence : -1;
        if (_startCode == -1 || !_buffer.Has(SequenceHeaderBits)) return false;

        var width = _buffer.Read(12);
        var height = _buffer.Read(12);
        _buffer.Skip(4); // pixel aspect ratio
        var rateCode = _buffer.Read(4);
        _startCode = -1;
        if (width < MinSide || height < MinSide || width > _maxSide || height > _maxSide)
            throw new InvalidDataException($"unsupported picture size {width}x{height}");
        if (rateCode is < 1 or > 8) throw new InvalidDataException($"unsupported frame rate code {rateCode}");
        _buffer.Skip(18 + 1 + 10 + 1); // bit rate, marker, buffer size, constrained parameters flag
        ReadQuantMatrix(_intraQuantMatrix, IntraQuantMatrix);
        ReadQuantMatrix(_nonIntraQuantMatrix, NonIntraQuantMatrix);
        _buffer.Align();
        if (_buffer.PeekBytes(4) is [0, 0, 1, StartExtension]) throw new InvalidDataException("MPEG-2 video");

        _mbWidth = (width + 15) >> 4;
        _mbHeight = (height + 15) >> 4;
        _mbSize = _mbWidth * _mbHeight;
        _current = new MpegFrame(width, height);
        _forward = new MpegFrame(width, height);
        _backward = new MpegFrame(width, height);
        Width = width;
        Height = height;
        FrameRate = FrameRates[rateCode];
        _hasHeader = true;
        return true;
    }

    /// <summary>
    /// The next frame in display order, or null at the end. Reference pictures come out one picture late, B pictures
    /// at once, and the last reference picture at the end. The frame is valid until the next call.
    /// </summary>
    public MpegFrame? Decode() => Advance(decodeB: true, out var frame) ? frame : null;

    /// <summary>As <see cref="Decode"/>, but a B picture is not decoded and no frame is given; false at the end.</summary>
    public bool Skip() => Advance(decodeB: false, out _);

    /// <summary>
    /// Passes over coded pictures without decoding them until an I picture whose display index is at least
    /// <paramref name="frame"/>, forgets the references, decodes that picture and holds it. The display index of an I
    /// picture is its position (its number in stream order from 0) plus the number of B pictures right behind it,
    /// which are passed over too (they would need the reference before it); <see cref="NextFrame"/> becomes that
    /// index. False at the end.
    /// </summary>
    public bool JumpToIntra(long frame)
    {
        if (!_hasHeader && !ReadHeader()) return false;
        _referenceWaiting = false;
        while (true)
        {
            if (!FindPicture()) return false;
            if (NotePicture() == PictureIntra &&
                (_picturesRead >= frame || _picturesRead + _buffer.LookAhead(CountBPicturesAhead) >= frame)) break;
            PassOverPicture();
        }
        if (!PictureIsWhole()) return false;
        var position = _picturesRead;
        DecodePicture();
        _referenceWaiting = true;
        NextFrame = position;
        while (FindPicture() && NotePicture() == PictureB)
        {
            PassOverPicture();
            NextFrame++;
        }
        return true;
    }

    /// <summary>
    /// The core of <see cref="Decode"/> and <see cref="Skip"/> (plm_video_decode): decodes pictures until one gives a
    /// frame; false when the data ends (or, while more data may come, the next picture is not wholly there).
    /// </summary>
    private bool Advance(bool decodeB, out MpegFrame? frame)
    {
        frame = null;
        if (!_hasHeader && !ReadHeader()) return false;
        while (frame is null)
        {
            if (!FindPicture())
            {
                // At the end the reference picture still waiting is given. (pl_mpeg gives it only when the last
                // picture was not a B picture, which loses the last reference of a stream that ends with B pictures.)
                if (!_referenceWaiting || !_buffer.EndSignalled) return false;
                _referenceWaiting = false;
                frame = _backward;
                break;
            }
            var type = NotePicture();
            if (type == PictureB && !decodeB)
            {
                PassOverPicture();
                break;
            }
            if (!PictureIsWhole()) return false;
            DecodePicture();
            if (type == PictureB) frame = _current;
            else if (_referenceWaiting) frame = _forward;
            else _referenceWaiting = true;
        }
        NextFrame++;
        return true;
    }

    private void ReadQuantMatrix(byte[] matrix, byte[] defaults)
    {
        if (_buffer.ReadBit() == 0)
        {
            defaults.CopyTo(matrix, 0);
            return;
        }
        for (var i = 0; i < 64; i++) matrix[ZigZag[i]] = (byte)_buffer.Read(8);
    }

    /// <summary>Moves behind the next picture start code unless the reader is there already; false at the end.</summary>
    private bool FindPicture()
    {
        if (_startCode != StartPicture) _startCode = _buffer.FindStartCode(StartPicture) ? StartPicture : -1;
        return _startCode == StartPicture;
    }

    /// <summary>The coding type of the picture whose start code was just read; the reader does not move.</summary>
    private int PeekPictureType() => _buffer.Peek(10 + 3) & 7;

    /// <summary>
    /// The type of the picture whose start code was just read (as <see cref="PeekPictureType"/>), counted the first time
    /// it is looked at for <see cref="LargestIntraDistance"/>: a B picture adds one to the display index of the I
    /// picture before it while that is open; any other picture closes it.
    /// </summary>
    private int NotePicture()
    {
        var type = PeekPictureType();
        // Looked at before: it was not wholly there yet, or a jump stopped in front of it.
        if (_picturesRead < _picturesNoted) return type;
        _picturesNoted = _picturesRead + 1;
        if (type == PictureB)
        {
            if (_intraOpen) _intraDisplay++;
            return type;
        }
        if (_intraOpen)
        {
            if (_closedIntraDisplay >= 0)
                LargestIntraDistance = Math.Max(LargestIntraDistance, _intraDisplay - _closedIntraDisplay);
            _closedIntraDisplay = _intraDisplay;
            _intraOpen = false;
        }
        if (type == PictureIntra)
        {
            _intraDisplay = _picturesRead;
            _intraOpen = true;
        }
        return type;
    }

    /// <summary>True when the next picture start code is in the buffer or no more data will come, so the whole
    /// picture can be decoded.</summary>
    private bool PictureIsWhole() => _buffer.HasStartCode(StartPicture) || _buffer.EndSignalled;

    /// <summary>The number of B pictures that follow the picture whose start code was just read, up to the next I or P
    /// picture or the end. Used through <see cref="BitBuffer.LookAhead"/>.</summary>
    private static int CountBPicturesAhead(BitBuffer buffer)
    {
        var count = 0;
        while (buffer.FindStartCode(StartPicture) && (buffer.Peek(10 + 3) & 7) == PictureB) count++;
        return count;
    }

    /// <summary>Counts the picture whose start code was just read without decoding it.</summary>
    private void PassOverPicture()
    {
        _picturesRead++;
        _startCode = -1;
    }

    private void DecodePicture()
    {
        _picturesRead++;
        _buffer.Skip(10); // temporal reference
        _pictureType = _buffer.Read(3);
        _buffer.Skip(16); // vbv delay
        if (_pictureType is < PictureIntra or > PictureB)
            throw new InvalidDataException($"unsupported picture type {_pictureType}");
        if (_pictureType is PicturePredictive or PictureB) ReadMotionCode(ref _motionForward);
        if (_pictureType == PictureB) ReadMotionCode(ref _motionBackward);

        var isReference = _pictureType != PictureB;
        _predictForward = isReference ? _backward : _forward;
        _predictBackward = _backward;
        Array.Clear(_block);

        // Find the first slice; skip extension and user data.
        do _startCode = _buffer.NextStartCode();
        while (_startCode is StartExtension or StartUserData);

        while (_startCode is >= StartSliceFirst and <= StartSliceLast)
        {
            DecodeSlice(_startCode);
            if (_macroblockAddress >= _mbSize - 1) break;
            _startCode = _buffer.NextStartCode();
        }

        // A reference picture becomes the backward reference; the older one moves to forward.
        if (isReference) (_forward, _backward, _current) = (_backward, _current, _forward);
    }

    private void ReadMotionCode(ref MotionState motion)
    {
        motion.FullPel = _buffer.ReadBit() == 1;
        var fCode = _buffer.Read(3);
        if (fCode == 0) throw new InvalidDataException("motion code 0");
        motion.RSize = fCode - 1;
    }

    private void DecodeSlice(int slice)
    {
        _sliceBegin = true;
        _macroblockAddress = (slice - 1) * _mbWidth - 1;
        _motionForward.H = _motionForward.V = _motionBackward.H = _motionBackward.V = 0;
        ResetDcPredictors();
        _quantizerScale = _buffer.Read(5);
        while (_buffer.ReadBit() == 1) _buffer.Skip(8); // extra information
        do DecodeMacroblock();
        while (_macroblockAddress < _mbSize - 1 && _buffer.PeekNonZero(23));
    }

    private void ResetDcPredictors() => _dcPredictor[0] = _dcPredictor[1] = _dcPredictor[2] = 128;

    private void DecodeMacroblock()
    {
        var increment = 0;
        var code = ReadVlc(MacroblockAddressIncrement);
        while (code == 34) code = ReadVlc(MacroblockAddressIncrement); // stuffing
        while (code == 35) // escape
        {
            increment += 33;
            code = ReadVlc(MacroblockAddressIncrement);
        }
        increment += code;

        if (_sliceBegin)
        {
            // The first increment of a slice counts from the end of the previous row.
            _sliceBegin = false;
            _macroblockAddress += increment;
        }
        else
        {
            if (_macroblockAddress + increment >= _mbSize) throw new InvalidDataException("macroblock address out of range");
            if (increment > 1)
            {
                // Skipped macroblocks reset the DC predictors, and in P pictures the motion vectors.
                ResetDcPredictors();
                if (_pictureType == PicturePredictive) _motionForward.H = _motionForward.V = 0;
            }
            while (increment > 1)
            {
                SetMacroblockAddress(_macroblockAddress + 1);
                PredictMacroblock();
                increment--;
            }
            _macroblockAddress++;
        }
        SetMacroblockAddress(_macroblockAddress);

        var type = ReadVlc(_pictureType switch
        {
            PictureIntra => MacroblockTypeIntra,
            PicturePredictive => MacroblockTypePredictive,
            _ => MacroblockTypeB,
        });
        _macroblockIntra = (type & 0x01) != 0;
        _motionForward.IsSet = (type & 0x08) != 0;
        _motionBackward.IsSet = (type & 0x04) != 0;
        if ((type & 0x10) != 0) _quantizerScale = _buffer.Read(5);

        if (_macroblockIntra)
        {
            // Intra macroblocks reset the motion vectors.
            _motionForward.H = _motionForward.V = _motionBackward.H = _motionBackward.V = 0;
        }
        else
        {
            // Predicted macroblocks reset the DC predictors.
            ResetDcPredictors();
            DecodeMotionVectors();
            PredictMacroblock();
        }

        var pattern = (type & 0x02) != 0 ? ReadVlc(CodedBlockPattern) : _macroblockIntra ? 0x3F : 0;
        for (int block = 0, mask = 0x20; block < 6; block++, mask >>= 1)
        {
            if ((pattern & mask) != 0) DecodeBlock(block);
        }
    }

    private void SetMacroblockAddress(int address)
    {
        _macroblockAddress = address;
        if (address < 0 || address >= _mbSize) throw new InvalidDataException("macroblock address out of range");
        _mbRow = address / _mbWidth;
        _mbCol = address % _mbWidth;
    }

    private void DecodeMotionVectors()
    {
        if (_motionForward.IsSet)
        {
            _motionForward.H = DecodeMotionVector(_motionForward.RSize, _motionForward.H);
            _motionForward.V = DecodeMotionVector(_motionForward.RSize, _motionForward.V);
        }
        else if (_pictureType == PicturePredictive)
        {
            // No motion in a P picture macroblock: the vectors reset.
            _motionForward.H = _motionForward.V = 0;
        }
        if (_motionBackward.IsSet)
        {
            _motionBackward.H = DecodeMotionVector(_motionBackward.RSize, _motionBackward.H);
            _motionBackward.V = DecodeMotionVector(_motionBackward.RSize, _motionBackward.V);
        }
    }

    private int DecodeMotionVector(int rSize, int motion)
    {
        var fScale = 1 << rSize;
        var code = ReadVlc(Motion);
        int delta;
        if (code != 0 && fScale != 1)
        {
            var r = _buffer.Read(rSize);
            delta = ((Math.Abs(code) - 1) << rSize) + r + 1;
            if (code < 0) delta = -delta;
        }
        else
        {
            delta = code;
        }
        motion += delta;
        if (motion > (fScale << 4) - 1) motion -= fScale << 5;
        else if (motion < -(fScale << 4)) motion += fScale << 5;
        return motion;
    }

    private void PredictMacroblock()
    {
        int forwardH = _motionForward.H, forwardV = _motionForward.V;
        if (_motionForward.FullPel)
        {
            forwardH <<= 1;
            forwardV <<= 1;
        }
        if (_pictureType != PictureB)
        {
            PredictFrom(_predictForward, forwardH, forwardV, average: false);
            return;
        }
        int backwardH = _motionBackward.H, backwardV = _motionBackward.V;
        if (_motionBackward.FullPel)
        {
            backwardH <<= 1;
            backwardV <<= 1;
        }
        if (_motionForward.IsSet)
        {
            PredictFrom(_predictForward, forwardH, forwardV, average: false);
            if (_motionBackward.IsSet) PredictFrom(_predictBackward, backwardH, backwardV, average: true);
        }
        else
        {
            PredictFrom(_predictBackward, backwardH, backwardV, average: false);
        }
    }

    /// <summary>Copies the macroblock moved by the vector (in half pixels) from the reference, or averages it with
    /// what the current macroblock holds.</summary>
    private void PredictFrom(MpegFrame reference, int motionH, int motionV, bool average)
    {
        PredictPlane(reference.Y, _current.Y, motionH, motionV, 16, average);
        PredictPlane(reference.Cr, _current.Cr, motionH / 2, motionV / 2, 8, average);
        PredictPlane(reference.Cb, _current.Cb, motionH / 2, motionV / 2, 8, average);
    }

    /// <summary>
    /// plm_video_process_macroblock for one plane. A source block that reaches outside the plane (which a valid
    /// stream does not do) takes the nearest edge sample for every sample outside.
    /// </summary>
    private void PredictPlane(byte[] source, byte[] dest, int motionH, int motionV, int size, bool average)
    {
        int stride = _mbWidth * size, planeHeight = _mbHeight * size;
        int halfH = motionH & 1, halfV = motionV & 1;
        int sx = _mbCol * size + (motionH >> 1), sy = _mbRow * size + (motionV >> 1);
        var di = _mbRow * size * stride + _mbCol * size;
        if (sx < 0 || sy < 0 || sx + size + halfH > stride || sy + size + halfV > planeHeight)
        {
            PredictPlaneAtEdge(source, dest, stride, planeHeight, sx, sy, di, size, halfH, halfV, average);
            return;
        }
        var si = sy * stride + sx;
        var mode = (average ? 4 : 0) | (halfH << 1) | halfV;
        for (var row = 0; row < size; row++, si += stride, di += stride)
        {
            var below = halfV != 0 ? source.AsSpan(si + stride, size + halfH) : default;
            PredictRow(source.AsSpan(si, size + halfH), below, dest.AsSpan(di, size), mode);
        }
    }

    private static void PredictRow(ReadOnlySpan<byte> s, ReadOnlySpan<byte> below, Span<byte> d, int mode)
    {
        switch (mode)
        {
            case 0:
                s.CopyTo(d);
                break;
            case 1:
                for (var x = 0; x < d.Length; x++) d[x] = (byte)((s[x] + below[x] + 1) >> 1);
                break;
            case 2:
                for (var x = 0; x < d.Length; x++) d[x] = (byte)((s[x] + s[x + 1] + 1) >> 1);
                break;
            case 3:
                for (var x = 0; x < d.Length; x++) d[x] = (byte)((s[x] + s[x + 1] + below[x] + below[x + 1] + 2) >> 2);
                break;
            case 4:
                for (var x = 0; x < d.Length; x++) d[x] = (byte)((d[x] + s[x] + 1) >> 1);
                break;
            case 5:
                for (var x = 0; x < d.Length; x++) d[x] = (byte)((d[x] + ((s[x] + below[x] + 1) >> 1) + 1) >> 1);
                break;
            case 6:
                for (var x = 0; x < d.Length; x++) d[x] = (byte)((d[x] + ((s[x] + s[x + 1] + 1) >> 1) + 1) >> 1);
                break;
            default:
                for (var x = 0; x < d.Length; x++)
                    d[x] = (byte)((d[x] + ((s[x] + s[x + 1] + below[x] + below[x + 1] + 2) >> 2) + 1) >> 1);
                break;
        }
    }

    /// <summary>The edge path of <see cref="PredictPlane"/>: every sample of the source block is read from the nearest
    /// position inside the plane (internal for its tests).</summary>
    internal static void PredictPlaneAtEdge(byte[] source, byte[] dest, int stride, int planeHeight, int sx, int sy,
        int di, int size, int halfH, int halfV, bool average)
    {
        for (var row = 0; row < size; row++, di += stride)
        {
            var top = Math.Clamp(sy + row, 0, planeHeight - 1) * stride;
            var bottom = Math.Clamp(sy + row + halfV, 0, planeHeight - 1) * stride;
            for (var x = 0; x < size; x++)
            {
                var left = Math.Clamp(sx + x, 0, stride - 1);
                var right = Math.Clamp(sx + x + halfH, 0, stride - 1);
                // Equal to the four cases of whole and half sample positions.
                var value = (source[top + left] + source[top + right] + source[bottom + left] + source[bottom + right] + 2) >> 2;
                dest[di + x] = average ? (byte)((dest[di + x] + value + 1) >> 1) : (byte)value;
            }
        }
    }

    private void DecodeBlock(int block)
    {
        var s = _block;
        var n = 0;
        byte[] quantMatrix;

        if (_macroblockIntra)
        {
            // The DC coefficient, predicted from the previous block of the same plane.
            var plane = block > 3 ? block - 3 : 0;
            var predictor = _dcPredictor[plane];
            var dctSize = ReadVlc(plane == 0 ? DctSizeLuminance : DctSizeChrominance);
            if (dctSize > 0)
            {
                var differential = _buffer.Read(dctSize);
                s[0] = (differential & (1 << (dctSize - 1))) != 0
                    ? predictor + differential
                    : predictor + (-(1 << dctSize) | (differential + 1));
            }
            else
            {
                s[0] = predictor;
            }
            _dcPredictor[plane] = s[0];
            s[0] <<= 3 + 5; // dequantise and premultiply
            quantMatrix = _intraQuantMatrix;
            n = 1;
        }
        else
        {
            quantMatrix = _nonIntraQuantMatrix;
        }

        // The AC coefficients (and the DC coefficient of predicted blocks).
        while (true)
        {
            int run, level;
            var coefficient = ReadVlc(DctCoefficient);
            if (coefficient == 0x0001 && n > 0 && _buffer.ReadBit() == 0) break; // end of block
            if (coefficient == 0xFFFF)
            {
                // Escape: run and level follow as plain numbers.
                run = _buffer.Read(6);
                level = _buffer.Read(8);
                if (level == 0) level = _buffer.Read(8);
                else if (level == 128) level = _buffer.Read(8) - 256;
                else if (level > 128) level -= 256;
            }
            else
            {
                run = coefficient >> 8;
                level = coefficient & 0xFF;
                if (_buffer.ReadBit() == 1) level = -level;
            }

            n += run;
            if (n >= 64) throw new InvalidDataException("coefficient beyond the block");
            var position = ZigZag[n];
            n++;

            // Dequantise, make odd, clip.
            level <<= 1;
            if (!_macroblockIntra) level += level < 0 ? -1 : 1;
            level = (level * _quantizerScale * quantMatrix[position]) >> 4;
            if ((level & 1) == 0) level -= level > 0 ? 1 : -1;
            level = Math.Clamp(level, -2048, 2047);
            s[position] = level * PremultiplierMatrix[position];
        }

        // Put the block in place.
        byte[] dest;
        int stride, di;
        if (block < 4)
        {
            dest = _current.Y;
            stride = _mbWidth << 4;
            di = (_mbRow * stride + _mbCol) << 4;
            if ((block & 1) != 0) di += 8;
            if ((block & 2) != 0) di += stride << 3;
        }
        else
        {
            dest = block == 4 ? _current.Cb : _current.Cr;
            stride = _mbWidth << 3;
            di = (_mbRow * stride + _mbCol) << 3;
        }

        if (n == 1)
        {
            // Only the DC coefficient: the block is flat.
            var value = (s[0] + 128) >> 8;
            s[0] = 0;
            for (var row = 0; row < 8; row++, di += stride)
            {
                var d = dest.AsSpan(di, 8);
                if (_macroblockIntra) d.Fill(Clamp(value));
                else for (var x = 0; x < 8; x++) d[x] = Clamp(d[x] + value);
            }
            return;
        }

        Idct(s);
        for (var row = 0; row < 8; row++, di += stride)
        {
            var d = dest.AsSpan(di, 8);
            var source = s.AsSpan(row << 3, 8);
            if (_macroblockIntra) for (var x = 0; x < 8; x++) d[x] = Clamp(source[x]);
            else for (var x = 0; x < 8; x++) d[x] = Clamp(d[x] + source[x]);
        }
        Array.Clear(s);
    }

    private static byte Clamp(int value) => (byte)Math.Clamp(value, 0, 255);

    /// <summary>Reads one variable-length code with the table (see <see cref="MpegVideoTables"/>).</summary>
    private int ReadVlc(int[] table)
    {
        var entry = 0;
        while (true)
        {
            // Walk the tree through up to 16 bits peeked at once (every code is that short), then move the reader
            // by the bits used. Near the end of the data the bits are taken one at a time.
            var count = _buffer.Has(16) ? 16 : 1;
            var window = _buffer.Peek(count);
            for (var used = 1; used <= count; used++)
            {
                var at = (entry + ((window >> (count - used)) & 1)) << 1;
                var link = table[at];
                if (link <= 0)
                {
                    _buffer.Skip(used);
                    return table[at + 1];
                }
                entry = link;
            }
            _buffer.Skip(count);
        }
    }

    /// <summary>The inverse transform of a block of premultiplied coefficients, in place (plm_video_idct).</summary>
    private static void Idct(int[] block)
    {
        // Columns
        for (var i = 0; i < 8; i++)
        {
            var b1 = block[4 * 8 + i];
            var b3 = block[2 * 8 + i] + block[6 * 8 + i];
            var b4 = block[5 * 8 + i] - block[3 * 8 + i];
            var tmp1 = block[1 * 8 + i] + block[7 * 8 + i];
            var tmp2 = block[3 * 8 + i] + block[5 * 8 + i];
            var b6 = block[1 * 8 + i] - block[7 * 8 + i];
            var b7 = tmp1 + tmp2;
            var m0 = block[0 * 8 + i];
            var x4 = ((b6 * 473 - b4 * 196 + 128) >> 8) - b7;
            var x0 = x4 - (((tmp1 - tmp2) * 362 + 128) >> 8);
            var x1 = m0 - b1;
            var x2 = (((block[2 * 8 + i] - block[6 * 8 + i]) * 362 + 128) >> 8) - b3;
            var x3 = m0 + b1;
            var y3 = x1 + x2;
            var y4 = x3 + b3;
            var y5 = x1 - x2;
            var y6 = x3 - b3;
            var y7 = -x0 - ((b4 * 473 + b6 * 196 + 128) >> 8);
            block[0 * 8 + i] = b7 + y4;
            block[1 * 8 + i] = x4 + y3;
            block[2 * 8 + i] = y5 - x0;
            block[3 * 8 + i] = y6 - y7;
            block[4 * 8 + i] = y6 + y7;
            block[5 * 8 + i] = x0 + y5;
            block[6 * 8 + i] = y3 - x4;
            block[7 * 8 + i] = y4 - b7;
        }

        // Rows
        for (var i = 0; i < 64; i += 8)
        {
            var b1 = block[4 + i];
            var b3 = block[2 + i] + block[6 + i];
            var b4 = block[5 + i] - block[3 + i];
            var tmp1 = block[1 + i] + block[7 + i];
            var tmp2 = block[3 + i] + block[5 + i];
            var b6 = block[1 + i] - block[7 + i];
            var b7 = tmp1 + tmp2;
            var m0 = block[0 + i];
            var x4 = ((b6 * 473 - b4 * 196 + 128) >> 8) - b7;
            var x0 = x4 - (((tmp1 - tmp2) * 362 + 128) >> 8);
            var x1 = m0 - b1;
            var x2 = (((block[2 + i] - block[6 + i]) * 362 + 128) >> 8) - b3;
            var x3 = m0 + b1;
            var y3 = x1 + x2;
            var y4 = x3 + b3;
            var y5 = x1 - x2;
            var y6 = x3 - b3;
            var y7 = -x0 - ((b4 * 473 + b6 * 196 + 128) >> 8);
            block[0 + i] = (b7 + y4 + 128) >> 8;
            block[1 + i] = (x4 + y3 + 128) >> 8;
            block[2 + i] = (y5 - x0 + 128) >> 8;
            block[3 + i] = (y6 - y7 + 128) >> 8;
            block[4 + i] = (y6 + y7 + 128) >> 8;
            block[5 + i] = (x0 + y5 + 128) >> 8;
            block[6 + i] = (y3 - x4 + 128) >> 8;
            block[7 + i] = (y4 - b7 + 128) >> 8;
        }
    }
}

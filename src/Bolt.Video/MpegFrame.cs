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
/// One decoded picture (pl_mpeg's plm_frame_t): three planes of 4:2:0 YCbCr covering whole macroblocks. Only the
/// top left <see cref="Width"/> by <see cref="Height"/> pixels (and the matching chroma) are part of the picture.
/// </summary>
internal sealed class MpegFrame
{
    /// <summary>The display size in pixels.</summary>
    public readonly int Width, Height;

    /// <summary>The size of the luminance plane: the display size rounded up to whole 16x16 macroblocks. Its row
    /// length is <see cref="CodedWidth"/>; the chroma planes are half as wide and half as high.</summary>
    public readonly int CodedWidth, CodedHeight;

    /// <summary>The luminance and the two chroma planes, rows top first.</summary>
    public readonly byte[] Y, Cb, Cr;

    /// <summary>A frame of the given display size with every sample 0.</summary>
    public MpegFrame(int width, int height)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(width, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(height, 1);
        Width = width;
        Height = height;
        CodedWidth = (width + 15) & ~15;
        CodedHeight = (height + 15) & ~15;
        Y = new byte[CodedWidth * CodedHeight];
        Cb = new byte[CodedWidth * CodedHeight / 4];
        Cr = new byte[CodedWidth * CodedHeight / 4];
    }
}

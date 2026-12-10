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

using System.Runtime.CompilerServices;

namespace Bolt.Video;

/// <summary>Turns decoded frames into RGBA pixels with pl_mpeg's integer BT.601 conversion (plm_frame_to_rgba).</summary>
internal static class FrameConverter
{
    /// <summary>
    /// Writes the frame's display area to <paramref name="rgba"/>: <c>Width * Height * 4</c> bytes, rows top first,
    /// R G B A with A = 255. Every pixel takes the chroma of its 2x2 cell, also the last row and column of an odd size
    /// (which pl_mpeg leaves unwritten).
    /// </summary>
    public static void ToRgba(MpegFrame frame, Span<byte> rgba)
    {
        int width = frame.Width, height = frame.Height;
        ArgumentOutOfRangeException.ThrowIfLessThan(rgba.Length, width * height * 4, nameof(rgba));
        var lumaStride = frame.CodedWidth;
        var chromaStride = lumaStride >> 1;
        var chromaWidth = (width + 1) >> 1;
        byte[] luma = frame.Y, blue = frame.Cb, red = frame.Cr;
        for (var row = 0; row < height; row++)
        {
            var y = luma.AsSpan(row * lumaStride, width);
            var cb = blue.AsSpan((row >> 1) * chromaStride, chromaWidth);
            var cr = red.AsSpan((row >> 1) * chromaStride, chromaWidth);
            var dest = rgba.Slice(row * width * 4, width * 4);
            for (var c = 0; c < cb.Length; c++)
            {
                var redDifference = cr[c] - 128;
                var blueDifference = cb[c] - 128;
                var r = (redDifference * 104597) >> 16;
                var g = (blueDifference * 25674 + redDifference * 53278) >> 16;
                var b = (blueDifference * 132201) >> 16;
                var x = c << 1;
                Put(dest, x, y[x], r, g, b);
                if (x + 1 < y.Length) Put(dest, x + 1, y[x + 1], r, g, b);
            }
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static void Put(Span<byte> dest, int x, int luma, int r, int g, int b)
    {
        var scaled = ((luma - 16) * 76309) >> 16;
        var at = x << 2;
        dest[at] = Clamp(scaled + r);
        dest[at + 1] = Clamp(scaled - g);
        dest[at + 2] = Clamp(scaled + b);
        dest[at + 3] = 255;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static byte Clamp(int value) => (byte)Math.Clamp(value, 0, 255);
}

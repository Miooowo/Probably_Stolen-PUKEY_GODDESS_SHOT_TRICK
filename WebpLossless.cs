/*
Adapted from WebPSharp, https://github.com/Zeejfps/WebPSharp (scalar decoder 8046db4485).
Ported to .NET Standard 2.1 for SaturdayTrick. Still WebP only; bounded, in-memory decode.

MIT License

Copyright (c) 2026 Zee Vasilyev

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE.

# Third-party notices

WebPSharp is a C# implementation of WebP. Parts of its encoder and decoder follow libwebp's
methods, tables and constants, so that its output matches libwebp's. libwebp's license
follows.

## libwebp

https://chromium.googlesource.com/webm/libwebp

```
Copyright (c) 2010, Google Inc. All rights reserved.

Redistribution and use in source and binary forms, with or without
modification, are permitted provided that the following conditions are
met:

  * Redistributions of source code must retain the above copyright
    notice, this list of conditions and the following disclaimer.

  * Redistributions in binary form must reproduce the above copyright
    notice, this list of conditions and the following disclaimer in
    the documentation and/or other materials provided with the
    distribution.

  * Neither the name of Google nor the names of its contributors may
    be used to endorse or promote products derived from this software
    without specific prior written permission.

THIS SOFTWARE IS PROVIDED BY THE COPYRIGHT HOLDERS AND CONTRIBUTORS
"AS IS" AND ANY EXPRESS OR IMPLIED WARRANTIES, INCLUDING, BUT NOT
LIMITED TO, THE IMPLIED WARRANTIES OF MERCHANTABILITY AND FITNESS FOR
A PARTICULAR PURPOSE ARE DISCLAIMED. IN NO EVENT SHALL THE COPYRIGHT
HOLDER OR CONTRIBUTORS BE LIABLE FOR ANY DIRECT, INDIRECT, INCIDENTAL,
SPECIAL, EXEMPLARY, OR CONSEQUENTIAL DAMAGES (INCLUDING, BUT NOT
LIMITED TO, PROCUREMENT OF SUBSTITUTE GOODS OR SERVICES; LOSS OF USE,
DATA, OR PROFITS; OR BUSINESS INTERRUPTION) HOWEVER CAUSED AND ON ANY
THEORY OF LIABILITY, WHETHER IN CONTRACT, STRICT LIABILITY, OR TORT
(INCLUDING NEGLIGENCE OR OTHERWISE) ARISING IN ANY WAY OUT OF THE USE
OF THIS SOFTWARE, EVEN IF ADVISED OF THE POSSIBILITY OF SUCH DAMAGE.
```

Google also grants a patent license for its VP8 implementation, in libwebp's `PATENTS` file:
https://chromium.googlesource.com/webm/libwebp/+/refs/heads/main/PATENTS
*/


#nullable enable
using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using SaturdayTrick.Decoding;
using SaturdayTrick.Decoding.Api.Exceptions;
using SaturdayTrick.Decoding.Core;
using SaturdayTrick.Decoding.Core.VP8;
using SaturdayTrick.Decoding.Core.VP8L;
using SaturdayTrick.Decoding.Core.VP8L.Transforms;

namespace SaturdayTrick
{
    internal static class WebpLossless
    {
        // Input: complete WebP container. Output: RGBA8, top-left first, straight alpha.
        public static byte[] Decode(byte[] data, out int width, out int height)
        {
            if (data == null) throw new ArgumentNullException(nameof(data));
            if (data.Length < 20 || data.Length > (64 << 20))
                throw new WebPFormatException("WebP file size is outside the texture limit");
            if (BinaryPrimitives.ReadUInt32LittleEndian(data.AsSpan(4,4)) > data.Length - 8)
                throw new WebPFormatException("truncated RIFF");
            var container = WebPContainer.Parse(data, false);
            if (container.IsAnimated) throw new NotSupportedException("animated WebP is not a still texture");
            if (container.IsLossless)
            {
                var h = VP8LDecoder.ReadHeader(container.ImageChunk);
                width = h.Width; height = h.Height;
            }
            else
            {
                var h = VP8FrameHeader.Read(container.ImageChunk);
                width = h.Width; height = h.Height;
            }
            if (container.IsExtended && (width != container.CanvasWidth || height != container.CanvasHeight))
                throw new WebPFormatException("canvas and image dimensions differ");
            if (width > 8192 || height > 8192 || (long)width * height > 16777216)
                throw new WebPFormatException("WebP dimensions exceed texture limit");
            var pixels = new byte[checked(width * height * 4)];
            if (container.IsLossless)
                VP8LDecoder.DecodeRgbaInto(container.ImageChunk, pixels);
            else
                VP8Decoder.DecodeRgbaInto(container.ImageChunk, container.HasAlphaChunk, container.AlphaChunk, pixels);
            return pixels;
        }
    }
}

namespace SaturdayTrick.Decoding
{
    internal static class WebPMagic
    {
        public static readonly byte[] Bytes0 = new byte[] {0x9D, 0x01, 0x2A};
        public static readonly byte[] Bytes1 = new byte[] { 86, 80, 56, 76 };
        public static readonly byte[] Bytes2 = new byte[] { 86, 80, 56, 88 };
        public static readonly byte[] Bytes3 = new byte[] { 73, 67, 67, 80 };
        public static readonly byte[] Bytes4 = new byte[] { 65, 76, 80, 72 };
        public static readonly byte[] Bytes5 = new byte[] { 69, 88, 73, 70 };
        public static readonly byte[] Bytes6 = new byte[] { 88, 77, 80, 32 };
        public static readonly byte[] Bytes7 = new byte[] { 86, 80, 56, 32 };
        public static readonly byte[] Bytes8 = new byte[] { 82, 73, 70, 70 };
        public static readonly byte[] Bytes9 = new byte[] { 87, 69, 66, 80 };
    }

    internal static class BitOperations
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static int Log2(uint range)
        {
            int value = 0;
            if (range >= 256) { value = 8; range >>= 8; }
            if (range >= 16) { value += 4; range >>= 4; }
            if (range >= 4) { value += 2; range >>= 2; }
            return value + (int)(range >> 1);
        }
    }
}

// Core/VP8/VP8AlphaDecoder.cs
namespace SaturdayTrick.Decoding.Core.VP8
{
/// <summary>Decodes an ALPH chunk. See RFC 9649 section 2.7.1.2.</summary>
internal static class VP8AlphaDecoder
{
    private const int HeaderSize = 1;
    private const int NoCompression = 0;
    private const int LosslessCompression = 1;
    private const int MaxPreProcessing = 1;

    private const int FilterNone = 0;
    private const int FilterHorizontal = 1;
    private const int FilterVertical = 2;

    public static void Decode(ReadOnlySpan<byte> chunk, int width, int height, Span<byte> alpha)
    {
        if (chunk.Length <= HeaderSize)
            throw new WebPFormatException("ALPH chunk is too small");

        var compression = chunk[0] & 3;
        var filter = (chunk[0] >> 2) & 3;
        var preProcessing = (chunk[0] >> 4) & 3;
        var reserved = (chunk[0] >> 6) & 3;
        if (compression > LosslessCompression || preProcessing > MaxPreProcessing || reserved != 0)
            throw new WebPFormatException("invalid ALPH header");

        var payload = chunk[HeaderSize..];
        var pixelCount = width * height;
        if (compression == NoCompression)
        {
            if (payload.Length < pixelCount)
                throw new WebPFormatException("ALPH chunk is truncated");

            payload[..pixelCount].CopyTo(alpha);
        }
        else
        {
            VP8LDecoder.DecodeGreenPlane(payload, width, height, alpha);
        }

        if (filter != FilterNone)
            RemoveFilter(alpha, width, height, filter);
    }

    private static void RemoveFilter(Span<byte> alpha, int width, int height, int filter)
    {
        // Every filter predicts the first row from the left.
        var firstRow = alpha[..width];
        for (var x = 1; x < width; x++)
            firstRow[x] += firstRow[x - 1];

        for (var y = 1; y < height; y++)
        {
            var previous = alpha.Slice((y - 1) * width, width);
            var row = alpha.Slice(y * width, width);

            if (filter == FilterHorizontal)
                RemoveHorizontal(previous, row);
            else if (filter == FilterVertical)
                RemoveVertical(previous, row);
            else
                RemoveGradient(previous, row);
        }
    }

    private static void RemoveHorizontal(ReadOnlySpan<byte> previous, Span<byte> row)
    {
        var prediction = previous[0];
        for (var x = 0; x < row.Length; x++)
        {
            row[x] += prediction;
            prediction = row[x];
        }
    }

    private static void RemoveVertical(ReadOnlySpan<byte> previous, Span<byte> row)
    {
        for (var x = 0; x < row.Length; x++)
            row[x] += previous[x];
    }

    private static void RemoveGradient(ReadOnlySpan<byte> previous, Span<byte> row)
    {
        var left = previous[0];
        var topLeft = previous[0];
        for (var x = 0; x < row.Length; x++)
        {
            var top = previous[x];
            var gradient = left + top - topLeft;
            var prediction = (gradient & ~0xFF) == 0 ? gradient : gradient < 0 ? 0 : 255;
            left = (byte)(row[x] + prediction);
            topLeft = top;
            row[x] = left;
        }
    }
}
}

// Core/VP8/VP8BoolDecoder.cs
namespace SaturdayTrick.Decoding.Core.VP8
{
/// <summary>
/// The boolean entropy decoder from RFC 6386 section 7. Range holds the spec's range
/// minus one, and Value is a window that is refilled seven bytes at a time.
/// </summary>
internal ref struct VP8BoolDecoder
{
    private const int LoadBits = 56;
    private const int LoadBytes = LoadBits / 8;

    private readonly ReadOnlySpan<byte> _data;
    private VP8BoolDecoderState _state;

    public VP8BoolDecoder(ReadOnlySpan<byte> data)
        : this(data, new VP8BoolDecoderState { Range = 255 - 1, Bits = -8 })
    {
        LoadNewBytes();
    }

    /// <summary>Resumes decoding a partition from a state returned by <see cref="State"/>.</summary>
    public VP8BoolDecoder(ReadOnlySpan<byte> data, VP8BoolDecoderState state)
    {
        _data = data;
        _state = state;
    }

    public readonly VP8BoolDecoderState State => _state;

    /// <summary>True once decoding has read past the end of the data.</summary>
    public readonly bool IsEndOfData => _state.EndOfData;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public bool ReadBool(int probability)
    {
        if (_state.Bits < 0)
            LoadNewBytes();

        var range = _state.Range;
        var position = _state.Bits;
        var split = (range * (uint)probability) >> 8;
        var value = (uint)(_state.Value >> position);
        var bit = value > split;
        if (bit)
        {
            range -= split;
            _state.Value -= (ulong)(split + 1) << position;
        }
        else
        {
            range = split + 1;
        }

        var shift = 7 ^ BitOperations.Log2(range);
        range <<= shift;
        _state.Bits -= shift;
        _state.Range = range - 1;
        return bit;
    }

    /// <summary>
    /// Applies a sign bit coded at even probability to <paramref name="value"/>. This is
    /// not the same as <see cref="ReadFlag"/> when a stream breaks the decoder's invariant
    /// that the value stays within the range, as a partition starting with 0xFF does. It
    /// follows libwebp, so that such streams decode identically.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public int ReadSign(int value)
    {
        if (_state.Bits < 0)
            LoadNewBytes();

        var position = _state.Bits;
        var split = _state.Range >> 1;
        var window = (uint)(_state.Value >> position);
        var mask = (int)(split - window) >> 31;
        _state.Bits -= 1;
        _state.Range += (uint)mask;
        _state.Range |= 1;
        _state.Value -= (ulong)((split + 1) & (uint)mask) << position;
        return (value ^ mask) - mask;
    }

    /// <summary>Reads a one-bit flag coded at even probability.</summary>
    public bool ReadFlag() => ReadBool(128);

    /// <summary>Reads an unsigned value, most significant bit first.</summary>
    public int ReadLiteral(int bits)
    {
        var value = 0;
        while (bits-- > 0)
        {
            if (ReadFlag())
                value |= 1 << bits;
        }

        return value;
    }

    /// <summary>Reads a magnitude followed by a sign bit.</summary>
    public int ReadSignedLiteral(int bits)
    {
        var value = ReadLiteral(bits);
        return ReadFlag() ? -value : value;
    }

    private void LoadNewBytes()
    {
        if (_data.Length - _state.Position >= sizeof(ulong))
        {
            var bytes = BinaryPrimitives.ReadUInt64BigEndian(_data[_state.Position..]);
            _state.Position += LoadBytes;
            _state.Value = (bytes >> (64 - LoadBits)) | (_state.Value << LoadBits);
            _state.Bits += LoadBits;
        }
        else
        {
            LoadFinalByte();
        }
    }

    private void LoadFinalByte()
    {
        if (_state.Position < _data.Length)
        {
            _state.Value = _data[_state.Position++] | (_state.Value << 8);
            _state.Bits += 8;
        }
        else if (!_state.EndOfData)
        {
            // Allow reading one byte of zeros past the end, as encoders can rely on it.
            _state.Value <<= 8;
            _state.Bits += 8;
            _state.EndOfData = true;
        }
        else
        {
            _state.Bits = 0;
        }
    }
}

/// <summary>The resumable part of a <see cref="VP8BoolDecoder"/>.</summary>
internal struct VP8BoolDecoderState
{
    public int Position;
    public ulong Value;
    public uint Range;
    public int Bits;
    public bool EndOfData;
}
}

// Core/VP8/VP8ColorConverter.cs
namespace SaturdayTrick.Decoding.Core.VP8
{
/// <summary>
/// Converts decoded YUV 4:2:0 planes to RGBA, interpolating chroma the way libwebp's
/// fancy upsampler does, so that the output matches libwebp exactly.
/// </summary>
internal static class VP8ColorConverter
{
    private const int FixedPointBits = 6;
    private const int FixedPointMask = (256 << FixedPointBits) - 1;

    /// <summary>The source planes. Each offset is the position of the first visible sample.</summary>
    public readonly ref struct Planes(
        ReadOnlySpan<byte> y, ReadOnlySpan<byte> u, ReadOnlySpan<byte> v,
        int yOffset, int uvOffset, int yStride, int uvStride)
    {
        public readonly ReadOnlySpan<byte> Y = y;
        public readonly ReadOnlySpan<byte> U = u;
        public readonly ReadOnlySpan<byte> V = v;
        public readonly int YOffset = yOffset;
        public readonly int UvOffset = uvOffset;
        public readonly int YStride = yStride;
        public readonly int UvStride = uvStride;
    }

    public static void ConvertToRgba(Planes planes, int width, int height, Span<byte> rgba)
    {
        var stride = width * 4;

        // The first and last rows have no chroma row to pair with, so it is mirrored.
        ConvertRows(planes, 0, -1, 0, 0, rgba, -1, width, stride);

        var y = 1;
        for (; y + 1 < height; y += 2)
        {
            ConvertRows(planes, y, y + 1, (y - 1) / 2, (y + 1) / 2, rgba, y + 1, width, stride);
        }

        if ((height & 1) == 0)
            ConvertRows(planes, height - 1, -1, (height - 1) / 2, (height - 1) / 2, rgba, -1, width, stride);
    }

    /// <summary>
    /// Converts one luma row, or two when <paramref name="bottomRow"/> is not -1, using the
    /// chroma rows on either side of them.
    /// </summary>
    private static void ConvertRows(
        Planes planes, int topRow, int bottomRow, int topChromaRow, int chromaRow,
        Span<byte> rgba, int bottomOutputRow, int width, int stride)
    {
        var topY = planes.Y[(planes.YOffset + topRow * planes.YStride)..];
        var topU = planes.U[(planes.UvOffset + topChromaRow * planes.UvStride)..];
        var topV = planes.V[(planes.UvOffset + topChromaRow * planes.UvStride)..];
        var curU = planes.U[(planes.UvOffset + chromaRow * planes.UvStride)..];
        var curV = planes.V[(planes.UvOffset + chromaRow * planes.UvStride)..];
        var topOut = rgba[(topRow * stride)..];

        var hasBottom = bottomRow >= 0;
        var bottomY = hasBottom ? planes.Y[(planes.YOffset + bottomRow * planes.YStride)..] : default;
        var bottomOut = hasBottom ? rgba[(bottomOutputRow * stride)..] : default;

        var lastPair = (width - 1) >> 1;
        var topLeft = Load(topU[0], topV[0]);
        var left = Load(curU[0], curV[0]);

        var corner = (3 * topLeft + left + 0x00020002u) >> 2;
        WritePixel(topY[0], corner, topOut);
        if (hasBottom)
        {
            corner = (3 * left + topLeft + 0x00020002u) >> 2;
            WritePixel(bottomY[0], corner, bottomOut);
        }

        for (var x = 1; x <= lastPair; x++)
        {
            var top = Load(topU[x], topV[x]);
            var current = Load(curU[x], curV[x]);
            var average = topLeft + top + left + current + 0x00080008u;
            var diagonal12 = (average + 2 * (top + left)) >> 3;
            var diagonal03 = (average + 2 * (topLeft + current)) >> 3;

            var odd = 2 * x - 1;
            var even = 2 * x;
            WritePixel(topY[odd], (diagonal12 + topLeft) >> 1, topOut[(odd * 4)..]);
            WritePixel(topY[even], (diagonal03 + top) >> 1, topOut[(even * 4)..]);
            if (hasBottom)
            {
                WritePixel(bottomY[odd], (diagonal03 + left) >> 1, bottomOut[(odd * 4)..]);
                WritePixel(bottomY[even], (diagonal12 + current) >> 1, bottomOut[(even * 4)..]);
            }

            topLeft = top;
            left = current;
        }

        if ((width & 1) == 0)
        {
            var last = width - 1;
            corner = (3 * topLeft + left + 0x00020002u) >> 2;
            WritePixel(topY[last], corner, topOut[(last * 4)..]);
            if (hasBottom)
            {
                corner = (3 * left + topLeft + 0x00020002u) >> 2;
                WritePixel(bottomY[last], corner, bottomOut[(last * 4)..]);
            }
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static uint Load(byte u, byte v) => u | ((uint)v << 16);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static void WritePixel(byte y, uint uv, Span<byte> rgba)
    {
        var u = (int)(uv & 0xFF);
        var v = (int)(uv >> 16);
        var scaledY = MultiplyHigh(y, 19077);
        rgba[0] = Clip(scaledY + MultiplyHigh(v, 26149) - 14234);
        rgba[1] = Clip(scaledY - MultiplyHigh(u, 6419) - MultiplyHigh(v, 13320) + 8708);
        rgba[2] = Clip(scaledY + MultiplyHigh(u, 33050) - 17685);
        rgba[3] = 255;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static int MultiplyHigh(int value, int coefficient) => (value * coefficient) >> 8;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static byte Clip(int value) =>
        (value & ~FixedPointMask) == 0
            ? (byte)(value >> FixedPointBits)
            : value < 0 ? (byte)0 : (byte)255;
}
}

// Core/VP8/VP8Decoder.cs
namespace SaturdayTrick.Decoding.Core.VP8
{
/// <summary>
/// Decodes a VP8 key frame (RFC 6386) to RGBA. The frame is reconstructed into planes, then
/// filtered as a whole, because intra prediction reads the unfiltered pixels.
/// </summary>
internal sealed class VP8Decoder
{
    private static readonly byte[] bands = [0, 1, 2, 3, 6, 4, 5, 6, 6, 6, 6, 6, 6, 6, 6, 7, 0];
    private static readonly byte[] zigzag = [0, 1, 4, 8, 5, 2, 3, 6, 9, 12, 13, 10, 7, 11, 14, 15];
    private static readonly byte[][] ExtraBits = [
        [173, 148, 140],
        [176, 155, 140, 135],
        [180, 157, 141, 134, 130],
        [254, 254, 243, 230, 196, 177, 153, 140, 133, 130, 129]
    ];

    private const int NumSegments = 4;
    private const int NumRefDeltas = 4;
    private const int NumModeDeltas = 4;
    private const int NumSegmentProbabilities = 3;

    // Coefficient probabilities are stored flat, indexed by [type, band, context, node].
    private const int NumNodes = 11;
    private const int NumContexts = 3;
    private const int NumBands = 8;
    private const int ContextSize = NumNodes;
    private const int BandSize = NumContexts * ContextSize;
    private const int TypeSize = NumBands * BandSize;
    private const int NumTypes = 4;

    private const int TypeLumaAfterY2 = 0;
    private const int TypeY2 = 1;
    private const int TypeChroma = 2;
    private const int TypeLumaFull = 3;

    private const int BlockCoefficients = 16;
    private const int LumaBlocks = 16;
    private const int ChromaBlocksPerPlane = 4;
    private const int TotalBlocks = LumaBlocks + 2 * ChromaBlocksPerPlane;

    // Top-context layout for one macroblock: 4 luma, 2 U, 2 V, then Y2.
    private const int UContext = 4;
    private const int VContext = 6;
    private const int Y2Context = 8;
    private const int ContextsPerMacroblock = 9;

    private const int LeftPrediction = 129;
    private const int TopPrediction = 127;
    private const int LeftBorder = 1;
    private const int TopRightSamples = 4;

    private enum BlockCoding : byte
    {
        Empty,
        DcOnly,
        Full,
    }

    private struct QuantMatrix
    {
        public int Y1Dc, Y1Ac, Y2Dc, Y2Ac, UvDc, UvAc;
    }

    private readonly int _width;
    private readonly int _height;
    private readonly int _mbWidth;
    private readonly int _mbHeight;

    private readonly int _yStride;
    private readonly int _uvStride;
    private readonly int _yOrigin;
    private readonly int _uvOrigin;
    private readonly byte[] _y;
    private readonly byte[] _u;
    private readonly byte[] _v;

    // Segment header.
    private bool _useSegments;
    private bool _updateSegmentMap;
    private bool _absoluteSegmentValues = true;
    private readonly int[] _segmentQuantizer = new int[NumSegments];
    private readonly int[] _segmentFilterStrength = new int[NumSegments];
    private readonly byte[] _segmentProbabilities = [255, 255, 255];

    // Filter header.
    private bool _simpleFilter;
    private int _filterLevel;
    private int _sharpness;
    private bool _useFilterDeltas;
    private int _refFilterDelta;
    private int _modeFilterDelta;

    private readonly QuantMatrix[] _quant = new QuantMatrix[NumSegments];
    private readonly VP8FilterInfo[] _filterStrengths = new VP8FilterInfo[NumSegments * 2];
    private readonly byte[] _probabilities = new byte[NumTypes * TypeSize];
    private bool _useSkipProbability;
    private int _skipProbability;

    // Per-macroblock state.
    private int _segment;
    private bool _skip;
    private bool _isSubblockPredicted;
    private int _lumaMode;
    private int _chromaMode;
    private readonly byte[] _subblockModes = new byte[LumaBlocks];
    private readonly short[] _coefficients = new short[TotalBlocks * BlockCoefficients];
    private readonly BlockCoding[] _blockCoding = new BlockCoding[TotalBlocks];

    // Context from the macroblocks above and to the left.
    private readonly byte[] _topModes;
    private readonly byte[] _leftModes = new byte[4];
    private readonly byte[] _topContexts;
    private readonly byte[] _leftContexts = new byte[ContextsPerMacroblock];

    private readonly VP8FilterInfo[] _filterInfo;

    private VP8Decoder(int width, int height)
    {
        _width = width;
        _height = height;
        _mbWidth = (width + 15) >> 4;
        _mbHeight = (height + 15) >> 4;

        // Planes carry a border above and to the left of the image, and luma has spare
        // samples to the right for the subblock predictors' top-right pixels.
        _yStride = LeftBorder + _mbWidth * 16 + TopRightSamples;
        _uvStride = LeftBorder + _mbWidth * 8;
        _yOrigin = _yStride + LeftBorder;
        _uvOrigin = _uvStride + LeftBorder;
        _y = new byte[(_mbHeight * 16 + 1) * _yStride];
        _u = new byte[(_mbHeight * 8 + 1) * _uvStride];
        _v = new byte[_u.Length];

        _topModes = new byte[4 * _mbWidth];
        _topContexts = new byte[ContextsPerMacroblock * _mbWidth];
        _filterInfo = new VP8FilterInfo[_mbWidth * _mbHeight];

        FillBorders(_y, _yStride);
        FillBorders(_u, _uvStride);
        FillBorders(_v, _uvStride);
    }

    private static void FillBorders(Span<byte> plane, int stride)
    {
        plane[..stride].Fill(TopPrediction);
        for (var row = stride; row < plane.Length; row += stride)
            plane[row] = LeftPrediction;
    }

    /// <param name="chunk">The payload of the VP8 chunk.</param>
    /// <param name="hasAlphaChunk">Whether the file has an ALPH chunk.</param>
    /// <param name="alphaChunk">The payload of the ALPH chunk.</param>
    /// <param name="rgba">The destination, at least <c>Width * Height * 4</c> bytes long.</param>
    public static void DecodeRgbaInto(
        ReadOnlySpan<byte> chunk, bool hasAlphaChunk, ReadOnlySpan<byte> alphaChunk, Span<byte> rgba)
    {
        var header = VP8FrameHeader.Read(chunk);

        var expectedSize = header.Width * header.Height * 4;
        if (rgba.Length < expectedSize)
            throw new ArgumentException(
                $"Buffer too small: need {expectedSize} bytes, got {rgba.Length}", nameof(rgba));

        var decoder = new VP8Decoder(header.Width, header.Height);
        decoder.DecodeFrame(chunk[VP8FrameHeader.Size..], header.FirstPartitionSize);
        decoder.WritePixels(hasAlphaChunk, alphaChunk, rgba);
    }

    private void DecodeFrame(ReadOnlySpan<byte> data, int firstPartitionSize)
    {
        if (firstPartitionSize > data.Length)
            throw new WebPFormatException("VP8 first partition is truncated");

        var modes = new VP8BoolDecoder(data[..firstPartitionSize]);
        var tokenData = data[firstPartitionSize..];

        modes.ReadFlag(); // Color space, which is always YUV for WebP.
        modes.ReadFlag(); // Clamping type: reconstruction always clamps.
        ReadSegmentHeader(ref modes);
        ReadFilterHeader(ref modes);
        if (modes.IsEndOfData)
            throw new WebPFormatException("VP8 frame header is truncated");

        var partitionCount = 1 << modes.ReadLiteral(2);
        Span<int> partitionStarts = new int[partitionCount];
        Span<int> partitionEnds = new int[partitionCount];
        ReadPartitionLayout(tokenData, partitionStarts, partitionEnds);

        ReadQuantizers(ref modes);
        modes.ReadFlag(); // refresh_entropy_probs has no effect on a single frame.
        ReadProbabilities(ref modes);
        PrecomputeFilterStrengths();

        Span<VP8BoolDecoderState> states = new VP8BoolDecoderState[partitionCount];
        for (var i = 0; i < partitionCount; i++)
        {
            var partition = tokenData[partitionStarts[i]..partitionEnds[i]];
            states[i] = new VP8BoolDecoder(partition).State;
        }

        for (var mbY = 0; mbY < _mbHeight; mbY++)
        {
            var index = mbY & (partitionCount - 1);
            var partition = tokenData[partitionStarts[index]..partitionEnds[index]];
            var tokens = new VP8BoolDecoder(partition, states[index]);
            DecodeRow(ref modes, ref tokens, mbY);
            states[index] = tokens.State;
        }

        ApplyLoopFilter();
    }

    private void ReadSegmentHeader(ref VP8BoolDecoder reader)
    {
        _useSegments = reader.ReadFlag();
        if (!_useSegments)
            return;

        _updateSegmentMap = reader.ReadFlag();
        if (reader.ReadFlag())
        {
            _absoluteSegmentValues = reader.ReadFlag();
            for (var s = 0; s < NumSegments; s++)
                _segmentQuantizer[s] = reader.ReadFlag() ? reader.ReadSignedLiteral(7) : 0;

            for (var s = 0; s < NumSegments; s++)
                _segmentFilterStrength[s] = reader.ReadFlag() ? reader.ReadSignedLiteral(6) : 0;
        }

        if (_updateSegmentMap)
        {
            for (var s = 0; s < NumSegmentProbabilities; s++)
                _segmentProbabilities[s] = reader.ReadFlag() ? (byte)reader.ReadLiteral(8) : (byte)255;
        }
    }

    private void ReadFilterHeader(ref VP8BoolDecoder reader)
    {
        _simpleFilter = reader.ReadFlag();
        _filterLevel = reader.ReadLiteral(6);
        _sharpness = reader.ReadLiteral(3);
        _useFilterDeltas = reader.ReadFlag();
        if (!_useFilterDeltas || !reader.ReadFlag())
            return;

        // Key frames only use the first delta of each kind.
        for (var i = 0; i < NumRefDeltas; i++)
        {
            if (reader.ReadFlag())
            {
                var delta = reader.ReadSignedLiteral(6);
                if (i == 0)
                    _refFilterDelta = delta;
            }
        }

        for (var i = 0; i < NumModeDeltas; i++)
        {
            if (reader.ReadFlag())
            {
                var delta = reader.ReadSignedLiteral(6);
                if (i == 0)
                    _modeFilterDelta = delta;
            }
        }
    }

    private static void ReadPartitionLayout(
        ReadOnlySpan<byte> data, Span<int> starts, Span<int> ends)
    {
        var lastPartition = starts.Length - 1;
        var sizesLength = lastPartition * 3;
        if (data.Length < sizesLength)
            throw new WebPFormatException("VP8 partition sizes are truncated");

        var start = sizesLength;
        for (var i = 0; i < lastPartition; i++)
        {
            var sizeOffset = i * 3;
            var size = data[sizeOffset] | (data[sizeOffset + 1] << 8) | (data[sizeOffset + 2] << 16);
            size = Math.Min(size, data.Length - start);
            starts[i] = start;
            ends[i] = start + size;
            start += size;
        }

        if (start >= data.Length)
            throw new WebPFormatException("VP8 partitions are truncated");

        starts[lastPartition] = start;
        ends[lastPartition] = data.Length;
    }

    private void ReadQuantizers(ref VP8BoolDecoder reader)
    {
        var baseIndex = reader.ReadLiteral(7);
        var y1DcDelta = ReadOptionalDelta(ref reader);
        var y2DcDelta = ReadOptionalDelta(ref reader);
        var y2AcDelta = ReadOptionalDelta(ref reader);
        var uvDcDelta = ReadOptionalDelta(ref reader);
        var uvAcDelta = ReadOptionalDelta(ref reader);

        for (var s = 0; s < NumSegments; s++)
        {
            var q = baseIndex;
            if (_useSegments)
            {
                q = _segmentQuantizer[s];
                if (!_absoluteSegmentValues)
                    q += baseIndex;
            }

            ref var matrix = ref _quant[s];
            matrix.Y1Dc = VP8Tables.DcQuantizer[Math.Clamp(q + y1DcDelta, 0, 127)];
            matrix.Y1Ac = VP8Tables.AcQuantizer[Math.Clamp(q, 0, 127)];
            matrix.Y2Dc = VP8Tables.DcQuantizer[Math.Clamp(q + y2DcDelta, 0, 127)] * 2;
            matrix.Y2Ac = Math.Max(
                (VP8Tables.AcQuantizer[Math.Clamp(q + y2AcDelta, 0, 127)] * 101581) >> 16, 8);
            matrix.UvDc = VP8Tables.DcQuantizer[Math.Clamp(q + uvDcDelta, 0, 117)];
            matrix.UvAc = VP8Tables.AcQuantizer[Math.Clamp(q + uvAcDelta, 0, 127)];
        }
    }

    private static int ReadOptionalDelta(ref VP8BoolDecoder reader)
    {
        return reader.ReadFlag() ? reader.ReadSignedLiteral(4) : 0;
    }

    private void ReadProbabilities(ref VP8BoolDecoder reader)
    {
        var defaults = VP8Tables.DefaultCoefficientProbabilities;
        var updates = VP8Tables.CoefficientUpdateProbabilities;
        for (var i = 0; i < _probabilities.Length; i++)
            _probabilities[i] = reader.ReadBool(updates[i]) ? (byte)reader.ReadLiteral(8) : defaults[i];

        _useSkipProbability = reader.ReadFlag();
        if (_useSkipProbability)
            _skipProbability = reader.ReadLiteral(8);
    }

    private void PrecomputeFilterStrengths()
    {
        if (_filterLevel == 0)
            return;

        for (var s = 0; s < NumSegments; s++)
        {
            var baseLevel = _filterLevel;
            if (_useSegments)
            {
                baseLevel = _segmentFilterStrength[s];
                if (!_absoluteSegmentValues)
                    baseLevel += _filterLevel;
            }

            for (var subblock = 0; subblock < 2; subblock++)
            {
                var level = baseLevel;
                if (_useFilterDeltas)
                {
                    level += _refFilterDelta;
                    if (subblock != 0)
                        level += _modeFilterDelta;
                }

                level = Math.Clamp(level, 0, 63);

                ref var info = ref _filterStrengths[s * 2 + subblock];
                info.FilterInnerEdges = subblock != 0;
                if (level == 0)
                {
                    info.Limit = 0;
                    continue;
                }

                var inner = level;
                if (_sharpness > 0)
                {
                    inner >>= _sharpness > 4 ? 2 : 1;
                    inner = Math.Min(inner, 9 - _sharpness);
                }

                inner = Math.Max(inner, 1);
                info.InnerLevel = (byte)inner;
                info.Limit = (byte)(2 * level + inner);
                info.HighEdgeVarianceThreshold = (byte)(level >= 40 ? 2 : level >= 15 ? 1 : 0);
            }
        }
    }

    private void DecodeRow(ref VP8BoolDecoder modes, ref VP8BoolDecoder tokens, int mbY)
    {
        Array.Clear(_leftContexts, 0, _leftContexts.Length);
        Array.Clear(_leftModes, 0, _leftModes.Length);

        for (var mbX = 0; mbX < _mbWidth; mbX++)
        {
            ReadMacroblockHeader(ref modes, mbX);

            var isEmpty = true;
            if (_skip)
                ClearContexts(mbX);
            else
                isEmpty = ReadResiduals(ref tokens, mbX);

            if (_filterLevel != 0)
            {
                ref var info = ref _filterInfo[mbY * _mbWidth + mbX];
                info = _filterStrengths[_segment * 2 + (_isSubblockPredicted ? 1 : 0)];
                info.FilterInnerEdges |= !isEmpty;
            }

            Reconstruct(mbX, mbY);
        }

        if (modes.IsEndOfData || tokens.IsEndOfData)
            throw new WebPFormatException("VP8 data is truncated");
    }

    private void ReadMacroblockHeader(ref VP8BoolDecoder reader, int mbX)
    {
        _segment = 0;
        if (_updateSegmentMap)
        {
            _segment = !reader.ReadBool(_segmentProbabilities[0])
                ? reader.ReadBool(_segmentProbabilities[1]) ? 1 : 0
                : reader.ReadBool(_segmentProbabilities[2]) ? 3 : 2;
        }

        _skip = _useSkipProbability && reader.ReadBool(_skipProbability);

        var topModes = _topModes.AsSpan(mbX * 4, 4);
        _isSubblockPredicted = !reader.ReadBool(145);
        if (_isSubblockPredicted)
        {
            ReadSubblockModes(ref reader, topModes);
        }
        else
        {
            _lumaMode = reader.ReadBool(156)
                ? reader.ReadBool(128) ? VP8Prediction.TrueMotion : VP8Prediction.Horizontal
                : reader.ReadBool(163) ? VP8Prediction.Vertical : VP8Prediction.DC;
            topModes.Fill((byte)_lumaMode);
            _leftModes.AsSpan().Fill((byte)_lumaMode);
        }

        _chromaMode = !reader.ReadBool(142) ? VP8Prediction.DC
            : !reader.ReadBool(114) ? VP8Prediction.Vertical
            : reader.ReadBool(183) ? VP8Prediction.TrueMotion : VP8Prediction.Horizontal;
    }

    private void ReadSubblockModes(ref VP8BoolDecoder reader, Span<byte> topModes)
    {
        var table = VP8Tables.KeyFrameSubblockModeProbabilities;

        for (var y = 0; y < 4; y++)
        {
            int mode = _leftModes[y];
            for (var x = 0; x < 4; x++)
            {
                mode = ReadSubblockMode(ref reader, table.Slice((topModes[x] * 10 + mode) * 9, 9));
                topModes[x] = (byte)mode;
                _subblockModes[y * 4 + x] = (byte)mode;
            }

            _leftModes[y] = (byte)mode;
        }
    }

    private static int ReadSubblockMode(ref VP8BoolDecoder reader, ReadOnlySpan<byte> p)
    {
        if (!reader.ReadBool(p[0]))
            return VP8Prediction.DC;
        if (!reader.ReadBool(p[1]))
            return VP8Prediction.TrueMotion;
        if (!reader.ReadBool(p[2]))
            return VP8Prediction.Vertical;

        if (!reader.ReadBool(p[3]))
        {
            if (!reader.ReadBool(p[4]))
                return VP8Prediction.Horizontal;

            return reader.ReadBool(p[5]) ? VP8Prediction.VerticalRight : VP8Prediction.RightDown;
        }

        if (!reader.ReadBool(p[6]))
            return VP8Prediction.LeftDown;
        if (!reader.ReadBool(p[7]))
            return VP8Prediction.VerticalLeft;

        return reader.ReadBool(p[8]) ? VP8Prediction.HorizontalUp : VP8Prediction.HorizontalDown;
    }

    /// <summary>Resets the "has coefficients" context for a macroblock with none.</summary>
    private void ClearContexts(int mbX)
    {
        // Macroblocks without a Y2 block leave its context alone.
        var count = _isSubblockPredicted ? Y2Context : ContextsPerMacroblock;
        _topContexts.AsSpan(mbX * ContextsPerMacroblock, count).Clear();
        _leftContexts.AsSpan(0, count).Clear();
        Array.Clear(_blockCoding, 0, _blockCoding.Length);
    }

    /// <summary>Reads the coefficients of a macroblock. Returns true if all are zero.</summary>
    private bool ReadResiduals(ref VP8BoolDecoder reader, int mbX)
    {
        var top = _topContexts.AsSpan(mbX * ContextsPerMacroblock, ContextsPerMacroblock);
        Span<byte> left = _leftContexts;
        Span<short> coefficients = _coefficients;
        coefficients.Clear();

        ref readonly var quant = ref _quant[_segment];
        var firstCoefficient = 0;
        var lumaType = TypeLumaFull;

        if (!_isSubblockPredicted)
        {
            Span<short> y2 = new short[BlockCoefficients];
            y2.Clear();
            var context = top[Y2Context] + left[Y2Context];
            var count = ReadBlock(
                ref reader, TypeY2, context, quant.Y2Dc, quant.Y2Ac, 0, y2);
            top[Y2Context] = left[Y2Context] = count > 0 ? (byte)1 : (byte)0;

            if (count > 1)
            {
                VP8Transforms.InverseWalshHadamard(y2, coefficients);
            }
            else
            {
                var dc = (short)((y2[0] + 3) >> 3);
                for (var i = 0; i < LumaBlocks; i++)
                    coefficients[i * BlockCoefficients] = dc;
            }

            firstCoefficient = 1;
            lumaType = TypeLumaAfterY2;
        }

        var isEmpty = true;
        for (var y = 0; y < 4; y++)
        {
            int l = left[y];
            for (var x = 0; x < 4; x++)
            {
                var block = y * 4 + x;
                var output = coefficients.Slice(block * BlockCoefficients, BlockCoefficients);
                var count = ReadBlock(
                    ref reader, lumaType, l + top[x], quant.Y1Dc, quant.Y1Ac, firstCoefficient, output);
                l = count > firstCoefficient ? 1 : 0;
                top[x] = (byte)l;
                isEmpty &= SetBlockCoding(block, count, output[0]);
            }

            left[y] = (byte)l;
        }

        isEmpty &= ReadChromaPlane(ref reader, UContext, LumaBlocks, quant, top, left, coefficients);
        isEmpty &= ReadChromaPlane(
            ref reader, VContext, LumaBlocks + ChromaBlocksPerPlane, quant, top, left, coefficients);
        return isEmpty;
    }

    private bool ReadChromaPlane(
        ref VP8BoolDecoder reader, int contextOffset, int firstBlock, QuantMatrix quant,
        Span<byte> top, Span<byte> left, Span<short> coefficients)
    {
        var isEmpty = true;
        for (var y = 0; y < 2; y++)
        {
            int l = left[contextOffset + y];
            for (var x = 0; x < 2; x++)
            {
                var block = firstBlock + y * 2 + x;
                var output = coefficients.Slice(block * BlockCoefficients, BlockCoefficients);
                var context = l + top[contextOffset + x];
                var count = ReadBlock(
                    ref reader, TypeChroma, context, quant.UvDc, quant.UvAc, 0, output);
                l = count > 0 ? 1 : 0;
                top[contextOffset + x] = (byte)l;
                isEmpty &= SetBlockCoding(block, count, output[0]);
            }

            left[contextOffset + y] = (byte)l;
        }

        return isEmpty;
    }

    /// <summary>Records how to invert a block. Returns true if it has nothing to invert.</summary>
    private bool SetBlockCoding(int block, int count, short dc)
    {
        var coding = count > 1 ? BlockCoding.Full : dc != 0 ? BlockCoding.DcOnly : BlockCoding.Empty;
        _blockCoding[block] = coding;
        return coding == BlockCoding.Empty;
    }

    private static int ProbabilityOffset(int band, int context) =>
        band * BandSize + context * ContextSize;

    /// <summary>
    /// Reads one block's coefficients, as described in RFC 6386 section 13. Returns the
    /// position after the last coefficient read.
    /// </summary>
    private int ReadBlock(
        ref VP8BoolDecoder reader, int type, int context, int dcQuant, int acQuant,
        int position, scoped Span<short> output)
    {
        ReadOnlySpan<byte> probabilities = _probabilities.AsSpan(type * TypeSize, TypeSize);

        var p = ProbabilityOffset(bands[position], context);
        for (; position < 16; position++)
        {
            if (!reader.ReadBool(probabilities[p]))
                return position; // End of block.

            while (!reader.ReadBool(probabilities[p + 1]))
            {
                position++;
                p = ProbabilityOffset(bands[position], 0);
                if (position == 16)
                    return 16;
            }

            var nextBand = bands[position + 1];
            int value;
            if (!reader.ReadBool(probabilities[p + 2]))
            {
                value = 1;
                p = ProbabilityOffset(nextBand, 1);
            }
            else
            {
                value = ReadLargeValue(ref reader, probabilities.Slice(p, NumNodes));
                p = ProbabilityOffset(nextBand, 2);
            }

            output[zigzag[position]] = (short)(reader.ReadSign(value) * (position > 0 ? acQuant : dcQuant));
        }

        return 16;
    }

    private static int ReadLargeValue(ref VP8BoolDecoder reader, ReadOnlySpan<byte> p)
    {
        if (!reader.ReadBool(p[3]))
        {
            if (!reader.ReadBool(p[4]))
                return 2;

            return 3 + (reader.ReadBool(p[5]) ? 1 : 0);
        }

        if (!reader.ReadBool(p[6]))
        {
            if (!reader.ReadBool(p[7]))
                return 5 + (reader.ReadBool(159) ? 1 : 0);

            var high = reader.ReadBool(165) ? 2 : 0;
            return 7 + high + (reader.ReadBool(145) ? 1 : 0);
        }

        var bit1 = reader.ReadBool(p[8]) ? 1 : 0;
        var bit0 = reader.ReadBool(p[9 + bit1]) ? 1 : 0;
        var category = 2 * bit1 + bit0;
        var extraBits = ExtraBits[category];

        var value = 0;
        foreach (var probability in extraBits)
            value += value + (reader.ReadBool(probability) ? 1 : 0);

        return value + 3 + (8 << category);
    }

    private void Reconstruct(int mbX, int mbY)
    {
        var yOffset = _yOrigin + mbY * 16 * _yStride + mbX * 16;
        var uvOffset = _uvOrigin + mbY * 8 * _uvStride + mbX * 8;
        var hasTop = mbY > 0;
        var hasLeft = mbX > 0;
        Span<byte> luma = _y;

        if (_isSubblockPredicted)
        {
            PrepareTopRight(mbX, mbY, yOffset);
            for (var block = 0; block < LumaBlocks; block++)
            {
                var offset = yOffset + (block >> 2) * 4 * _yStride + (block & 3) * 4;
                VP8Prediction.PredictSubblock(luma, offset, _yStride, _subblockModes[block]);
                InvertBlock(block, luma, offset, _yStride);
            }
        }
        else
        {
            VP8Prediction.PredictBlock(luma, yOffset, _yStride, 16, _lumaMode, hasTop, hasLeft);
            for (var block = 0; block < LumaBlocks; block++)
            {
                var offset = yOffset + (block >> 2) * 4 * _yStride + (block & 3) * 4;
                InvertBlock(block, luma, offset, _yStride);
            }
        }

        ReconstructChroma(_u, LumaBlocks, uvOffset, hasTop, hasLeft);
        ReconstructChroma(_v, LumaBlocks + ChromaBlocksPerPlane, uvOffset, hasTop, hasLeft);
    }

    /// <summary>
    /// Every subblock on a macroblock's right edge uses the samples above and to the right
    /// of the macroblock as its top-right pixels. Those rows belong to the next macroblock,
    /// which overwrites them when it is decoded.
    /// </summary>
    private void PrepareTopRight(int mbX, int mbY, int yOffset)
    {
        Span<byte> luma = _y;
        var topRight = yOffset - _yStride + 16;

        // Past the right edge there is nothing above, so the last sample is repeated.
        if (mbY > 0 && mbX == _mbWidth - 1)
            luma.Slice(topRight, TopRightSamples).Fill(luma[topRight - 1]);

        var samples = luma.Slice(topRight, TopRightSamples);
        for (var row = 4; row <= 12; row += 4)
            samples.CopyTo(luma[(topRight + row * _yStride)..]);
    }

    private void ReconstructChroma(Span<byte> plane, int firstBlock, int offset, bool hasTop, bool hasLeft)
    {
        VP8Prediction.PredictBlock(plane, offset, _uvStride, 8, _chromaMode, hasTop, hasLeft);
        for (var i = 0; i < ChromaBlocksPerPlane; i++)
        {
            var blockOffset = offset + (i >> 1) * 4 * _uvStride + (i & 1) * 4;
            InvertBlock(firstBlock + i, plane, blockOffset, _uvStride);
        }
    }

    private void InvertBlock(int block, Span<byte> plane, int offset, int stride)
    {
        var coding = _blockCoding[block];
        if (coding == BlockCoding.Empty)
            return;

        var coefficients = _coefficients.AsSpan(block * BlockCoefficients, BlockCoefficients);
        if (coding == BlockCoding.Full)
            VP8Transforms.InverseDct(coefficients, plane, offset, stride);
        else
            VP8Transforms.InverseDctDcOnly(coefficients[0], plane, offset, stride);
    }

    private void ApplyLoopFilter()
    {
        if (_filterLevel == 0)
            return;

        for (var mbY = 0; mbY < _mbHeight; mbY++)
        {
            for (var mbX = 0; mbX < _mbWidth; mbX++)
            {
                ref readonly var info = ref _filterInfo[mbY * _mbWidth + mbX];
                if (info.Limit == 0)
                    continue;

                var yOffset = _yOrigin + mbY * 16 * _yStride + mbX * 16;
                if (_simpleFilter)
                {
                    VP8LoopFilter.FilterSimple(_y, yOffset, _yStride, info, mbX > 0, mbY > 0);
                }
                else
                {
                    var uvOffset = _uvOrigin + mbY * 8 * _uvStride + mbX * 8;
                    VP8LoopFilter.FilterNormal(
                        _y, _u, _v, yOffset, uvOffset, _yStride, _uvStride, info, mbX > 0, mbY > 0);
                }
            }
        }
    }

    private void WritePixels(bool hasAlphaChunk, ReadOnlySpan<byte> alphaChunk, Span<byte> rgba)
    {
        var planes = new VP8ColorConverter.Planes(
            _y, _u, _v, _yOrigin, _uvOrigin, _yStride, _uvStride);
        VP8ColorConverter.ConvertToRgba(planes, _width, _height, rgba);

        if (!hasAlphaChunk)
            return;

        var pixelCount = _width * _height;
        var alpha = new byte[pixelCount];
        VP8AlphaDecoder.Decode(alphaChunk, _width, _height, alpha);
        for (var i = 0; i < pixelCount; i++)
            rgba[i * 4 + 3] = alpha[i];
    }
}
}

// Core/VP8/VP8FrameHeader.cs
namespace SaturdayTrick.Decoding.Core.VP8
{
/// <summary>
/// The uncompressed data at the start of a VP8 key frame. See RFC 6386 section 9.1.
/// </summary>
internal readonly struct VP8FrameHeader
{
    public readonly int Width;
    public readonly int Height;
    public readonly int FirstPartitionSize;
    public VP8FrameHeader(int Width, int Height, int FirstPartitionSize) { this.Width = Width; this.Height = Height; this.FirstPartitionSize = FirstPartitionSize; }

    public const int Size = 10;

    private const int DimensionMask = 0x3FFF; // The top two bits hold a scaling hint.
    private const int MaxProfile = 3;

    public static VP8FrameHeader Read(ReadOnlySpan<byte> chunkData)
    {
        if (chunkData.Length < Size)
            throw new WebPFormatException("VP8 frame header is truncated");

        var tag = chunkData[0] | (chunkData[1] << 8) | (chunkData[2] << 16);
        if ((tag & 1) != 0)
            throw new WebPFormatException("VP8 frame is not a key frame");

        if (((tag >> 1) & 7) > MaxProfile)
            throw new WebPFormatException("invalid VP8 profile");

        if (((tag >> 4) & 1) == 0)
            throw new WebPFormatException("VP8 frame is not displayable");

        if (!chunkData.Slice(3, 3).SequenceEqual(WebPMagic.Bytes0))
            throw new WebPFormatException("invalid VP8 start code");

        var width = BinaryPrimitives.ReadUInt16LittleEndian(chunkData[6..]) & DimensionMask;
        var height = BinaryPrimitives.ReadUInt16LittleEndian(chunkData[8..]) & DimensionMask;
        if (width == 0 || height == 0)
            throw new WebPFormatException("VP8 frame has zero size");

        return new VP8FrameHeader(width, height, tag >> 5);
    }
}
}

// Core/VP8/VP8LoopFilter.cs
namespace SaturdayTrick.Decoding.Core.VP8
{
/// <summary>Filter settings for one macroblock.</summary>
internal struct VP8FilterInfo
{
    public byte Limit;
    public byte InnerLevel;
    public byte HighEdgeVarianceThreshold;
    public bool FilterInnerEdges;
}

/// <summary>The in-loop deblocking filters from RFC 6386 section 15.</summary>
internal static class VP8LoopFilter
{
    private const int MacroblockEdgeBoost = 4;

    /// <summary>Filters the luma edges of one macroblock with the simple filter.</summary>
    public static void FilterSimple(
        Span<byte> y, int offset, int stride, VP8FilterInfo info, bool hasLeft, bool hasTop)
    {
        var limit = info.Limit;
        if (hasLeft)
            SimpleEdge(y, offset, stride, 1, 16, limit + MacroblockEdgeBoost);

        if (info.FilterInnerEdges)
        {
            for (var edge = 4; edge < 16; edge += 4)
                SimpleEdge(y, offset + edge, stride, 1, 16, limit);
        }

        if (hasTop)
            SimpleEdge(y, offset, 1, stride, 16, limit + MacroblockEdgeBoost);

        if (info.FilterInnerEdges)
        {
            for (var edge = 4; edge < 16; edge += 4)
                SimpleEdge(y, offset + edge * stride, 1, stride, 16, limit);
        }
    }

    /// <summary>Filters all edges of one macroblock with the normal filter.</summary>
    public static void FilterNormal(
        Span<byte> y, Span<byte> u, Span<byte> v,
        int yOffset, int uvOffset, int yStride, int uvStride,
        VP8FilterInfo info, bool hasLeft, bool hasTop)
    {
        int limit = info.Limit;
        int inner = info.InnerLevel;
        int hev = info.HighEdgeVarianceThreshold;

        if (hasLeft)
        {
            var edgeLimit = limit + MacroblockEdgeBoost;
            MacroblockEdge(y, yOffset, yStride, 1, 16, edgeLimit, inner, hev);
            MacroblockEdge(u, uvOffset, uvStride, 1, 8, edgeLimit, inner, hev);
            MacroblockEdge(v, uvOffset, uvStride, 1, 8, edgeLimit, inner, hev);
        }

        if (info.FilterInnerEdges)
        {
            for (var edge = 4; edge < 16; edge += 4)
                SubblockEdge(y, yOffset + edge, yStride, 1, 16, limit, inner, hev);

            SubblockEdge(u, uvOffset + 4, uvStride, 1, 8, limit, inner, hev);
            SubblockEdge(v, uvOffset + 4, uvStride, 1, 8, limit, inner, hev);
        }

        if (hasTop)
        {
            var edgeLimit = limit + MacroblockEdgeBoost;
            MacroblockEdge(y, yOffset, 1, yStride, 16, edgeLimit, inner, hev);
            MacroblockEdge(u, uvOffset, 1, uvStride, 8, edgeLimit, inner, hev);
            MacroblockEdge(v, uvOffset, 1, uvStride, 8, edgeLimit, inner, hev);
        }

        if (info.FilterInnerEdges)
        {
            for (var edge = 4; edge < 16; edge += 4)
                SubblockEdge(y, yOffset + edge * yStride, 1, yStride, 16, limit, inner, hev);

            SubblockEdge(u, uvOffset + 4 * uvStride, 1, uvStride, 8, limit, inner, hev);
            SubblockEdge(v, uvOffset + 4 * uvStride, 1, uvStride, 8, limit, inner, hev);
        }
    }

    // In the edge methods, 'along' steps between pixels on the edge and 'across' steps
    // over it. The first pixel past the edge is at offset, so p0 is at offset - across.

    private static void SimpleEdge(
        Span<byte> plane, int offset, int along, int across, int length, int limit)
    {
        var threshold = 2 * limit + 1;
        for (var i = 0; i < length; i++)
        {
            var q = offset + i * along;
            if (NeedsFilter(plane, q, across, threshold))
                FilterTwoPixels(plane, q, across);
        }
    }

    private static void MacroblockEdge(
        Span<byte> plane, int offset, int along, int across, int length,
        int limit, int innerLimit, int hevThreshold)
    {
        var threshold = 2 * limit + 1;
        for (var i = 0; i < length; i++)
        {
            var q = offset + i * along;
            if (!NeedsFilterNormal(plane, q, across, threshold, innerLimit))
                continue;

            if (HasHighEdgeVariance(plane, q, across, hevThreshold))
                FilterTwoPixels(plane, q, across);
            else
                FilterSixPixels(plane, q, across);
        }
    }

    private static void SubblockEdge(
        Span<byte> plane, int offset, int along, int across, int length,
        int limit, int innerLimit, int hevThreshold)
    {
        var threshold = 2 * limit + 1;
        for (var i = 0; i < length; i++)
        {
            var q = offset + i * along;
            if (!NeedsFilterNormal(plane, q, across, threshold, innerLimit))
                continue;

            if (HasHighEdgeVariance(plane, q, across, hevThreshold))
                FilterTwoPixels(plane, q, across);
            else
                FilterFourPixels(plane, q, across);
        }
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static bool NeedsFilter(ReadOnlySpan<byte> p, int q, int step, int threshold)
    {
        int p1 = p[q - 2 * step], p0 = p[q - step], q0 = p[q], q1 = p[q + step];
        return 4 * Math.Abs(p0 - q0) + Math.Abs(p1 - q1) <= threshold;
    }

    private static bool NeedsFilterNormal(
        ReadOnlySpan<byte> p, int q, int step, int threshold, int innerLimit)
    {
        int p3 = p[q - 4 * step], p2 = p[q - 3 * step], p1 = p[q - 2 * step], p0 = p[q - step];
        int q0 = p[q], q1 = p[q + step], q2 = p[q + 2 * step], q3 = p[q + 3 * step];

        return 4 * Math.Abs(p0 - q0) + Math.Abs(p1 - q1) <= threshold
               && Math.Abs(p3 - p2) <= innerLimit && Math.Abs(p2 - p1) <= innerLimit
               && Math.Abs(p1 - p0) <= innerLimit && Math.Abs(q3 - q2) <= innerLimit
               && Math.Abs(q2 - q1) <= innerLimit && Math.Abs(q1 - q0) <= innerLimit;
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static bool HasHighEdgeVariance(ReadOnlySpan<byte> p, int q, int step, int threshold)
    {
        int p1 = p[q - 2 * step], p0 = p[q - step], q0 = p[q], q1 = p[q + step];
        return Math.Abs(p1 - p0) > threshold || Math.Abs(q1 - q0) > threshold;
    }

    private static void FilterTwoPixels(Span<byte> p, int q, int step)
    {
        int p1 = p[q - 2 * step], p0 = p[q - step], q0 = p[q], q1 = p[q + step];
        var a = 3 * (q0 - p0) + ClampSigned8(p1 - q1);
        var a1 = ClampFilter((a + 4) >> 3);
        var a2 = ClampFilter((a + 3) >> 3);
        p[q - step] = ClampPixel(p0 + a2);
        p[q] = ClampPixel(q0 - a1);
    }

    private static void FilterFourPixels(Span<byte> p, int q, int step)
    {
        int p1 = p[q - 2 * step], p0 = p[q - step], q0 = p[q], q1 = p[q + step];
        var a = 3 * (q0 - p0);
        var a1 = ClampFilter((a + 4) >> 3);
        var a2 = ClampFilter((a + 3) >> 3);
        var a3 = (a1 + 1) >> 1;
        p[q - 2 * step] = ClampPixel(p1 + a3);
        p[q - step] = ClampPixel(p0 + a2);
        p[q] = ClampPixel(q0 - a1);
        p[q + step] = ClampPixel(q1 - a3);
    }

    private static void FilterSixPixels(Span<byte> p, int q, int step)
    {
        int p2 = p[q - 3 * step], p1 = p[q - 2 * step], p0 = p[q - step];
        int q0 = p[q], q1 = p[q + step], q2 = p[q + 2 * step];
        var a = ClampSigned8(3 * (q0 - p0) + ClampSigned8(p1 - q1));
        var a1 = (27 * a + 63) >> 7;
        var a2 = (18 * a + 63) >> 7;
        var a3 = (9 * a + 63) >> 7;
        p[q - 3 * step] = ClampPixel(p2 + a3);
        p[q - 2 * step] = ClampPixel(p1 + a2);
        p[q - step] = ClampPixel(p0 + a1);
        p[q] = ClampPixel(q0 - a1);
        p[q + step] = ClampPixel(q1 - a2);
        p[q + 2 * step] = ClampPixel(q2 - a3);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static int ClampSigned8(int value) => value < -128 ? -128 : value > 127 ? 127 : value;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static int ClampFilter(int value) => value < -16 ? -16 : value > 15 ? 15 : value;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static byte ClampPixel(int value) =>
        (value & ~0xFF) == 0 ? (byte)value : value < 0 ? (byte)0 : (byte)255;
}
}

// Core/VP8/VP8Prediction.cs
namespace SaturdayTrick.Decoding.Core.VP8
{
/// <summary>
/// Intra prediction from RFC 6386 section 12. Each method predicts the block at
/// <c>offset</c> from the pixels above and to the left of it in the same plane.
/// </summary>
internal static class VP8Prediction
{
    // Modes shared by whole-block and subblock prediction, in bitstream tree order.
    public const int DC = 0;
    public const int TrueMotion = 1;
    public const int Vertical = 2;
    public const int Horizontal = 3;

    // Modes used only by subblocks.
    public const int RightDown = 4;
    public const int VerticalRight = 5;
    public const int LeftDown = 6;
    public const int VerticalLeft = 7;
    public const int HorizontalDown = 8;
    public const int HorizontalUp = 9;

    /// <summary>Predicts a 16x16 luma or 8x8 chroma block.</summary>
    public static void PredictBlock(
        Span<byte> plane, int offset, int stride, int size, int mode, bool hasTop, bool hasLeft)
    {
        switch (mode)
        {
            case DC:
                PredictDc(plane, offset, stride, size, hasTop, hasLeft);
                break;
            case TrueMotion:
                PredictTrueMotion(plane, offset, stride, size);
                break;
            case Vertical:
            {
                var top = plane.Slice(offset - stride, size);
                for (var y = 0; y < size; y++)
                    top.CopyTo(plane[(offset + y * stride)..]);
                break;
            }
            default:
                for (var y = 0; y < size; y++)
                {
                    var row = offset + y * stride;
                    plane.Slice(row, size).Fill(plane[row - 1]);
                }

                break;
        }
    }

    private static void PredictDc(
        Span<byte> plane, int offset, int stride, int size, bool hasTop, bool hasLeft)
    {
        var sum = 0;
        var shift = size == 16 ? 4 : 3;
        if (hasTop)
        {
            for (var i = 0; i < size; i++)
                sum += plane[offset - stride + i];
        }

        if (hasLeft)
        {
            for (var i = 0; i < size; i++)
                sum += plane[offset + i * stride - 1];
        }

        byte dc;
        if (hasTop && hasLeft)
            dc = (byte)((sum + size) >> (shift + 1));
        else if (hasTop || hasLeft)
            dc = (byte)((sum + (size >> 1)) >> shift);
        else
            dc = 0x80;

        Fill(plane, offset, stride, size, dc);
    }

    private static void Fill(Span<byte> plane, int offset, int stride, int size, byte value)
    {
        for (var y = 0; y < size; y++)
            plane.Slice(offset + y * stride, size).Fill(value);
    }

    private static void PredictTrueMotion(Span<byte> plane, int offset, int stride, int size)
    {
        var top = offset - stride;
        var topLeft = plane[top - 1];
        for (var y = 0; y < size; y++)
        {
            var row = offset + y * stride;
            var delta = plane[row - 1] - topLeft;
            for (var x = 0; x < size; x++)
                plane[row + x] = Clip(plane[top + x] + delta);
        }
    }

    /// <summary>Predicts a 4x4 luma subblock.</summary>
    public static void PredictSubblock(Span<byte> p, int o, int s, int mode)
    {
        switch (mode)
        {
            case DC:
                SubblockDc(p, o, s);
                break;
            case TrueMotion:
                PredictTrueMotion(p, o, s, 4);
                break;
            case Vertical:
                SubblockVertical(p, o, s);
                break;
            case Horizontal:
                SubblockHorizontal(p, o, s);
                break;
            case RightDown:
                SubblockRightDown(p, o, s);
                break;
            case VerticalRight:
                SubblockVerticalRight(p, o, s);
                break;
            case LeftDown:
                SubblockLeftDown(p, o, s);
                break;
            case VerticalLeft:
                SubblockVerticalLeft(p, o, s);
                break;
            case HorizontalDown:
                SubblockHorizontalDown(p, o, s);
                break;
            default:
                SubblockHorizontalUp(p, o, s);
                break;
        }
    }

    private static void SubblockDc(Span<byte> p, int o, int s)
    {
        var sum = 4;
        for (var i = 0; i < 4; i++)
            sum += p[o - s + i] + p[o + i * s - 1];

        Fill(p, o, s, 4, (byte)(sum >> 3));
    }

    private static void SubblockVertical(Span<byte> p, int o, int s)
    {
        var top = o - s;
        var v0 = Avg3(p[top - 1], p[top], p[top + 1]);
        var v1 = Avg3(p[top], p[top + 1], p[top + 2]);
        var v2 = Avg3(p[top + 1], p[top + 2], p[top + 3]);
        var v3 = Avg3(p[top + 2], p[top + 3], p[top + 4]);
        for (var y = 0; y < 4; y++)
        {
            var row = o + y * s;
            p[row] = v0;
            p[row + 1] = v1;
            p[row + 2] = v2;
            p[row + 3] = v3;
        }
    }

    private static void SubblockHorizontal(Span<byte> p, int o, int s)
    {
        int a = p[o - s - 1], b = p[o - 1], c = p[o + s - 1];
        int d = p[o + 2 * s - 1], e = p[o + 3 * s - 1];
        p.Slice(o, 4).Fill(Avg3(a, b, c));
        p.Slice(o + s, 4).Fill(Avg3(b, c, d));
        p.Slice(o + 2 * s, 4).Fill(Avg3(c, d, e));
        p.Slice(o + 3 * s, 4).Fill(Avg3(d, e, e));
    }

    private static void SubblockRightDown(Span<byte> p, int o, int s)
    {
        int i = p[o - 1], j = p[o + s - 1], k = p[o + 2 * s - 1], l = p[o + 3 * s - 1];
        int top = o - s;
        int x = p[top - 1], a = p[top], b = p[top + 1], c = p[top + 2], d = p[top + 3];

        p[o + 3 * s] = Avg3(j, k, l);
        p[o + 3 * s + 1] = p[o + 2 * s] = Avg3(i, j, k);
        p[o + 3 * s + 2] = p[o + 2 * s + 1] = p[o + s] = Avg3(x, i, j);
        p[o + 3 * s + 3] = p[o + 2 * s + 2] = p[o + s + 1] = p[o] = Avg3(a, x, i);
        p[o + 2 * s + 3] = p[o + s + 2] = p[o + 1] = Avg3(b, a, x);
        p[o + s + 3] = p[o + 2] = Avg3(c, b, a);
        p[o + 3] = Avg3(d, c, b);
    }

    private static void SubblockLeftDown(Span<byte> p, int o, int s)
    {
        int top = o - s;
        int a = p[top], b = p[top + 1], c = p[top + 2], d = p[top + 3];
        int e = p[top + 4], f = p[top + 5], g = p[top + 6], h = p[top + 7];

        p[o] = Avg3(a, b, c);
        p[o + 1] = p[o + s] = Avg3(b, c, d);
        p[o + 2] = p[o + s + 1] = p[o + 2 * s] = Avg3(c, d, e);
        p[o + 3] = p[o + s + 2] = p[o + 2 * s + 1] = p[o + 3 * s] = Avg3(d, e, f);
        p[o + s + 3] = p[o + 2 * s + 2] = p[o + 3 * s + 1] = Avg3(e, f, g);
        p[o + 2 * s + 3] = p[o + 3 * s + 2] = Avg3(f, g, h);
        p[o + 3 * s + 3] = Avg3(g, h, h);
    }

    private static void SubblockVerticalRight(Span<byte> p, int o, int s)
    {
        int i = p[o - 1], j = p[o + s - 1], k = p[o + 2 * s - 1];
        int top = o - s;
        int x = p[top - 1], a = p[top], b = p[top + 1], c = p[top + 2], d = p[top + 3];

        p[o] = p[o + 2 * s + 1] = Avg2(x, a);
        p[o + 1] = p[o + 2 * s + 2] = Avg2(a, b);
        p[o + 2] = p[o + 2 * s + 3] = Avg2(b, c);
        p[o + 3] = Avg2(c, d);
        p[o + 3 * s] = Avg3(k, j, i);
        p[o + 2 * s] = Avg3(j, i, x);
        p[o + s] = p[o + 3 * s + 1] = Avg3(i, x, a);
        p[o + s + 1] = p[o + 3 * s + 2] = Avg3(x, a, b);
        p[o + s + 2] = p[o + 3 * s + 3] = Avg3(a, b, c);
        p[o + s + 3] = Avg3(b, c, d);
    }

    private static void SubblockVerticalLeft(Span<byte> p, int o, int s)
    {
        int top = o - s;
        int a = p[top], b = p[top + 1], c = p[top + 2], d = p[top + 3];
        int e = p[top + 4], f = p[top + 5], g = p[top + 6], h = p[top + 7];

        p[o] = Avg2(a, b);
        p[o + 1] = p[o + 2 * s] = Avg2(b, c);
        p[o + 2] = p[o + 2 * s + 1] = Avg2(c, d);
        p[o + 3] = p[o + 2 * s + 2] = Avg2(d, e);
        p[o + s] = Avg3(a, b, c);
        p[o + s + 1] = p[o + 3 * s] = Avg3(b, c, d);
        p[o + s + 2] = p[o + 3 * s + 1] = Avg3(c, d, e);
        p[o + s + 3] = p[o + 3 * s + 2] = Avg3(d, e, f);
        p[o + 2 * s + 3] = Avg3(e, f, g);
        p[o + 3 * s + 3] = Avg3(f, g, h);
    }

    private static void SubblockHorizontalUp(Span<byte> p, int o, int s)
    {
        int i = p[o - 1], j = p[o + s - 1], k = p[o + 2 * s - 1], l = p[o + 3 * s - 1];

        p[o] = Avg2(i, j);
        p[o + 2] = p[o + s] = Avg2(j, k);
        p[o + s + 2] = p[o + 2 * s] = Avg2(k, l);
        p[o + 1] = Avg3(i, j, k);
        p[o + 3] = p[o + s + 1] = Avg3(j, k, l);
        p[o + s + 3] = p[o + 2 * s + 1] = Avg3(k, l, l);
        p[o + 2 * s + 3] = p[o + 2 * s + 2] = (byte)l;
        p.Slice(o + 3 * s, 4).Fill((byte)l);
    }

    private static void SubblockHorizontalDown(Span<byte> p, int o, int s)
    {
        int i = p[o - 1], j = p[o + s - 1], k = p[o + 2 * s - 1], l = p[o + 3 * s - 1];
        int top = o - s;
        int x = p[top - 1], a = p[top], b = p[top + 1], c = p[top + 2];

        p[o] = p[o + s + 2] = Avg2(i, x);
        p[o + s] = p[o + 2 * s + 2] = Avg2(j, i);
        p[o + 2 * s] = p[o + 3 * s + 2] = Avg2(k, j);
        p[o + 3 * s] = Avg2(l, k);
        p[o + 3] = Avg3(a, b, c);
        p[o + 2] = Avg3(x, a, b);
        p[o + 1] = p[o + s + 3] = Avg3(i, x, a);
        p[o + s + 1] = p[o + 2 * s + 3] = Avg3(j, i, x);
        p[o + 2 * s + 1] = p[o + 3 * s + 3] = Avg3(k, j, i);
        p[o + 3 * s + 1] = Avg3(l, k, j);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static byte Avg2(int a, int b) => (byte)((a + b + 1) >> 1);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static byte Avg3(int a, int b, int c) => (byte)((a + 2 * b + c + 2) >> 2);

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static byte Clip(int value) =>
        (value & ~0xFF) == 0 ? (byte)value : value < 0 ? (byte)0 : (byte)255;
}
}

// Core/VP8/VP8Tables.cs
namespace SaturdayTrick.Decoding.Core.VP8
{
internal static class VP8Tables
{
    /// <summary>Section 13.5, flattened from [type, band, context, node].</summary>
    public static ReadOnlySpan<byte> DefaultCoefficientProbabilities => CachedDefaultCoefficientProbabilities;
    private static readonly byte[] CachedDefaultCoefficientProbabilities =
    [
        128, 128, 128, 128, 128, 128, 128, 128, 128, 128, 128,
        128, 128, 128, 128, 128, 128, 128, 128, 128, 128, 128,
        128, 128, 128, 128, 128, 128, 128, 128, 128, 128, 128,
        253, 136, 254, 255, 228, 219, 128, 128, 128, 128, 128,
        189, 129, 242, 255, 227, 213, 255, 219, 128, 128, 128,
        106, 126, 227, 252, 214, 209, 255, 255, 128, 128, 128,
          1,  98, 248, 255, 236, 226, 255, 255, 128, 128, 128,
        181, 133, 238, 254, 221, 234, 255, 154, 128, 128, 128,
         78, 134, 202, 247, 198, 180, 255, 219, 128, 128, 128,
          1, 185, 249, 255, 243, 255, 128, 128, 128, 128, 128,
        184, 150, 247, 255, 236, 224, 128, 128, 128, 128, 128,
         77, 110, 216, 255, 236, 230, 128, 128, 128, 128, 128,
          1, 101, 251, 255, 241, 255, 128, 128, 128, 128, 128,
        170, 139, 241, 252, 236, 209, 255, 255, 128, 128, 128,
         37, 116, 196, 243, 228, 255, 255, 255, 128, 128, 128,
          1, 204, 254, 255, 245, 255, 128, 128, 128, 128, 128,
        207, 160, 250, 255, 238, 128, 128, 128, 128, 128, 128,
        102, 103, 231, 255, 211, 171, 128, 128, 128, 128, 128,
          1, 152, 252, 255, 240, 255, 128, 128, 128, 128, 128,
        177, 135, 243, 255, 234, 225, 128, 128, 128, 128, 128,
         80, 129, 211, 255, 194, 224, 128, 128, 128, 128, 128,
          1,   1, 255, 128, 128, 128, 128, 128, 128, 128, 128,
        246,   1, 255, 128, 128, 128, 128, 128, 128, 128, 128,
        255, 128, 128, 128, 128, 128, 128, 128, 128, 128, 128,
        198,  35, 237, 223, 193, 187, 162, 160, 145, 155,  62,
        131,  45, 198, 221, 172, 176, 220, 157, 252, 221,   1,
         68,  47, 146, 208, 149, 167, 221, 162, 255, 223, 128,
          1, 149, 241, 255, 221, 224, 255, 255, 128, 128, 128,
        184, 141, 234, 253, 222, 220, 255, 199, 128, 128, 128,
         81,  99, 181, 242, 176, 190, 249, 202, 255, 255, 128,
          1, 129, 232, 253, 214, 197, 242, 196, 255, 255, 128,
         99, 121, 210, 250, 201, 198, 255, 202, 128, 128, 128,
         23,  91, 163, 242, 170, 187, 247, 210, 255, 255, 128,
          1, 200, 246, 255, 234, 255, 128, 128, 128, 128, 128,
        109, 178, 241, 255, 231, 245, 255, 255, 128, 128, 128,
         44, 130, 201, 253, 205, 192, 255, 255, 128, 128, 128,
          1, 132, 239, 251, 219, 209, 255, 165, 128, 128, 128,
         94, 136, 225, 251, 218, 190, 255, 255, 128, 128, 128,
         22, 100, 174, 245, 186, 161, 255, 199, 128, 128, 128,
          1, 182, 249, 255, 232, 235, 128, 128, 128, 128, 128,
        124, 143, 241, 255, 227, 234, 128, 128, 128, 128, 128,
         35,  77, 181, 251, 193, 211, 255, 205, 128, 128, 128,
          1, 157, 247, 255, 236, 231, 255, 255, 128, 128, 128,
        121, 141, 235, 255, 225, 227, 255, 255, 128, 128, 128,
         45,  99, 188, 251, 195, 217, 255, 224, 128, 128, 128,
          1,   1, 251, 255, 213, 255, 128, 128, 128, 128, 128,
        203,   1, 248, 255, 255, 128, 128, 128, 128, 128, 128,
        137,   1, 177, 255, 224, 255, 128, 128, 128, 128, 128,
        253,   9, 248, 251, 207, 208, 255, 192, 128, 128, 128,
        175,  13, 224, 243, 193, 185, 249, 198, 255, 255, 128,
         73,  17, 171, 221, 161, 179, 236, 167, 255, 234, 128,
          1,  95, 247, 253, 212, 183, 255, 255, 128, 128, 128,
        239,  90, 244, 250, 211, 209, 255, 255, 128, 128, 128,
        155,  77, 195, 248, 188, 195, 255, 255, 128, 128, 128,
          1,  24, 239, 251, 218, 219, 255, 205, 128, 128, 128,
        201,  51, 219, 255, 196, 186, 128, 128, 128, 128, 128,
         69,  46, 190, 239, 201, 218, 255, 228, 128, 128, 128,
          1, 191, 251, 255, 255, 128, 128, 128, 128, 128, 128,
        223, 165, 249, 255, 213, 255, 128, 128, 128, 128, 128,
        141, 124, 248, 255, 255, 128, 128, 128, 128, 128, 128,
          1,  16, 248, 255, 255, 128, 128, 128, 128, 128, 128,
        190,  36, 230, 255, 236, 255, 128, 128, 128, 128, 128,
        149,   1, 255, 128, 128, 128, 128, 128, 128, 128, 128,
          1, 226, 255, 128, 128, 128, 128, 128, 128, 128, 128,
        247, 192, 255, 128, 128, 128, 128, 128, 128, 128, 128,
        240, 128, 255, 128, 128, 128, 128, 128, 128, 128, 128,
          1, 134, 252, 255, 255, 128, 128, 128, 128, 128, 128,
        213,  62, 250, 255, 255, 128, 128, 128, 128, 128, 128,
         55,  93, 255, 128, 128, 128, 128, 128, 128, 128, 128,
        128, 128, 128, 128, 128, 128, 128, 128, 128, 128, 128,
        128, 128, 128, 128, 128, 128, 128, 128, 128, 128, 128,
        128, 128, 128, 128, 128, 128, 128, 128, 128, 128, 128,
        202,  24, 213, 235, 186, 191, 220, 160, 240, 175, 255,
        126,  38, 182, 232, 169, 184, 228, 174, 255, 187, 128,
         61,  46, 138, 219, 151, 178, 240, 170, 255, 216, 128,
          1, 112, 230, 250, 199, 191, 247, 159, 255, 255, 128,
        166, 109, 228, 252, 211, 215, 255, 174, 128, 128, 128,
         39,  77, 162, 232, 172, 180, 245, 178, 255, 255, 128,
          1,  52, 220, 246, 198, 199, 249, 220, 255, 255, 128,
        124,  74, 191, 243, 183, 193, 250, 221, 255, 255, 128,
         24,  71, 130, 219, 154, 170, 243, 182, 255, 255, 128,
          1, 182, 225, 249, 219, 240, 255, 224, 128, 128, 128,
        149, 150, 226, 252, 216, 205, 255, 171, 128, 128, 128,
         28, 108, 170, 242, 183, 194, 254, 223, 255, 255, 128,
          1,  81, 230, 252, 204, 203, 255, 192, 128, 128, 128,
        123, 102, 209, 247, 188, 196, 255, 233, 128, 128, 128,
         20,  95, 153, 243, 164, 173, 255, 203, 128, 128, 128,
          1, 222, 248, 255, 216, 213, 128, 128, 128, 128, 128,
        168, 175, 246, 252, 235, 205, 255, 255, 128, 128, 128,
         47, 116, 215, 255, 211, 212, 255, 255, 128, 128, 128,
          1, 121, 236, 253, 212, 214, 255, 255, 128, 128, 128,
        141,  84, 213, 252, 201, 202, 255, 219, 128, 128, 128,
         42,  80, 160, 240, 162, 185, 255, 205, 128, 128, 128,
          1,   1, 255, 128, 128, 128, 128, 128, 128, 128, 128,
        244,   1, 255, 128, 128, 128, 128, 128, 128, 128, 128,
        238,   1, 255, 128, 128, 128, 128, 128, 128, 128, 128,
    ];

    /// <summary>Section 13.4, flattened from [type, band, context, node].</summary>
    public static ReadOnlySpan<byte> CoefficientUpdateProbabilities => CachedCoefficientUpdateProbabilities;
    private static readonly byte[] CachedCoefficientUpdateProbabilities =
    [
        255, 255, 255, 255, 255, 255, 255, 255, 255, 255, 255,
        255, 255, 255, 255, 255, 255, 255, 255, 255, 255, 255,
        255, 255, 255, 255, 255, 255, 255, 255, 255, 255, 255,
        176, 246, 255, 255, 255, 255, 255, 255, 255, 255, 255,
        223, 241, 252, 255, 255, 255, 255, 255, 255, 255, 255,
        249, 253, 253, 255, 255, 255, 255, 255, 255, 255, 255,
        255, 244, 252, 255, 255, 255, 255, 255, 255, 255, 255,
        234, 254, 254, 255, 255, 255, 255, 255, 255, 255, 255,
        253, 255, 255, 255, 255, 255, 255, 255, 255, 255, 255,
        255, 246, 254, 255, 255, 255, 255, 255, 255, 255, 255,
        239, 253, 254, 255, 255, 255, 255, 255, 255, 255, 255,
        254, 255, 254, 255, 255, 255, 255, 255, 255, 255, 255,
        255, 248, 254, 255, 255, 255, 255, 255, 255, 255, 255,
        251, 255, 254, 255, 255, 255, 255, 255, 255, 255, 255,
        255, 255, 255, 255, 255, 255, 255, 255, 255, 255, 255,
        255, 253, 254, 255, 255, 255, 255, 255, 255, 255, 255,
        251, 254, 254, 255, 255, 255, 255, 255, 255, 255, 255,
        254, 255, 254, 255, 255, 255, 255, 255, 255, 255, 255,
        255, 254, 253, 255, 254, 255, 255, 255, 255, 255, 255,
        250, 255, 254, 255, 254, 255, 255, 255, 255, 255, 255,
        254, 255, 255, 255, 255, 255, 255, 255, 255, 255, 255,
        255, 255, 255, 255, 255, 255, 255, 255, 255, 255, 255,
        255, 255, 255, 255, 255, 255, 255, 255, 255, 255, 255,
        255, 255, 255, 255, 255, 255, 255, 255, 255, 255, 255,
        217, 255, 255, 255, 255, 255, 255, 255, 255, 255, 255,
        225, 252, 241, 253, 255, 255, 254, 255, 255, 255, 255,
        234, 250, 241, 250, 253, 255, 253, 254, 255, 255, 255,
        255, 254, 255, 255, 255, 255, 255, 255, 255, 255, 255,
        223, 254, 254, 255, 255, 255, 255, 255, 255, 255, 255,
        238, 253, 254, 254, 255, 255, 255, 255, 255, 255, 255,
        255, 248, 254, 255, 255, 255, 255, 255, 255, 255, 255,
        249, 254, 255, 255, 255, 255, 255, 255, 255, 255, 255,
        255, 255, 255, 255, 255, 255, 255, 255, 255, 255, 255,
        255, 253, 255, 255, 255, 255, 255, 255, 255, 255, 255,
        247, 254, 255, 255, 255, 255, 255, 255, 255, 255, 255,
        255, 255, 255, 255, 255, 255, 255, 255, 255, 255, 255,
        255, 253, 254, 255, 255, 255, 255, 255, 255, 255, 255,
        252, 255, 255, 255, 255, 255, 255, 255, 255, 255, 255,
        255, 255, 255, 255, 255, 255, 255, 255, 255, 255, 255,
        255, 254, 254, 255, 255, 255, 255, 255, 255, 255, 255,
        253, 255, 255, 255, 255, 255, 255, 255, 255, 255, 255,
        255, 255, 255, 255, 255, 255, 255, 255, 255, 255, 255,
        255, 254, 253, 255, 255, 255, 255, 255, 255, 255, 255,
        250, 255, 255, 255, 255, 255, 255, 255, 255, 255, 255,
        254, 255, 255, 255, 255, 255, 255, 255, 255, 255, 255,
        255, 255, 255, 255, 255, 255, 255, 255, 255, 255, 255,
        255, 255, 255, 255, 255, 255, 255, 255, 255, 255, 255,
        255, 255, 255, 255, 255, 255, 255, 255, 255, 255, 255,
        186, 251, 250, 255, 255, 255, 255, 255, 255, 255, 255,
        234, 251, 244, 254, 255, 255, 255, 255, 255, 255, 255,
        251, 251, 243, 253, 254, 255, 254, 255, 255, 255, 255,
        255, 253, 254, 255, 255, 255, 255, 255, 255, 255, 255,
        236, 253, 254, 255, 255, 255, 255, 255, 255, 255, 255,
        251, 253, 253, 254, 254, 255, 255, 255, 255, 255, 255,
        255, 254, 254, 255, 255, 255, 255, 255, 255, 255, 255,
        254, 254, 254, 255, 255, 255, 255, 255, 255, 255, 255,
        255, 255, 255, 255, 255, 255, 255, 255, 255, 255, 255,
        255, 254, 255, 255, 255, 255, 255, 255, 255, 255, 255,
        254, 254, 255, 255, 255, 255, 255, 255, 255, 255, 255,
        254, 255, 255, 255, 255, 255, 255, 255, 255, 255, 255,
        255, 255, 255, 255, 255, 255, 255, 255, 255, 255, 255,
        254, 255, 255, 255, 255, 255, 255, 255, 255, 255, 255,
        255, 255, 255, 255, 255, 255, 255, 255, 255, 255, 255,
        255, 255, 255, 255, 255, 255, 255, 255, 255, 255, 255,
        255, 255, 255, 255, 255, 255, 255, 255, 255, 255, 255,
        255, 255, 255, 255, 255, 255, 255, 255, 255, 255, 255,
        255, 255, 255, 255, 255, 255, 255, 255, 255, 255, 255,
        255, 255, 255, 255, 255, 255, 255, 255, 255, 255, 255,
        255, 255, 255, 255, 255, 255, 255, 255, 255, 255, 255,
        255, 255, 255, 255, 255, 255, 255, 255, 255, 255, 255,
        255, 255, 255, 255, 255, 255, 255, 255, 255, 255, 255,
        255, 255, 255, 255, 255, 255, 255, 255, 255, 255, 255,
        248, 255, 255, 255, 255, 255, 255, 255, 255, 255, 255,
        250, 254, 252, 254, 255, 255, 255, 255, 255, 255, 255,
        248, 254, 249, 253, 255, 255, 255, 255, 255, 255, 255,
        255, 253, 253, 255, 255, 255, 255, 255, 255, 255, 255,
        246, 253, 253, 255, 255, 255, 255, 255, 255, 255, 255,
        252, 254, 251, 254, 254, 255, 255, 255, 255, 255, 255,
        255, 254, 252, 255, 255, 255, 255, 255, 255, 255, 255,
        248, 254, 253, 255, 255, 255, 255, 255, 255, 255, 255,
        253, 255, 254, 254, 255, 255, 255, 255, 255, 255, 255,
        255, 251, 254, 255, 255, 255, 255, 255, 255, 255, 255,
        245, 251, 254, 255, 255, 255, 255, 255, 255, 255, 255,
        253, 253, 254, 255, 255, 255, 255, 255, 255, 255, 255,
        255, 251, 253, 255, 255, 255, 255, 255, 255, 255, 255,
        252, 253, 254, 255, 255, 255, 255, 255, 255, 255, 255,
        255, 254, 255, 255, 255, 255, 255, 255, 255, 255, 255,
        255, 252, 255, 255, 255, 255, 255, 255, 255, 255, 255,
        249, 255, 254, 255, 255, 255, 255, 255, 255, 255, 255,
        255, 255, 254, 255, 255, 255, 255, 255, 255, 255, 255,
        255, 255, 253, 255, 255, 255, 255, 255, 255, 255, 255,
        250, 255, 255, 255, 255, 255, 255, 255, 255, 255, 255,
        255, 255, 255, 255, 255, 255, 255, 255, 255, 255, 255,
        255, 255, 255, 255, 255, 255, 255, 255, 255, 255, 255,
        254, 255, 255, 255, 255, 255, 255, 255, 255, 255, 255,
        255, 255, 255, 255, 255, 255, 255, 255, 255, 255, 255,
    ];

    /// <summary>Section 11.5, flattened from [above mode, left mode, node], in VP8SubblockMode order.</summary>
    public static ReadOnlySpan<byte> KeyFrameSubblockModeProbabilities => CachedKeyFrameSubblockModeProbabilities;
    private static readonly byte[] CachedKeyFrameSubblockModeProbabilities =
    [
        231, 120,  48,  89, 115, 113, 120, 152, 112,
        152, 179,  64, 126, 170, 118,  46,  70,  95,
        175,  69, 143,  80,  85,  82,  72, 155, 103,
         56,  58,  10, 171, 218, 189,  17,  13, 152,
        114,  26,  17, 163,  44, 195,  21,  10, 173,
        121,  24,  80, 195,  26,  62,  44,  64,  85,
        144,  71,  10,  38, 171, 213, 144,  34,  26,
        170,  46,  55,  19, 136, 160,  33, 206,  71,
         63,  20,   8, 114, 114, 208,  12,   9, 226,
         81,  40,  11,  96, 182,  84,  29,  16,  36,
        134, 183,  89, 137,  98, 101, 106, 165, 148,
         72, 187, 100, 130, 157, 111,  32,  75,  80,
         66, 102, 167,  99,  74,  62,  40, 234, 128,
         41,  53,   9, 178, 241, 141,  26,   8, 107,
         74,  43,  26, 146,  73, 166,  49,  23, 157,
         65,  38, 105, 160,  51,  52,  31, 115, 128,
        104,  79,  12,  27, 217, 255,  87,  17,   7,
         87,  68,  71,  44, 114,  51,  15, 186,  23,
         47,  41,  14, 110, 182, 183,  21,  17, 194,
         66,  45,  25, 102, 197, 189,  23,  18,  22,
         88,  88, 147, 150,  42,  46,  45, 196, 205,
         43,  97, 183, 117,  85,  38,  35, 179,  61,
         39,  53, 200,  87,  26,  21,  43, 232, 171,
         56,  34,  51, 104, 114, 102,  29,  93,  77,
         39,  28,  85, 171,  58, 165,  90,  98,  64,
         34,  22, 116, 206,  23,  34,  43, 166,  73,
        107,  54,  32,  26,  51,   1,  81,  43,  31,
         68,  25, 106,  22,  64, 171,  36, 225, 114,
         34,  19,  21, 102, 132, 188,  16,  76, 124,
         62,  18,  78,  95,  85,  57,  50,  48,  51,
        193, 101,  35, 159, 215, 111,  89,  46, 111,
         60, 148,  31, 172, 219, 228,  21,  18, 111,
        112, 113,  77,  85, 179, 255,  38, 120, 114,
         40,  42,   1, 196, 245, 209,  10,  25, 109,
         88,  43,  29, 140, 166, 213,  37,  43, 154,
         61,  63,  30, 155,  67,  45,  68,   1, 209,
        100,  80,   8,  43, 154,   1,  51,  26,  71,
        142,  78,  78,  16, 255, 128,  34, 197, 171,
         41,  40,   5, 102, 211, 183,   4,   1, 221,
         51,  50,  17, 168, 209, 192,  23,  25,  82,
        138,  31,  36, 171,  27, 166,  38,  44, 229,
         67,  87,  58, 169,  82, 115,  26,  59, 179,
         63,  59,  90, 180,  59, 166,  93,  73, 154,
         40,  40,  21, 116, 143, 209,  34,  39, 175,
         47,  15,  16, 183,  34, 223,  49,  45, 183,
         46,  17,  33, 183,   6,  98,  15,  32, 183,
         57,  46,  22,  24, 128,   1,  54,  17,  37,
         65,  32,  73, 115,  28, 128,  23, 128, 205,
         40,   3,   9, 115,  51, 192,  18,   6, 223,
         87,  37,   9, 115,  59,  77,  64,  21,  47,
        104,  55,  44, 218,   9,  54,  53, 130, 226,
         64,  90,  70, 205,  40,  41,  23,  26,  57,
         54,  57, 112, 184,   5,  41,  38, 166, 213,
         30,  34,  26, 133, 152, 116,  10,  32, 134,
         39,  19,  53, 221,  26, 114,  32,  73, 255,
         31,   9,  65, 234,   2,  15,   1, 118,  73,
         75,  32,  12,  51, 192, 255, 160,  43,  51,
         88,  31,  35,  67, 102,  85,  55, 186,  85,
         56,  21,  23, 111,  59, 205,  45,  37, 192,
         55,  38,  70, 124,  73, 102,   1,  34,  98,
        125,  98,  42,  88, 104,  85, 117, 175,  82,
         95,  84,  53,  89, 128, 100, 113, 101,  45,
         75,  79, 123,  47,  51, 128,  81, 171,   1,
         57,  17,   5,  71, 102,  57,  53,  41,  49,
         38,  33,  13, 121,  57,  73,  26,   1,  85,
         41,  10,  67, 138,  77, 110,  90,  47, 114,
        115,  21,   2,  10, 102, 255, 166,  23,   6,
        101,  29,  16,  10,  85, 128, 101, 196,  26,
         57,  18,  10, 102, 102, 213,  34,  20,  43,
        117,  20,  15,  36, 163, 128,  68,   1,  26,
        102,  61,  71,  37,  34,  53,  31, 243, 192,
         69,  60,  71,  38,  73, 119,  28, 222,  37,
         68,  45, 128,  34,   1,  47,  11, 245, 171,
         62,  17,  19,  70, 146,  85,  55,  62,  70,
         37,  43,  37, 154, 100, 163,  85, 160,   1,
         63,   9,  92, 136,  28,  64,  32, 201,  85,
         75,  15,   9,   9,  64, 255, 184, 119,  16,
         86,   6,  28,   5,  64, 255,  25, 248,   1,
         56,   8,  17, 132, 137, 255,  55, 116, 128,
         58,  15,  20,  82, 135,  57,  26, 121,  40,
        164,  50,  31, 137, 154, 133,  25,  35, 218,
         51, 103,  44, 131, 131, 123,  31,   6, 158,
         86,  40,  64, 135, 148, 224,  45, 183, 128,
         22,  26,  17, 131, 240, 154,  14,   1, 209,
         45,  16,  21,  91,  64, 222,   7,   1, 197,
         56,  21,  39, 155,  60, 138,  23, 102, 213,
         83,  12,  13,  54, 192, 255,  68,  47,  28,
         85,  26,  85,  85, 128, 128,  32, 146, 171,
         18,  11,   7,  63, 144, 171,   4,   4, 246,
         35,  27,  10, 146, 174, 171,  12,  26, 128,
        190,  80,  35,  99, 180,  80, 126,  54,  45,
         85, 126,  47,  87, 176,  51,  41,  20,  32,
        101,  75, 128, 139, 118, 146, 116, 128,  85,
         56,  41,  15, 176, 236,  85,  37,   9,  62,
         71,  30,  17, 119, 118, 255,  17,  18, 138,
        101,  38,  60, 138,  55,  70,  43,  26, 142,
        146,  36,  19,  30, 171, 255,  97,  27,  20,
        138,  45,  61,  62, 219,   1,  81, 188,  64,
         32,  41,  20, 117, 151, 142,  20,  21, 163,
        112,  19,  12,  61, 195, 128,  48,   4,  24,
    ];

    /// <summary>Section 14.1.</summary>
    public static ReadOnlySpan<byte> DcQuantizer => CachedDcQuantizer;
    private static readonly byte[] CachedDcQuantizer =
    [
          4,   5,   6,   7,   8,   9,  10,  10,  11,  12,  13,  14,  15,  16,  17,  17,
         18,  19,  20,  20,  21,  21,  22,  22,  23,  23,  24,  25,  25,  26,  27,  28,
         29,  30,  31,  32,  33,  34,  35,  36,  37,  37,  38,  39,  40,  41,  42,  43,
         44,  45,  46,  46,  47,  48,  49,  50,  51,  52,  53,  54,  55,  56,  57,  58,
         59,  60,  61,  62,  63,  64,  65,  66,  67,  68,  69,  70,  71,  72,  73,  74,
         75,  76,  76,  77,  78,  79,  80,  81,  82,  83,  84,  85,  86,  87,  88,  89,
         91,  93,  95,  96,  98, 100, 101, 102, 104, 106, 108, 110, 112, 114, 116, 118,
        122, 124, 126, 128, 130, 132, 134, 136, 138, 140, 143, 145, 148, 151, 154, 157,
    ];

    /// <summary>Section 14.1.</summary>
    public static ReadOnlySpan<ushort> AcQuantizer => CachedAcQuantizer;
    private static readonly ushort[] CachedAcQuantizer =
    [
          4,   5,   6,   7,   8,   9,  10,  11,  12,  13,  14,  15,  16,  17,  18,  19,
         20,  21,  22,  23,  24,  25,  26,  27,  28,  29,  30,  31,  32,  33,  34,  35,
         36,  37,  38,  39,  40,  41,  42,  43,  44,  45,  46,  47,  48,  49,  50,  51,
         52,  53,  54,  55,  56,  57,  58,  60,  62,  64,  66,  68,  70,  72,  74,  76,
         78,  80,  82,  84,  86,  88,  90,  92,  94,  96,  98, 100, 102, 104, 106, 108,
        110, 112, 114, 116, 119, 122, 125, 128, 131, 134, 137, 140, 143, 146, 149, 152,
        155, 158, 161, 164, 167, 170, 173, 177, 181, 185, 189, 193, 197, 201, 205, 209,
        213, 217, 221, 225, 229, 234, 239, 245, 249, 254, 259, 264, 269, 274, 279, 284,
    ];
}
}

// Core/VP8/VP8Transforms.cs
namespace SaturdayTrick.Decoding.Core.VP8
{
/// <summary>The inverse transforms from RFC 6386 section 14.</summary>
internal static class VP8Transforms
{
    private const int C1 = 20091;
    private const int C2 = 35468;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static int Multiply1(int a) => ((a * C1) >> 16) + a;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static int Multiply2(int a) => (a * C2) >> 16;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static void Store(Span<byte> plane, int index, int value)
    {
        var sum = plane[index] + (value >> 3);
        plane[index] = (sum & ~0xFF) == 0 ? (byte)sum : sum < 0 ? (byte)0 : (byte)255;
    }

    /// <summary>Adds the inverse DCT of 16 coefficients to a 4x4 block.</summary>
    public static void InverseDct(ReadOnlySpan<short> input, Span<byte> plane, int offset, int stride)
    {
        Span<int> columns = new int[16];

        for (var i = 0; i < 4; i++)
        {
            int in0 = input[i], in4 = input[4 + i], in8 = input[8 + i], in12 = input[12 + i];
            var a = in0 + in8;
            var b = in0 - in8;
            var c = Multiply2(in4) - Multiply1(in12);
            var d = Multiply1(in4) + Multiply2(in12);
            columns[i * 4] = a + d;
            columns[i * 4 + 1] = b + c;
            columns[i * 4 + 2] = b - c;
            columns[i * 4 + 3] = a - d;
        }

        for (var i = 0; i < 4; i++)
        {
            var dc = columns[i] + 4;
            var a = dc + columns[8 + i];
            var b = dc - columns[8 + i];
            var c = Multiply2(columns[4 + i]) - Multiply1(columns[12 + i]);
            var d = Multiply1(columns[4 + i]) + Multiply2(columns[12 + i]);
            var row = offset + i * stride;
            Store(plane, row, a + d);
            Store(plane, row + 1, b + c);
            Store(plane, row + 2, b - c);
            Store(plane, row + 3, a - d);
        }
    }

    /// <summary>Adds a block with only a DC coefficient to a 4x4 block.</summary>
    public static void InverseDctDcOnly(int coefficient, Span<byte> plane, int offset, int stride)
    {
        var dc = coefficient + 4;
        for (var y = 0; y < 4; y++)
        {
            var row = offset + y * stride;
            for (var x = 0; x < 4; x++)
                Store(plane, row + x, dc);
        }
    }

    /// <summary>
    /// Inverts the Walsh-Hadamard transform of the Y2 block, writing each result to the
    /// DC coefficient of the matching luma block in <paramref name="coefficients"/>.
    /// </summary>
    public static void InverseWalshHadamard(ReadOnlySpan<short> input, Span<short> coefficients)
    {
        Span<int> temp = new int[16];

        for (var i = 0; i < 4; i++)
        {
            var a0 = input[i] + input[12 + i];
            var a1 = input[4 + i] + input[8 + i];
            var a2 = input[4 + i] - input[8 + i];
            var a3 = input[i] - input[12 + i];
            temp[i] = a0 + a1;
            temp[8 + i] = a0 - a1;
            temp[4 + i] = a3 + a2;
            temp[12 + i] = a3 - a2;
        }

        for (var i = 0; i < 4; i++)
        {
            var dc = temp[i * 4] + 3;
            var a0 = dc + temp[3 + i * 4];
            var a1 = temp[1 + i * 4] + temp[2 + i * 4];
            var a2 = temp[1 + i * 4] - temp[2 + i * 4];
            var a3 = dc - temp[3 + i * 4];
            var output = i * 64;
            coefficients[output] = (short)((a0 + a1) >> 3);
            coefficients[output + 16] = (short)((a3 + a2) >> 3);
            coefficients[output + 32] = (short)((a0 - a1) >> 3);
            coefficients[output + 48] = (short)((a3 - a2) >> 3);
        }
    }
}
}

// Core/VP8L/HuffmanTable.cs
namespace SaturdayTrick.Decoding.Core.VP8L
{
internal struct HuffmanTable
{
    private int[] _table;
    internal readonly int EntryCount => _table.Length;
    private int _maxCodeLength;
    private bool _isSingleSymbol;
    private int _singleSymbolValue;

    public int ReadSymbol(ref VP8LBitReader reader)
    {
        if (_isSingleSymbol)
            return _singleSymbolValue;

        var index = reader.PeekBits(_maxCodeLength);
        var entry = _table[index];
        var codeLength = entry >> 16;
        var symbol = entry & 0xFFFF;
        reader.AdvanceBits(codeLength);
        return symbol;
    }

    public static HuffmanTable BuildFromCodeLengths(ReadOnlySpan<int> codeLengths)
    {
        var maxLen = 0;
        var nonZeroCount = 0;
        var lastNonZeroSymbol = 0;

        for (var i = 0; i < codeLengths.Length; i++)
        {
            if (codeLengths[i] > 0)
            {
                if (codeLengths[i] > maxLen)
                    maxLen = codeLengths[i];
                nonZeroCount++;
                lastNonZeroSymbol = i;
            }
        }

        if (nonZeroCount == 0)
            throw new WebPFormatException("Huffman table has no symbols");

        if (nonZeroCount == 1)
        {
            return new HuffmanTable
            {
                _isSingleSymbol = true,
                _singleSymbolValue = lastNonZeroSymbol,
                _maxCodeLength = 0,
                _table = []
            };
        }

        // Count code lengths
        Span<int> blCount = new int[maxLen + 1];
        for (var i = 0; i < codeLengths.Length; i++)
        {
            if (codeLengths[i] > 0)
                blCount[codeLengths[i]]++;
        }

        // Compute first code for each length
        Span<int> nextCode = new int[maxLen + 1];
        var code = 0;
        for (var bits = 1; bits <= maxLen; bits++)
        {
            code = (code + blCount[bits - 1]) << 1;
            nextCode[bits] = code;
        }

        // Build flat lookup table
        var tableSize = 1 << maxLen;
        if (nextCode[maxLen] + blCount[maxLen] != tableSize) throw new WebPFormatException("invalid Huffman tree");
        var table = new int[tableSize];

        for (var symbol = 0; symbol < codeLengths.Length; symbol++)
        {
            var len = codeLengths[symbol];
            if (len == 0)
                continue;

            var canonicalCode = nextCode[len]++;
            var reversed = BitReverse(canonicalCode, len);

            // Fill all entries where the low 'len' bits match
            var stride = 1 << len;
            for (var i = reversed; i < tableSize; i += stride)
            {
                table[i] = (len << 16) | symbol;
            }
        }

        return new HuffmanTable
        {
            _table = table,
            _maxCodeLength = maxLen,
            _isSingleSymbol = false,
            _singleSymbolValue = 0
        };
    }

    public static HuffmanTable ReadSimpleCode(ref VP8LBitReader reader, int alphabetSize)
    {
        var numSymbolsMinus1 = reader.ReadBits(1);
        var isFirst8Bit = reader.ReadBits(1);
        var firstSymbol = (int)reader.ReadBits(isFirst8Bit != 0 ? 8 : 1);

        if (firstSymbol >= alphabetSize)
            throw new WebPFormatException("Huffman simple code symbol out of range");

        if (numSymbolsMinus1 == 0)
        {
            // 1 symbol
            return new HuffmanTable
            {
                _isSingleSymbol = true,
                _singleSymbolValue = firstSymbol,
                _maxCodeLength = 0,
                _table = []
            };
        }

        // 2 symbols
        var secondSymbol = (int)reader.ReadBits(8);
        if (secondSymbol >= alphabetSize)
            throw new WebPFormatException("Huffman simple code symbol out of range");

        Span<int> codeLengths = new int[alphabetSize];
        codeLengths[firstSymbol] = 1;
        codeLengths[secondSymbol] = 1;
        return BuildFromCodeLengths(codeLengths);
    }

    public static HuffmanTable ReadNormalCode(ref VP8LBitReader reader, int alphabetSize)
    {
        var numCodeLengths = (int)reader.ReadBits(4) + 4;

        // Read code-length-code-lengths in spec order
        Span<int> codeLengthCodeLengths = new int[VP8LConstants.MaxCodeLengthCodes];
        for (var i = 0; i < numCodeLengths; i++)
        {
            codeLengthCodeLengths[VP8LConstants.CodeLengthCodeOrder[i]] = (int)reader.ReadBits(3);
        }

        // Build the meta-Huffman table for reading actual code lengths
        var metaTable = BuildFromCodeLengths(codeLengthCodeLengths);

        // Decode the actual code lengths
        var codeLengths = new int[alphabetSize];
        var prevCodeLength = 8;
        var i2 = 0;

        // Optional limit on how many code-length symbols are present.
        var maxSymbol = alphabetSize;
        if (reader.ReadBit())
        {
            var lengthBits = 2 + 2 * (int)reader.ReadBits(3);
            maxSymbol = 2 + (int)reader.ReadBits(lengthBits);
            if (maxSymbol > alphabetSize)
                throw new WebPFormatException("Huffman max_symbol exceeds alphabet size");
        }

        while (i2 < alphabetSize && maxSymbol-- > 0)
        {
            var symbol = metaTable.ReadSymbol(ref reader);

            if (symbol < 16)
            {
                // Literal code length
                codeLengths[i2++] = symbol;
                if (symbol != 0)
                    prevCodeLength = symbol;
            }
            else if (symbol == 16)
            {
                // Repeat previous code length 3 + ReadBits(2) times
                var repeatCount = (int)reader.ReadBits(2) + 3;
                for (var j = 0; j < repeatCount && i2 < alphabetSize; j++)
                    codeLengths[i2++] = prevCodeLength;
            }
            else if (symbol == 17)
            {
                // Zero run: 3 + ReadBits(3) zeros
                var zeroCount = (int)reader.ReadBits(3) + 3;
                i2 += zeroCount;
            }
            else if (symbol == 18)
            {
                // Long zero run: 11 + ReadBits(7) zeros
                var zeroCount = (int)reader.ReadBits(7) + 11;
                i2 += zeroCount;
            }
        }

        return BuildFromCodeLengths(codeLengths);
    }

    private static int BitReverse(int code, int length)
    {
        var reversed = 0;
        for (var i = 0; i < length; i++)
        {
            reversed = (reversed << 1) | (code & 1);
            code >>= 1;
        }
        return reversed;
    }
}
}

// Core/VP8L/IVP8LTransform.cs
namespace SaturdayTrick.Decoding.Core.VP8L
{
internal interface IVP8LTransform
{
    /// <summary>
    /// Applies the forward transform in-place (encoder direction).
    /// </summary>
    void Apply(Span<byte> pixels, int width, int height);

    /// <summary>
    /// Applies the inverse transform in-place (decoder direction).
    /// </summary>
    void Reverse(Span<byte> pixels, int width, int height);

    /// <summary>
    /// Returns the effective image width after the inverse transform has been applied.
    /// Most transforms return <paramref name="currentWidth"/> unchanged.
    /// </summary>
    int ReverseWidth(int currentWidth) => currentWidth;
}
}

// Core/VP8L/MetaHuffmanInfo.cs
namespace SaturdayTrick.Decoding.Core.VP8L
{
internal readonly struct MetaHuffmanInfo
{
    private readonly byte[]? _entropyImageData;
    private readonly int _sizeBits;
    private readonly int _subWidth;
    private readonly HuffmanTable[] _tables;

    public int NumGroups { get; }

    /// <summary>
    /// Single-group constructor (no entropy image / meta-Huffman not present).
    /// </summary>
    public MetaHuffmanInfo(HuffmanTable[] singleGroup)
    {
        _entropyImageData = null;
        _sizeBits = 0;
        _subWidth = 0;
        _tables = singleGroup;
        NumGroups = 1;
    }

    /// <summary>
    /// Multi-group constructor (entropy image present).
    /// </summary>
    public MetaHuffmanInfo(
        byte[] entropyImageData,
        int sizeBits,
        int subWidth,
        HuffmanTable[] allTables,
        int numGroups)
    {
        _entropyImageData = entropyImageData;
        _sizeBits = sizeBits;
        _subWidth = subWidth;
        _tables = allTables;
        NumGroups = numGroups;
    }

    public HuffmanTable[] Tables => _tables;

    /// <summary>
    /// Returns the base index into <see cref="Tables"/> for the Huffman group
    /// at pixel position (x, y). For single-group images, always returns 0.
    /// </summary>
    public int GetTableOffset(int x, int y)
    {
        if (_entropyImageData is null)
            return 0;

        var blockX = x >> _sizeBits;
        var blockY = y >> _sizeBits;
        var pixelOffset = (blockY * _subWidth + blockX) * 4;
        return ReadGroupIndex(_entropyImageData, pixelOffset)
               * VP8LConstants.HuffmanCodesPerMetaGroup;
    }

    /// <summary>
    /// Reads the 16-bit meta prefix code stored in a pixel's red (high) and green (low)
    /// channels. <paramref name="pixelOffset"/> is the byte offset of an ARGB pixel.
    /// </summary>
    internal static int ReadGroupIndex(ReadOnlySpan<byte> entropyImage, int pixelOffset)
    {
        return (entropyImage[pixelOffset + 1] << 8) | entropyImage[pixelOffset + 2];
    }
}
}

// Core/VP8L/Transforms/ColorIndexingTransform.cs
namespace SaturdayTrick.Decoding.Core.VP8L.Transforms
{
internal sealed class ColorIndexingTransform : IVP8LTransform
{
    private readonly byte[] _colorTable;
    private readonly int _colorTableSize;
    private readonly int _bitsPerPixel;
    private readonly int _pixelsPerBundle;
    private readonly int _mask;
    private readonly int _originalWidth;
    private readonly int _packedWidth;

    public ColorIndexingTransform(
        byte[] colorTable, int colorTableSize,
        int bitsPerPixel, int originalWidth, int packedWidth)
    {
        _colorTable = colorTable;
        _colorTableSize = colorTableSize;
        _bitsPerPixel = bitsPerPixel;
        _pixelsPerBundle = 8 / bitsPerPixel;
        _mask = (1 << bitsPerPixel) - 1;
        _originalWidth = originalWidth;
        _packedWidth = packedWidth;
    }

    public int ReverseWidth(int currentWidth) => _originalWidth;

    internal int OriginalWidth => _originalWidth;
    internal int PackedWidth => _packedWidth;
    internal int BitsPerPixel => _bitsPerPixel;
    internal ReadOnlySpan<byte> ColorTable => _colorTable;

    public void Reverse(Span<byte> pixels, int width, int height)
    {
        // width here is the packed width; expand to _originalWidth
        // Process bottom-to-top, right-to-left for safe in-place expansion
        for (var y = height - 1; y >= 0; y--)
        {
            for (var x = _originalWidth - 1; x >= 0; x--)
            {
                var bundleIndex = x / _pixelsPerBundle;
                var withinBundle = x % _pixelsPerBundle;
                var srcOffset = (y * _packedWidth + bundleIndex) * 4;
                var green = pixels[srcOffset + 2];
                var index = (green >> (withinBundle * _bitsPerPixel)) & _mask;

                var dstOffset = (y * _originalWidth + x) * 4;
                if (index < _colorTableSize)
                {
                    var tableOffset = index * 4;
                    pixels[dstOffset + 0] = _colorTable[tableOffset + 0];
                    pixels[dstOffset + 1] = _colorTable[tableOffset + 1];
                    pixels[dstOffset + 2] = _colorTable[tableOffset + 2];
                    pixels[dstOffset + 3] = _colorTable[tableOffset + 3];
                }
                else
                {
                    pixels[dstOffset + 0] = 0;
                    pixels[dstOffset + 1] = 0;
                    pixels[dstOffset + 2] = 0;
                    pixels[dstOffset + 3] = 0;
                }
            }
        }
    }

    public void Apply(Span<byte> pixels, int width, int height)
    {
        // Compress from original width to packed width
        // Process top-to-bottom, left-to-right (safe since compressing)
        for (var y = 0; y < height; y++)
        {
            for (var bundleIndex = 0; bundleIndex < _packedWidth; bundleIndex++)
            {
                byte packedGreen = 0;
                for (var i = 0; i < _pixelsPerBundle; i++)
                {
                    var x = bundleIndex * _pixelsPerBundle + i;
                    if (x >= _originalWidth)
                        break;

                    var srcOffset = (y * _originalWidth + x) * 4;
                    var index = FindColorIndex(
                        pixels[srcOffset], pixels[srcOffset + 1],
                        pixels[srcOffset + 2], pixels[srcOffset + 3]);
                    packedGreen |= (byte)((index & _mask) << (i * _bitsPerPixel));
                }

                var dstOffset = (y * _packedWidth + bundleIndex) * 4;
                pixels[dstOffset + 0] = 0;
                pixels[dstOffset + 1] = 0;
                pixels[dstOffset + 2] = packedGreen;
                pixels[dstOffset + 3] = 0;
            }
        }
    }

    internal int FindColorIndex(byte a, byte r, byte g, byte b)
    {
        for (var i = 0; i < _colorTableSize; i++)
        {
            var off = i * 4;
            if (_colorTable[off] == a && _colorTable[off + 1] == r
                && _colorTable[off + 2] == g && _colorTable[off + 3] == b)
                return i;
        }

        return 0;
    }

    internal static int ComputeBitsPerPixel(int colorTableSize)
    {
        if (colorTableSize <= 2) return 1;
        if (colorTableSize <= 4) return 2;
        if (colorTableSize <= 16) return 4;
        return 8;
    }

    internal static int ComputePackedWidth(int width, int bitsPerPixel)
    {
        var pixelsPerBundle = 8 / bitsPerPixel;
        return (width + pixelsPerBundle - 1) / pixelsPerBundle;
    }

    internal static void DeltaDecodeColorTable(Span<byte> colorTable, int colorTableSize)
    {
        for (var i = 1; i < colorTableSize; i++)
        {
            for (var c = 0; c < 4; c++)
                colorTable[i * 4 + c] = (byte)(colorTable[i * 4 + c] + colorTable[(i - 1) * 4 + c]);
        }
    }
}
}

// Core/VP8L/Transforms/ColorTransform.cs
namespace SaturdayTrick.Decoding.Core.VP8L.Transforms
{
internal sealed class ColorTransform : IVP8LTransform
{
    private readonly SubImageGrid _grid;

    public ColorTransform(SubImageGrid grid)
    {
        _grid = grid;
    }

    public void Reverse(Span<byte> pixels, int width, int height)
    {
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                var element = GetTransformElement(x, y);
                var offset = (y * width + x) * 4;

                var green = (sbyte)pixels[offset + 2];

                // Red must be updated before blue (blue depends on corrected red)
                pixels[offset + 1] = (byte)(pixels[offset + 1] + ColorTransformDelta(element.GreenToRed, green));

                var red = (sbyte)pixels[offset + 1];
                pixels[offset + 3] = (byte)(pixels[offset + 3]
                    + ColorTransformDelta(element.GreenToBlue, green)
                    + ColorTransformDelta(element.RedToBlue, red));
            }
        }
    }

    public void Apply(Span<byte> pixels, int width, int height)
    {
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                var element = GetTransformElement(x, y);
                var offset = (y * width + x) * 4;

                var green = (sbyte)pixels[offset + 2];
                var red = (sbyte)pixels[offset + 1];

                // Blue must be updated before red (uses original red)
                pixels[offset + 3] = (byte)(pixels[offset + 3]
                    - ColorTransformDelta(element.GreenToBlue, green)
                    - ColorTransformDelta(element.RedToBlue, red));

                pixels[offset + 1] = (byte)(pixels[offset + 1] - ColorTransformDelta(element.GreenToRed, green));
            }
        }
    }

    internal ColorTransformElement GetTransformElement(int x, int y)
    {
        var data = _grid.Data;
        var subOffset = _grid.GetBlockOffset(x, y);
        return new ColorTransformElement(
            (sbyte)data[subOffset + 3], // blue channel  = green_to_red
            (sbyte)data[subOffset + 2], // green channel = green_to_blue
            (sbyte)data[subOffset + 1]  // red channel   = red_to_blue
        );
    }

    internal static sbyte ColorTransformDelta(sbyte t, sbyte c)
    {
        return (sbyte)((t * c) >> 5);
    }
}
}

// Core/VP8L/Transforms/ColorTransformElement.cs
namespace SaturdayTrick.Decoding.Core.VP8L.Transforms
{
internal readonly struct ColorTransformElement
{
    public readonly sbyte GreenToRed;
    public readonly sbyte GreenToBlue;
    public readonly sbyte RedToBlue;
    public ColorTransformElement(
    sbyte GreenToRed,
    sbyte GreenToBlue,
    sbyte RedToBlue) { this.GreenToRed = GreenToRed; this.GreenToBlue = GreenToBlue; this.RedToBlue = RedToBlue; }
}
}

// Core/VP8L/Transforms/PredictorTransform.cs
namespace SaturdayTrick.Decoding.Core.VP8L.Transforms
{
internal sealed class PredictorTransform : IVP8LTransform
{
    private const uint OpaqueBlack = 0xff000000u;

    private readonly SubImageGrid _grid;

    public PredictorTransform(SubImageGrid grid)
    {
        _grid = grid;
    }

    public void Reverse(Span<byte> pixels, int width, int height)
    {
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                var prediction = PredictPixel(pixels, width, x, y);

                var offset = (y * width + x) * 4;
                pixels[offset + 0] = (byte)(pixels[offset + 0] + (prediction >> 24));
                pixels[offset + 1] = (byte)(pixels[offset + 1] + (prediction >> 16));
                pixels[offset + 2] = (byte)(pixels[offset + 2] + (prediction >> 8));
                pixels[offset + 3] = (byte)(pixels[offset + 3] + prediction);
            }
        }
    }

    public void Apply(Span<byte> pixels, int width, int height)
    {
        // Forward transform: process in reverse raster order so that
        // each pixel's neighbors are still in their original (untransformed) state.
        for (var y = height - 1; y >= 0; y--)
        {
            for (var x = width - 1; x >= 0; x--)
            {
                var prediction = PredictPixel(pixels, width, x, y);

                var offset = (y * width + x) * 4;
                pixels[offset + 0] = (byte)(pixels[offset + 0] - (prediction >> 24));
                pixels[offset + 1] = (byte)(pixels[offset + 1] - (prediction >> 16));
                pixels[offset + 2] = (byte)(pixels[offset + 2] - (prediction >> 8));
                pixels[offset + 3] = (byte)(pixels[offset + 3] - prediction);
            }
        }
    }

    /// <summary>
    /// Predicts one pixel. Image borders ignore the block's mode: the top-left pixel is
    /// opaque black, the rest of the top row uses L and the left column uses T.
    /// </summary>
    private uint PredictPixel(ReadOnlySpan<byte> pixels, int width, int x, int y)
    {
        GetNeighbors(pixels, width, x, y,
            out var left, out var top, out var topRight, out var topLeft);

        if (y == 0)
            return x == 0 ? OpaqueBlack : left;
        if (x == 0)
            return top;

        return Predict(GetPredictorMode(x, y), left, top, topRight, topLeft);
    }

    private int GetPredictorMode(int x, int y)
    {
        return _grid.Data[_grid.GetBlockOffset(x, y) + 2]; // green channel
    }

    internal static void GetNeighbors(
        ReadOnlySpan<byte> pixels, int width, int x, int y,
        out uint left, out uint top, out uint topRight, out uint topLeft)
    {
        if (y == 0)
        {
            top = 0;
            topLeft = 0;
            topRight = 0;
            left = x == 0 ? 0 : ReadPixelAsUint(pixels, (x - 1) * 4);
        }
        else
        {
            top = ReadPixelAsUint(pixels, ((y - 1) * width + x) * 4);

            if (x == 0)
            {
                left = top;
                topLeft = top;
            }
            else
            {
                left = ReadPixelAsUint(pixels, (y * width + x - 1) * 4);
                topLeft = ReadPixelAsUint(pixels, ((y - 1) * width + x - 1) * 4);
            }

            // In the rightmost column this index wraps to the leftmost pixel of the
            // current row, which is the TR pixel the format specifies there.
            topRight = ReadPixelAsUint(pixels, ((y - 1) * width + x + 1) * 4);
        }
    }

    internal static uint Predict(int mode, uint left, uint top, uint topRight, uint topLeft)
    {
        return mode switch
        {
            0 => OpaqueBlack,
            1 => left,
            2 => top,
            3 => topRight,
            4 => topLeft,
            5 => Average2(Average2(left, topRight), top),
            6 => Average2(left, topLeft),
            7 => Average2(left, top),
            8 => Average2(topLeft, top),
            9 => Average2(top, topRight),
            10 => Average2(Average2(left, topLeft), Average2(top, topRight)),
            11 => Select(left, top, topLeft),
            12 => ClampAddSubtractFull(left, top, topLeft),
            13 => ClampAddSubtractHalf(Average2(left, top), topLeft),
            _ => throw new WebPFormatException($"invalid predictor mode {mode}")
        };
    }

    internal static uint Average2(uint a, uint b)
    {
        // SWAR per-byte average without overflow
        return (a & b) + (((a ^ b) & 0xFEFEFEFEu) >> 1);
    }

    internal static uint Select(uint left, uint top, uint topLeft)
    {
        var pa = 0;
        var pb = 0;
        for (var i = 0; i < 4; i++)
        {
            var shift = i * 8;
            var t = (int)((top >> shift) & 0xFF);
            var l = (int)((left >> shift) & 0xFF);
            var tl = (int)((topLeft >> shift) & 0xFF);
            pa += Math.Abs(t - tl);
            pb += Math.Abs(l - tl);
        }

        return pa < pb ? left : top;
    }

    internal static uint ClampAddSubtractFull(uint left, uint top, uint topLeft)
    {
        uint result = 0;
        for (var i = 0; i < 4; i++)
        {
            var shift = i * 8;
            var l = (int)((left >> shift) & 0xFF);
            var t = (int)((top >> shift) & 0xFF);
            var tl = (int)((topLeft >> shift) & 0xFF);
            result |= (uint)Math.Clamp(l + t - tl, 0, 255) << shift;
        }

        return result;
    }

    internal static uint ClampAddSubtractHalf(uint average, uint topLeft)
    {
        uint result = 0;
        for (var i = 0; i < 4; i++)
        {
            var shift = i * 8;
            var avg = (int)((average >> shift) & 0xFF);
            var tl = (int)((topLeft >> shift) & 0xFF);
            result |= (uint)Math.Clamp(avg + (avg - tl) / 2, 0, 255) << shift;
        }

        return result;
    }

    internal static uint ReadPixelAsUint(ReadOnlySpan<byte> pixels, int offset)
    {
        return BinaryPrimitives.ReadUInt32BigEndian(pixels.Slice(offset, 4));
    }
}
}

// Core/VP8L/Transforms/SubImageGrid.cs
namespace SaturdayTrick.Decoding.Core.VP8L.Transforms
{
internal readonly struct SubImageGrid
{
    private readonly int _sizeBits;
    private readonly byte[] _data;
    private readonly int _subWidth;

    public SubImageGrid(int sizeBits, byte[] data, int subWidth)
    {
        _sizeBits = sizeBits;
        _data = data;
        _subWidth = subWidth;
    }

    public int GetBlockOffset(int x, int y)
    {
        var blockX = x >> _sizeBits;
        var blockY = y >> _sizeBits;
        return (blockY * _subWidth + blockX) * 4;
    }

    public ReadOnlySpan<byte> Data => _data;
}
}

// Core/VP8L/Transforms/SubtractGreenTransform.cs
namespace SaturdayTrick.Decoding.Core.VP8L.Transforms
{
internal sealed class SubtractGreenTransform : IVP8LTransform
{
    public void Reverse(Span<byte> pixels, int width, int height)
    {
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                var offset = (y * width + x) * 4;
                var green = pixels[offset + 2];

                pixels[offset + 1] = (byte)(pixels[offset + 1] + green);
                pixels[offset + 3] = (byte)(pixels[offset + 3] + green);
            }
        }
    }

    public void Apply(Span<byte> pixels, int width, int height)
    {
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                var offset = (y * width + x) * 4;
                var green = pixels[offset + 2];

                pixels[offset + 1] = (byte)(pixels[offset + 1] - green);
                pixels[offset + 3] = (byte)(pixels[offset + 3] - green);
            }
        }
    }
}
}

// Core/VP8L/VP8LBitReader.cs
namespace SaturdayTrick.Decoding.Core.VP8L
{
internal ref struct VP8LBitReader
{
    private readonly ReadOnlySpan<byte> _data;
    private int _bytePosition;
    private ulong _accumulator;
    private int _bitsInAccumulator;

    public VP8LBitReader(ReadOnlySpan<byte> data)
    {
        _data = data;
    }

    public VP8LBitReader(ReadOnlySpan<byte> data, int bitOffset)
    {
        _data = data;
        _bytePosition = bitOffset / 8;
        var bitsToSkip = bitOffset % 8;
        if (bitsToSkip > 0)
        {
            EnsureBits(bitsToSkip);
            _accumulator >>= bitsToSkip;
            _bitsInAccumulator -= bitsToSkip;
        }
    }

    public int BitsConsumed => (_bytePosition * 8) - _bitsInAccumulator;

    public uint ReadBits(int count)
    {
        EnsureBits(count);
        if (_bitsInAccumulator < count)
            throw new WebPFormatException("VP8L bitstream truncated");

        var value = (uint)(_accumulator & ((1UL << count) - 1));
        _accumulator >>= count;
        _bitsInAccumulator -= count;
        return value;
    }

    public bool ReadBit()
    {
        return ReadBits(1) != 0;
    }

    /// <summary>
    /// Returns up to <paramref name="count"/> bits without consuming them. Fewer may
    /// be available at the end of the stream, where the missing high bits read as zero:
    /// a Huffman code can be shorter than the table's maximum code length, so running
    /// out here is not an error. <see cref="AdvanceBits"/> detects real truncation.
    /// </summary>
    public uint PeekBits(int count)
    {
        EnsureBits(count);
        return (uint)(_accumulator & ((1UL << count) - 1));
    }

    public void AdvanceBits(int count)
    {
        if (count > _bitsInAccumulator)
            throw new WebPFormatException("VP8L bitstream truncated");

        _accumulator >>= count;
        _bitsInAccumulator -= count;
    }

    private void EnsureBits(int count)
    {
        while (_bitsInAccumulator < count && _bytePosition < _data.Length)
        {
            _accumulator |= (ulong)_data[_bytePosition++] << _bitsInAccumulator;
            _bitsInAccumulator += 8;
        }
    }
}
}

// Core/VP8L/VP8LConstants.cs
namespace SaturdayTrick.Decoding.Core.VP8L
{
internal static class VP8LConstants
{
    public const int MaxHuffmanCodeLength = 15;

    public const int MaxCodeLengthCodes = 19;

    public const int HuffmanCodesPerMetaGroup = 5;

    public const int NumLiteralCodes = 256;

    public const int GreenAlphabetBase = 256;
    public const int LengthPrefixCodes = 24;
    public const int RedAlphabetSize = 256;
    public const int BlueAlphabetSize = 256;
    public const int AlphaAlphabetSize = 256;
    public const int DistanceAlphabetSize = 40;

    public static ReadOnlySpan<int> CodeLengthCodeOrder => CachedCodeLengthCodeOrder;
    private static readonly int[] CachedCodeLengthCodeOrder =
    [17, 18, 0, 1, 2, 3, 4, 5, 16, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15];

    // 2D distance map from the VP8L spec (120 entries).
    // Derived from libwebp's kCodeToPlane: dy = byte >> 4, dx = 8 - (byte & 0xf).
    // Raw distance code d (1..120) maps to index d-1.
    // Pixel distance = DistanceMapDy[d-1] * imageWidth + DistanceMapDx[d-1].
    public static ReadOnlySpan<sbyte> DistanceMapDx => CachedDistanceMapDx;
    private static readonly sbyte[] CachedDistanceMapDx =
    [
         0,  1,  1, -1,  0,  2,  1, -1,  2, -2,
         2, -2,  0,  3,  1, -1,  3, -3,  2, -2,
         3, -3,  0,  4,  1, -1,  4, -4,  3, -3,
         2, -2,  4, -4,  0,  3, -3,  4, -4,  5,
         1, -1,  5, -5,  2, -2,  5, -5,  4, -4,
         3, -3,  5, -5,  0,  6,  1, -1,  6, -6,
         2, -2,  6, -6,  4, -4,  5, -5,  3, -3,
         6, -6,  0,  7,  1, -1,  5, -5,  7, -7,
         4, -4,  6, -6,  2, -2,  7, -7,  3, -3,
         7, -7,  5, -5,  6, -6,  8,  4, -4,  7,
        -7,  8,  8,  6, -6,  8,  5, -5,  7, -7,
         8,  6, -6,  7, -7,  8,  7, -7,  8,  8
    ];

    public static ReadOnlySpan<sbyte> DistanceMapDy => CachedDistanceMapDy;
    private static readonly sbyte[] CachedDistanceMapDy =
    [
         1,  0,  1,  1,  2,  0,  2,  2,  1,  1,
         2,  2,  3,  0,  3,  3,  1,  1,  3,  3,
         2,  2,  4,  0,  4,  4,  1,  1,  3,  3,
         4,  4,  2,  2,  5,  4,  4,  3,  3,  0,
         5,  5,  1,  1,  5,  5,  2,  2,  4,  4,
         5,  5,  3,  3,  6,  0,  6,  6,  1,  1,
         6,  6,  2,  2,  5,  5,  4,  4,  6,  6,
         3,  3,  7,  0,  7,  7,  5,  5,  1,  1,
         6,  6,  4,  4,  7,  7,  2,  2,  7,  7,
         3,  3,  6,  6,  5,  5,  0,  7,  7,  4,
         4,  1,  2,  6,  6,  3,  7,  7,  5,  5,
         4,  7,  7,  6,  6,  5,  7,  7,  6,  7
    ];
}
}

// Core/VP8L/VP8LDecoder.cs
namespace SaturdayTrick.Decoding.Core.VP8L
{
internal static class VP8LDecoder
{
    public static VP8LHeader ReadHeader(ReadOnlySpan<byte> chunkData)
    {
        return new VP8LReader(chunkData).ReadSignatureAndDimensions();
    }

    public static void DecodeRgbaInto(ReadOnlySpan<byte> chunkData, Span<byte> rgba)
    {
        var reader = new VP8LReader(chunkData);
        var header = reader.ReadSignatureAndDimensions();

        var expectedSize = header.Width * header.Height * 4;
        if (rgba.Length < expectedSize)
            throw new ArgumentException(
                $"Buffer too small: need {expectedSize} bytes, got {rgba.Length}", nameof(rgba));

        DecodeImageStream(ref reader, chunkData, header.Width, header.Height, rgba);
        ConvertArgbToRgba(rgba[..expectedSize]);
    }

    /// <summary>
    /// Decodes a headerless image stream, as stored in an ALPH chunk, and copies its green
    /// channel, which holds the data, to <paramref name="plane"/>.
    /// </summary>
    public static void DecodeGreenPlane(
        ReadOnlySpan<byte> stream, int width, int height, Span<byte> plane)
    {
        var argb = new byte[width * height * 4];
        var reader = new VP8LReader(stream);
        DecodeImageStream(ref reader, stream, width, height, argb);

        for (var i = 0; i < plane.Length; i++)
            plane[i] = argb[i * 4 + 2];
    }

    private static void DecodeImageStream(
        ref VP8LReader reader, ReadOnlySpan<byte> data, int width, int height, Span<byte> argb)
    {
        var packedWidth = width;
        var transforms = reader.ReadTransforms(ref packedWidth, height);
        var colorCacheSize = reader.ReadColorCache();
        var metaHuffman = reader.ReadMetaHuffman(packedWidth, height, colorCacheSize);

        var bitReader = new VP8LBitReader(data, reader.BitsConsumed);
        VP8LPixelDecoder.DecodePixels(
            ref bitReader, metaHuffman, packedWidth, height, colorCacheSize, argb);

        // Apply inverse transforms in reverse order (last parsed = first applied).
        var currentWidth = packedWidth;
        for (var i = transforms.Count - 1; i >= 0; i--)
        {
            transforms[i].Reverse(argb, currentWidth, height);
            currentWidth = transforms[i].ReverseWidth(currentWidth);
        }
    }

    private static void ConvertArgbToRgba(Span<byte> pixels)
    {
        for (var offset = 0; offset < pixels.Length; offset += 4)
        {
            var alpha = pixels[offset];
            pixels[offset] = pixels[offset + 1];
            pixels[offset + 1] = pixels[offset + 2];
            pixels[offset + 2] = pixels[offset + 3];
            pixels[offset + 3] = alpha;
        }
    }
}
}

// Core/VP8L/VP8LHeader.cs
namespace SaturdayTrick.Decoding.Core.VP8L
{
internal readonly struct VP8LHeader
{
    public readonly int Width;
    public readonly int Height;
    public readonly bool HasAlpha;
    public VP8LHeader(int Width, int Height, bool HasAlpha) { this.Width = Width; this.Height = Height; this.HasAlpha = HasAlpha; }
}
}

// Core/VP8L/VP8LPixelDecoder.cs
namespace SaturdayTrick.Decoding.Core.VP8L
{
internal static class VP8LPixelDecoder
{
    public static void DecodePixels(
        ref VP8LBitReader bitReader,
        MetaHuffmanInfo metaHuffman,
        int width, int height,
        int colorCacheSize,
        Span<byte> buffer)
    {
        var colorCacheBits = 0;
        uint[]? colorCache = null;
        if (colorCacheSize > 0)
        {
            colorCache = new uint[colorCacheSize];
            colorCacheBits = BitOperations.Log2((uint)colorCacheSize);
        }

        var tables = metaHuffman.Tables;
        var totalPixels = width * height;
        var pixelIndex = 0;

        while (pixelIndex < totalPixels)
        {
            var tableOffset = metaHuffman.GetTableOffset(
                pixelIndex % width, pixelIndex / width);

            var greenSymbol = tables[tableOffset + 0].ReadSymbol(ref bitReader);

            if (greenSymbol < VP8LConstants.NumLiteralCodes)
            {
                // Literal pixel
                var red = (byte)tables[tableOffset + 1].ReadSymbol(ref bitReader);
                var blue = (byte)tables[tableOffset + 2].ReadSymbol(ref bitReader);
                var alpha = (byte)tables[tableOffset + 3].ReadSymbol(ref bitReader);

                var offset = pixelIndex * 4;
                buffer[offset + 0] = alpha;
                buffer[offset + 1] = red;
                buffer[offset + 2] = (byte)greenSymbol;
                buffer[offset + 3] = blue;

                if (colorCache != null)
                    UpdateColorCache(buffer, offset, colorCache, colorCacheBits);

                pixelIndex++;
            }
            else if (greenSymbol < VP8LConstants.NumLiteralCodes + VP8LConstants.LengthPrefixCodes)
            {
                // Backward reference — uses the starting pixel's group
                var lengthCode = greenSymbol - VP8LConstants.NumLiteralCodes;
                var length = DecodePrefixCode(lengthCode, ref bitReader);

                var distanceCode = tables[tableOffset + 4].ReadSymbol(ref bitReader);
                var rawDistance = DecodePrefixCode(distanceCode, ref bitReader);
                var pixelDistance = MapDistance(rawDistance, width);

                if (length > totalPixels - pixelIndex) throw new WebPFormatException("VP8L copy exceeds image");
                if (pixelDistance > pixelIndex)
                    throw new WebPFormatException(
                        "VP8L backward reference points before image start");

                var srcOffset = (pixelIndex - pixelDistance) * 4;
                var dstOffset = pixelIndex * 4;
                for (var i = 0; i < length; i++)
                {
                    buffer[dstOffset + 0] = buffer[srcOffset + 0];
                    buffer[dstOffset + 1] = buffer[srcOffset + 1];
                    buffer[dstOffset + 2] = buffer[srcOffset + 2];
                    buffer[dstOffset + 3] = buffer[srcOffset + 3];

                    if (colorCache != null)
                        UpdateColorCache(buffer, dstOffset, colorCache, colorCacheBits);

                    srcOffset += 4;
                    dstOffset += 4;
                    pixelIndex++;
                }
            }
            else
            {
                // Color cache lookup
                if (colorCache == null)
                    throw new WebPFormatException(
                        "VP8L color cache reference but no color cache");

                var cacheIndex = greenSymbol - VP8LConstants.NumLiteralCodes
                               - VP8LConstants.LengthPrefixCodes;
                if (cacheIndex >= colorCacheSize)
                    throw new WebPFormatException(
                        "VP8L color cache index out of range");

                var argb = colorCache[cacheIndex];
                var offset = pixelIndex * 4;
                buffer[offset + 0] = (byte)(argb >> 24);
                buffer[offset + 1] = (byte)(argb >> 16);
                buffer[offset + 2] = (byte)(argb >> 8);
                buffer[offset + 3] = (byte)(argb);

                pixelIndex++;
            }
        }
    }

    private static void UpdateColorCache(
        ReadOnlySpan<byte> buffer, int offset,
        uint[] colorCache, int colorCacheBits)
    {
        var argb = ((uint)buffer[offset] << 24)
                 | ((uint)buffer[offset + 1] << 16)
                 | ((uint)buffer[offset + 2] << 8)
                 | buffer[offset + 3];
        colorCache[ColorCacheHash(argb, colorCacheBits)] = argb;
    }

    internal static int DecodePrefixCode(int code, ref VP8LBitReader reader)
    {
        if (code < 4)
            return code + 1;

        var extraBits = (code - 2) >> 1;
        var baseValue = ((2 + (code & 1)) << extraBits) + 1;
        return baseValue + (int)reader.ReadBits(extraBits);
    }

    internal static int MapDistance(int rawDistance, int width)
    {
        if (rawDistance > 120)
            return rawDistance - 120;

        var dx = VP8LConstants.DistanceMapDx[rawDistance - 1];
        var dy = VP8LConstants.DistanceMapDy[rawDistance - 1];
        var pixelDistance = dy * width + dx;
        return pixelDistance < 1 ? 1 : pixelDistance;
    }

    internal static int ColorCacheHash(uint argb, int bits)
    {
        return (int)((0x1E35A7BDu * argb) >> (32 - bits));
    }
}
}

// Core/VP8L/VP8LReader.cs
namespace SaturdayTrick.Decoding.Core.VP8L
{
internal ref struct VP8LReader
{
    private VP8LBitReader _bitReader;

    public VP8LReader(ReadOnlySpan<byte> data)
    {
        _bitReader = new VP8LBitReader(data);
    }

    public int BitsConsumed => _bitReader.BitsConsumed;

    public VP8LHeader ReadSignatureAndDimensions()
    {
        var signature = (byte)_bitReader.ReadBits(8);
        if (signature != 0x2F)
            throw new WebPFormatException("invalid VP8L signature");

        var bits = _bitReader.ReadBits(32);
        var width = (int)(bits & 0x3FFF) + 1;
        var height = (int)((bits >> 14) & 0x3FFF) + 1;
        var hasAlpha = ((bits >> 28) & 0x1) != 0;
        var version = (int)((bits >> 29) & 0x7);
        if (version != 0)
            throw new WebPFormatException("unsupported VP8L version");

        return new VP8LHeader(width, height, hasAlpha);
    }

    public List<IVP8LTransform> ReadTransforms(ref int width, int height)
    {
        var transforms = new List<IVP8LTransform>();
        int seen = 0;

        while (_bitReader.ReadBit())
        {
            var type = (VP8LTransformType)_bitReader.ReadBits(2);

            if ((seen & (1 << (int)type)) != 0) throw new WebPFormatException("duplicate VP8L transform");
            seen |= 1 << (int)type;
            switch (type)
            {
                case VP8LTransformType.Predictor:
                    transforms.Add(ReadPredictorTransform(width, height));
                    break;
                case VP8LTransformType.Color:
                    transforms.Add(ReadColorTransform(width, height));
                    break;
                case VP8LTransformType.SubtractGreen:
                    transforms.Add(new SubtractGreenTransform());
                    break;
                case VP8LTransformType.ColorIndexing:
                {
                    var colorTableSize = (int)_bitReader.ReadBits(8) + 1;
                    var colorTableData = ReadEntropyCodedImage(colorTableSize, 1);
                    ColorIndexingTransform.DeltaDecodeColorTable(colorTableData, colorTableSize);

                    var bitsPerPixel = ColorIndexingTransform.ComputeBitsPerPixel(colorTableSize);
                    var originalWidth = width;
                    var packedWidth = ColorIndexingTransform.ComputePackedWidth(width, bitsPerPixel);

                    transforms.Add(new ColorIndexingTransform(
                        colorTableData, colorTableSize, bitsPerPixel, originalWidth, packedWidth));

                    width = packedWidth;
                    break;
                }
                default:
                    throw new WebPFormatException("invalid VP8L transform type");
            }
        }

        return transforms;
    }

    public int ReadColorCache()
    {
        if (!_bitReader.ReadBit())
            return 0;

        var colorCacheBits = (int)_bitReader.ReadBits(4);
        if (colorCacheBits is < 1 or > 11)
            throw new WebPFormatException("invalid color cache bits");

        return 1 << colorCacheBits;
    }

    public MetaHuffmanInfo ReadMetaHuffman(int width, int height, int colorCacheSize)
    {
        if (!_bitReader.ReadBit())
        {
            // Single group — no entropy image.
            var tables = ReadHuffmanTableGroup(colorCacheSize);
            return new MetaHuffmanInfo(tables);
        }

        // Meta-Huffman present: decode the entropy image.
        var prefixBits = (int)_bitReader.ReadBits(3) + 2;
        var blockSize = 1 << prefixBits;
        var subWidth = (width + blockSize - 1) / blockSize;
        var subHeight = (height + blockSize - 1) / blockSize;

        var entropyImageData = ReadEntropyCodedImage(subWidth, subHeight);

        // Scan the red and green channels to find the number of groups.
        var maxGroupIndex = 0;
        var totalBlocks = subWidth * subHeight;
        for (var i = 0; i < totalBlocks; i++)
        {
            var groupIndex = MetaHuffmanInfo.ReadGroupIndex(entropyImageData, i * 4);
            if (groupIndex > maxGroupIndex)
                maxGroupIndex = groupIndex;
        }

        var numGroups = maxGroupIndex + 1;
        if (numGroups > 1024) throw new WebPFormatException("VP8L group limit exceeded");
        int entries = 0;

        // Read numGroups groups of 5 Huffman tables each, into a flat array.
        var allTables = new HuffmanTable[numGroups * VP8LConstants.HuffmanCodesPerMetaGroup];
        for (var g = 0; g < numGroups; g++)
        {
            var group = ReadHuffmanTableGroup(colorCacheSize);
            foreach (var t in group) entries += t.EntryCount;
            if (entries > 8388608) throw new WebPFormatException("VP8L code table limit exceeded");
            var offset = g * VP8LConstants.HuffmanCodesPerMetaGroup;
            for (var j = 0; j < VP8LConstants.HuffmanCodesPerMetaGroup; j++)
                allTables[offset + j] = group[j];
        }

        return new MetaHuffmanInfo(entropyImageData, prefixBits, subWidth, allTables, numGroups);
    }

    public HuffmanTable[] ReadHuffmanTableGroup(int colorCacheSize)
    {
        var greenAlphabetSize = VP8LConstants.GreenAlphabetBase
                                + VP8LConstants.LengthPrefixCodes
                                + colorCacheSize;
        int[] alphabetSizes =
        [
            greenAlphabetSize,
            VP8LConstants.RedAlphabetSize,
            VP8LConstants.BlueAlphabetSize,
            VP8LConstants.AlphaAlphabetSize,
            VP8LConstants.DistanceAlphabetSize
        ];

        var tables = new HuffmanTable[VP8LConstants.HuffmanCodesPerMetaGroup];
        for (var i = 0; i < VP8LConstants.HuffmanCodesPerMetaGroup; i++)
            tables[i] = ReadHuffmanTable(alphabetSizes[i]);

        return tables;
    }

    private HuffmanTable ReadHuffmanTable(int alphabetSize)
    {
        var isSimple = _bitReader.ReadBit();
        return isSimple
            ? HuffmanTable.ReadSimpleCode(ref _bitReader, alphabetSize)
            : HuffmanTable.ReadNormalCode(ref _bitReader, alphabetSize);
    }

    private SubImageGrid ReadSubImageGrid(int width, int height)
    {
        var sizeBits = (int)_bitReader.ReadBits(3) + 2;
        var blockSize = 1 << sizeBits;
        var subWidth = (width + blockSize - 1) / blockSize;
        var subHeight = (height + blockSize - 1) / blockSize;

        var subImageData = ReadEntropyCodedImage(subWidth, subHeight);
        return new SubImageGrid(sizeBits, subImageData, subWidth);
    }

    private PredictorTransform ReadPredictorTransform(int width, int height)
    {
        return new PredictorTransform(ReadSubImageGrid(width, height));
    }

    private ColorTransform ReadColorTransform(int width, int height)
    {
        return new ColorTransform(ReadSubImageGrid(width, height));
    }

    private byte[] ReadEntropyCodedImage(int width, int height)
    {
        // Only the main ARGB image can carry a meta prefix image. Sub-images use a
        // single Huffman group and have no meta prefix bit in the stream.
        var colorCacheSize = ReadColorCache();
        var metaHuffman = new MetaHuffmanInfo(ReadHuffmanTableGroup(colorCacheSize));

        var buffer = new byte[width * height * 4];
        VP8LPixelDecoder.DecodePixels(
            ref _bitReader, metaHuffman, width, height, colorCacheSize, buffer);

        return buffer;
    }
}
}

// Core/VP8L/VP8LTransformType.cs
namespace SaturdayTrick.Decoding.Core.VP8L
{
internal enum VP8LTransformType
{
    Predictor = 0,
    Color = 1,
    SubtractGreen = 2,
    ColorIndexing = 3
}
}

// Core/WebPContainer.cs
namespace SaturdayTrick.Decoding.Core
{
/// <summary>
/// The chunks of a WebP file. See RFC 9649 sections 2.5 to 2.7.
/// </summary>
internal ref struct WebPContainer
{
    private const int ChunkHeaderSize = 8;
    private const int VP8XPayloadSize = 10;
    private const byte AlphaFlag = 0x10;
    private const byte AnimationFlag = 0x02;

    public ReadOnlySpan<byte> ImageChunk { get; private set; }
    public ReadOnlySpan<byte> AlphaChunk { get; private set; }
    public ReadOnlySpan<byte> IccProfile { get; private set; }
    public ReadOnlySpan<byte> Exif { get; private set; }
    public ReadOnlySpan<byte> Xmp { get; private set; }

    /// <summary>
    /// Whether the file has an ALPH chunk. <see cref="AlphaChunk"/> alone cannot tell, as an
    /// empty chunk is present but invalid.
    /// </summary>
    public bool HasAlphaChunk { get; private set; }

    public bool IsLossless { get; private set; }
    public bool IsExtended { get; private set; }
    public bool IsAnimated { get; private set; }
    public bool HasAlpha { get; private set; }
    public int CanvasWidth { get; private set; }
    public int CanvasHeight { get; private set; }

    /// <summary>
    /// Parses the container. With <paramref name="headersOnly"/>, parsing stops at the image
    /// chunk, whose payload may be cut short, so metadata after it is not read.
    /// Animated files stop at the VP8X chunk, leaving <see cref="ImageChunk"/> empty.
    /// </summary>
    public static WebPContainer Parse(ReadOnlySpan<byte> data, bool headersOnly)
    {
        var fileHeader = new WebPImageReader(data);
        fileHeader.ReadRiffMagic();
        var fileSize = fileHeader.ReadFileSize();
        fileHeader.ReadWebPMagic();

        if (fileSize < 4)
            throw new WebPFormatException("invalid RIFF size");

        // The RIFF size excludes the 'WEBP' FourCC. Anything past it is ignored.
        var available = fileHeader.Remaining;
        var chunksLength = (int)Math.Min(fileSize - 4, (uint)available.Length);
        var reader = new WebPImageReader(available[..chunksLength]);

        var container = new WebPContainer();
        var chunkId = reader.ReadBytes(4);
        var chunkSize = reader.ReadUInt32LE();

        if (IsBitstream(chunkId))
        {
            container.IsLossless = chunkId.SequenceEqual(WebPMagic.Bytes1);
            container.ImageChunk = ReadPayload(ref reader, chunkSize, allowTruncated: headersOnly);
            return container;
        }

        if (!chunkId.SequenceEqual(WebPMagic.Bytes2))
            throw new WebPFormatException("unsupported chunk type");

        container.ReadExtendedHeader(ref reader, chunkSize);
        if (!container.IsAnimated)
            container.ReadExtendedChunks(ref reader, headersOnly);

        return container;
    }

    private void ReadExtendedHeader(scoped ref WebPImageReader reader, uint chunkSize)
    {
        if (chunkSize < VP8XPayloadSize)
            throw new WebPFormatException("VP8X chunk too small");

        var flags = reader.ReadBytes(4)[0]; // Three reserved bytes follow the flags.
        CanvasWidth = (int)reader.ReadUInt24LE() + 1;
        CanvasHeight = (int)reader.ReadUInt24LE() + 1;

        IsExtended = true;
        HasAlpha = (flags & AlphaFlag) != 0;
        IsAnimated = (flags & AnimationFlag) != 0;

        // Future versions may extend this chunk, and unknown fields must be ignored.
        ReadPayload(ref reader, chunkSize - VP8XPayloadSize, allowTruncated: false);
    }

    private void ReadExtendedChunks(scoped ref WebPImageReader reader, bool headersOnly)
    {
        var hasImage = false;

        while (reader.Remaining.Length >= ChunkHeaderSize)
        {
            var chunkId = reader.ReadBytes(4);
            var chunkSize = reader.ReadUInt32LE();

            var stopAtImage = headersOnly && IsBitstream(chunkId);
            var payload = ReadPayload(ref reader, chunkSize, allowTruncated: stopAtImage);

            if (IsBitstream(chunkId))
            {
                // A still image has one frame. Any further bitstream is ignored.
                if (!hasImage)
                {
                    hasImage = true;
                    IsLossless = chunkId.SequenceEqual(WebPMagic.Bytes1);
                    ImageChunk = payload;
                }

                if (stopAtImage)
                    return;
            }
            else if (chunkId.SequenceEqual(WebPMagic.Bytes3))
            {
                if (hasImage)
                    throw new WebPFormatException("ICCP chunk after image data");

                if (IccProfile.IsEmpty)
                    IccProfile = payload;
            }
            else if (chunkId.SequenceEqual(WebPMagic.Bytes4))
            {
                if (hasImage)
                    throw new WebPFormatException("ALPH chunk after image data");

                // The last ALPH chunk wins, unlike ICCP, EXIF and XMP, to match libwebp.
                HasAlpha = true;
                HasAlphaChunk = true;
                AlphaChunk = payload;
            }
            else if (chunkId.SequenceEqual(WebPMagic.Bytes5))
            {
                if (Exif.IsEmpty)
                    Exif = payload;
            }
            else if (chunkId.SequenceEqual(WebPMagic.Bytes6))
            {
                if (Xmp.IsEmpty)
                    Xmp = payload;
            }

            // All other chunks are unknown chunks, which readers should ignore.
        }

        if (!hasImage)
            throw new WebPFormatException("extended file has no image data");
    }

    internal static bool IsBitstream(ReadOnlySpan<byte> chunkId)
    {
        return chunkId.SequenceEqual(WebPMagic.Bytes7) || chunkId.SequenceEqual(WebPMagic.Bytes1);
    }

    private static ReadOnlySpan<byte> ReadPayload(
        scoped ref WebPImageReader reader, uint size, bool allowTruncated)
    {
        var available = reader.Remaining.Length;
        if (size > (uint)available)
        {
            if (!allowTruncated)
                throw new WebPFormatException("chunk extends past end of file");

            return reader.ReadBytes(available);
        }

        var payload = reader.ReadBytes((int)size);

        // Odd-sized chunks are padded. Some writers omit the padding on the last chunk.
        if ((size & 1) != 0 && reader.Remaining.Length > 0)
            reader.ReadBytes(1);

        return payload;
    }
}
}

// Core/WebPImageReader.cs
namespace SaturdayTrick.Decoding.Core
{
internal ref struct WebPImageReader
{
    private readonly ReadOnlySpan<byte> _buffer;

    private int _position;

    public WebPImageReader(ReadOnlySpan<byte> buffer)
    {
        _buffer = buffer;
    }

    public void ReadRiffMagic()
    {
        if (!ReadBytes(4).SequenceEqual(WebPMagic.Bytes8))
            throw new WebPFormatException("missing RIFF header");
    }

    public uint ReadFileSize()
    {
        return ReadUInt32LE();
    }

    public void ReadWebPMagic()
    {
        if (!ReadBytes(4).SequenceEqual(WebPMagic.Bytes9))
            throw new WebPFormatException("missing WEBP magic");
    }

    public ReadOnlySpan<byte> ReadBytes(int count)
    {
        EnsureAvailable(count);
        var slice = _buffer.Slice(_position, count);
        _position += count;
        return slice;
    }

    public uint ReadUInt32LE()
    {
        EnsureAvailable(4);
        var value = BinaryPrimitives.ReadUInt32LittleEndian(_buffer.Slice(_position, 4));
        _position += 4;
        return value;
    }

    public ushort ReadUInt16LE()
    {
        EnsureAvailable(2);
        var value = BinaryPrimitives.ReadUInt16LittleEndian(_buffer.Slice(_position, 2));
        _position += 2;
        return value;
    }

    public uint ReadUInt24LE()
    {
        EnsureAvailable(3);
        var b0 = _buffer[_position];
        var b1 = _buffer[_position + 1];
        var b2 = _buffer[_position + 2];
        _position += 3;
        return (uint)(b0 | (b1 << 8) | (b2 << 16));
    }

    private readonly void EnsureAvailable(int count)
    {
        if (_buffer.Length - _position < count)
            throw new WebPFormatException("file is truncated");
    }

    public int Position => _position;
    public ReadOnlySpan<byte> Remaining => _buffer[_position..];
}
}

// Api/Exceptions/WebPException.cs
namespace SaturdayTrick.Decoding.Api.Exceptions
{
internal abstract class WebPException(string message) : Exception(message);
}

// Api/Exceptions/WebPFormatException.cs
namespace SaturdayTrick.Decoding.Api.Exceptions
{
internal sealed class WebPFormatException(string message)
    : WebPException($"Invalid WebP file format: {message}")
{

}
}

#nullable restore

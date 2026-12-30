using Microsoft.Extensions.Logging;
using PdfPixel.Color.ColorSpace;
using PdfPixel.Geometry;
using PdfPixel.Imaging;
using PdfPixel.Imaging.Decoding;
using PdfPixel.Imaging.Processing;
using PdfPixel.Memory;
using PdfPixel.Png;
using System;
using System.Collections.Generic;
using System.IO;

namespace PdfPixel.Canvas.Imaging;

/// <summary>
/// Decodes the pixels of a PNG file as they are stored, row by row, at the full size. The pixels of a palette with
/// transparent entries are an 8-bit index and the alpha of its entry.
/// </summary>
internal sealed class PdfCanvasPngDecoder : PdfRowImageDecoder
{
    private const int BitsPerByte = 8;
    private const int IndexedPixelLength = 2;

    private readonly PngImageInfo _info;
    private readonly PdfMemoryBlockStream _file;
    private readonly PdfImageSampleInfo _samples;
    private readonly byte[]? _paletteAlpha;
    private readonly PngAllocator _allocator;
    private PngRowReader? _rows;

    /// <summary>
    /// Initializes a decoder of the PNG file in <paramref name="file"/>.
    /// </summary>
    /// <param name="info">The image info read from the file.</param>
    /// <param name="file">The file, which the decoder does not own.</param>
    /// <param name="colorSpace">The color space of the pixels, Indexed when the file has a palette.</param>
    /// <param name="loggerFactory">The factory of the decoder's logger.</param>
    /// <param name="memoryPool">The pool decoded data is rented from.</param>
    /// <param name="imageCache">The cache the decoded tiles are kept in.</param>
    public PdfCanvasPngDecoder(
        PngImageInfo info,
        PdfMemoryBlockStream file,
        PdfColorSpaceConverter colorSpace,
        ILoggerFactory loggerFactory,
        PdfMemoryPool memoryPool,
        PdfImageCache imageCache)
        : base(info.Width, info.Height, GetBitsPerComponent(info), colorSpace, decode: null, loggerFactory, memoryPool, imageCache)
    {
        _info = info;
        _file = file;
        _allocator = new PngAllocator(memoryPool);

        if (HasPaletteAlpha(info))
        {
            _paletteAlpha = info.PaletteAlpha;
        }

        int channelCount = colorSpace.Components;

        if (_paletteAlpha != null || info.ColorType is PngColorType.GrayscaleAlpha or PngColorType.TruecolorAlpha)
        {
            AlphaChannel = channelCount;
            channelCount++;
        }

        _samples = new PdfImageSampleInfo(new PdfIntegerSize(Width, Height), descaleFactor: 1, BitsPerComponent, channelCount, colorSpace, decode: null);
    }

    /// <inheritdoc />
    protected override int? AlphaChannel { get; }

    /// <inheritdoc />
    public override void BeginRows(PdfImageSampleInfo samples, IReadOnlyList<PdfIntegerRectangle> regions, IPdfExecutionObserver? observer)
        => _rows = OpenRows();

    /// <inheritdoc />
    /// <remarks>
    /// The rows end where the data is damaged.
    /// </remarks>
    public override bool TryReadRow(in Span<byte> destination, IPdfExecutionObserver? observer)
    {
        if (_rows == null)
        {
            return false;
        }

        try
        {
            if (!_rows.TryReadRow(destination))
            {
                return false;
            }
        }
        catch (InvalidDataException exception)
        {
            Logger.LogWarning(exception, "The image data of a PNG file is damaged.");

            return false;
        }

        if (_paletteAlpha != null)
        {
            AppendPaletteAlpha(destination, _paletteAlpha);
        }

        return true;
    }

    /// <inheritdoc />
    public override void EndRows()
    {
        _rows?.Dispose();
        _rows = null;
    }

    /// <inheritdoc />
    protected override PdfImageSampleInfo SelectDecodedSamples(in PdfIntegerSize targetSize, IPdfExecutionObserver? observer) => _samples;

    /// <summary>
    /// Returns the reader of the rows from the first one, or <see langword="null"/> when the data is damaged at its start.
    /// </summary>
    private PngRowReader? OpenRows()
    {
        PngReadingParameters parameters = new() { Allocator = _allocator };

        try
        {
            _file.Position = 0;

            return new PngRowReader(_file, parameters);
        }
        catch (InvalidDataException exception)
        {
            Logger.LogWarning(exception, "The image data of a PNG file is damaged.");

            return null;
        }
    }

    /// <summary>
    /// Turns the packed indices at the start of <paramref name="row"/> into an index and an alpha byte per pixel, in
    /// place: from the last pixel to the first, no index is written over before it is read.
    /// </summary>
    private void AppendPaletteAlpha(in Span<byte> row, byte[] paletteAlpha)
    {
        int bitDepth = _info.BitDepth;
        int mask = (1 << bitDepth) - 1;

        for (int x = Width - 1; x >= 0; x--)
        {
            int bitOffset = x * bitDepth;
            int shift = BitsPerByte - bitDepth - (bitOffset % BitsPerByte);
            int index = (row[bitOffset / BitsPerByte] >> shift) & mask;

            row[x * IndexedPixelLength] = (byte)index;
            row[(x * IndexedPixelLength) + 1] = (index < paletteAlpha.Length) ? paletteAlpha[index] : byte.MaxValue;
        }
    }

    private static int GetBitsPerComponent(PngImageInfo info) => (HasPaletteAlpha(info)) ? BitsPerByte : info.BitDepth;

    private static bool HasPaletteAlpha(PngImageInfo info) => info.ColorType == PngColorType.IndexedColor && info.PaletteAlpha != null;

    private sealed class PngAllocator : IPngMemoryAllocator
    {
        private readonly PdfMemoryPool _pool;

        public PngAllocator(PdfMemoryPool pool) => _pool = pool;

        /// <inheritdoc />
        public IPngMemory Rent(int length) => new PngMemory(_pool.Rent(length, (int)PdfMemoryCategory.ImageDecoding));
    }

    private sealed class PngMemory : IPngMemory
    {
        private readonly PdfMemoryBlock _block;

        public PngMemory(in PdfMemoryBlock block) => _block = block;

        /// <inheritdoc />
        public ArraySegment<byte> Segment => _block.Segment;

        /// <inheritdoc />
        public int Length => _block.Length;

        /// <inheritdoc />
        public Span<byte> Span => _block.Span;

        public void Dispose() => _block.Dispose();
    }
}

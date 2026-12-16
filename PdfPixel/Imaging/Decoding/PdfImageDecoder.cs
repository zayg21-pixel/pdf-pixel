using Microsoft.Extensions.Logging;
using PdfPixel.Color;
using PdfPixel.Color.ColorSpace;
using PdfPixel.Color.Paint;
using PdfPixel.Geometry;
using PdfPixel.Imaging.Processing;
using PdfPixel.Memory;
using PdfPixel.Objects;
using System;
using System.Collections.Generic;
using System.Globalization;

namespace PdfPixel.Imaging.Decoding;

/// <summary>
/// Base class for PDF image decoders.
/// </summary>
internal abstract class PdfImageDecoder : IPdfImageDecoder
{
    private PdfMemoryBlock? _decodedStream;
    private PdfImageDecodeInfo? _selection;

    /// <summary>
    /// Initializes the base decoder of <paramref name="image"/>.
    /// </summary>
    /// <param name="image">The PDF image descriptor to decode.</param>
    protected PdfImageDecoder(PdfImage image)
    {
        Image = image ?? throw new ArgumentNullException(nameof(image));
        LoggerFactory = image.Document.LoggerFactory;
        Logger = LoggerFactory.CreateLogger(GetType());
    }

    /// <summary>
    /// Source PDF image to decode.
    /// </summary>
    public PdfImage Image { get; }

    /// <summary>
    /// The cache of the document the decoded data of the image is kept in.
    /// </summary>
    protected abstract PdfDecodedImageCache DecodedCache { get; }

    /// <inheritdoc />
    public PdfImageMaskKind MaskKind => Image.MaskKind;

    /// <inheritdoc />
    public bool HasImageMask => Image.HasImageMask;

    /// <inheritdoc />
    public virtual PdfRange[]? Decode => Image.Decode;

    /// <inheritdoc />
    public bool Interpolate => Image.Interpolate;

    /// <inheritdoc />
    public int[]? ColorKeyMask => Image.ColorKeyMask;

    /// <inheritdoc />
    public PdfColor? Matte => Image.SoftMask?.Matte;

    /// <summary>
    /// Logger instance for this decoder.
    /// </summary>
    protected ILogger Logger { get; }

    /// <summary>
    /// Logger factory instance.
    /// </summary>
    protected ILoggerFactory LoggerFactory { get; }

    /// <summary>
    /// Factory: create an appropriate image decoder for the given <see cref="PdfImage"/> based on its <see cref="PdfImage.Type"/>.
    /// Returns null for unsupported encodings.
    /// </summary>
    /// <param name="pdfImage">The image descriptor to decode.</param>
    /// <returns>A concrete <see cref="PdfImageDecoder"/> instance, or null if unsupported.</returns>
    public static PdfImageDecoder? GetDecoder(PdfImage pdfImage)
    {
        if (pdfImage == null)
        {
            throw new ArgumentNullException(nameof(pdfImage));
        }

        switch (pdfImage.Type)
        {
            case PdfImageType.Raw:
                return new RawImageDecoder(pdfImage);

            case PdfImageType.JPEG:
                return new JpegImageDecoder(pdfImage);

            case PdfImageType.JPEG2000:
                return new JpxImageDecoder(pdfImage);

            case PdfImageType.CCITT:
                return new CcittImageDecoder(pdfImage);

            case PdfImageType.JBIG2:
                return new Jbig2ImageDecoder(pdfImage);

            default:
                return null;
        }
    }

    /// <inheritdoc />
    public PdfImageDecodeInfo SelectSamples(in PdfIntegerSize targetSize, PdfRectangle? region, PdfImageCacheParameters cacheParameters, IPdfExecutionObserver? observer)
    {
        if (cacheParameters == null)
        {
            throw new ArgumentNullException(nameof(cacheParameters));
        }

        PdfImageDecodeInfo selection = SelectSamplesCore(targetSize, region, cacheParameters, observer);

        _selection = selection;

        return selection;
    }

    /// <inheritdoc />
    public IPdfImageRowReader CreateRowReader(
        bool readsAlpha,
        bool invertsSamples,
        in PdfIntegerRectangle window,
        IPdfExecutionObserver observer,
        PdfMemoryPool memoryPool,
        int memoryCategory)
    {
        if (observer == null)
        {
            throw new ArgumentNullException(nameof(observer));
        }

        if (memoryPool == null)
        {
            throw new ArgumentNullException(nameof(memoryPool));
        }

        return CreateRowReaderCore(GetSelectedSamples(readsAlpha), readsAlpha, invertsSamples, window, observer, memoryPool, memoryCategory);
    }

    /// <inheritdoc />
    public void ReleaseSamples(PdfImageCacheParameters cacheParameters)
    {
        if (cacheParameters == null)
        {
            throw new ArgumentNullException(nameof(cacheParameters));
        }

        DropSamples();
        _selection = null;
        _decodedStream?.Dispose();
        _decodedStream = null;

        if (cacheParameters.Mode == PdfImageCacheMode.Automatic)
        {
            DecodedCache.Trim(GetCacheCapacity(cacheParameters));
        }
    }

    /// <summary>
    /// Selects the samples read until the next selection, as <see cref="SelectSamples"/> describes.
    /// </summary>
    protected abstract PdfImageDecodeInfo SelectSamplesCore(in PdfIntegerSize targetSize, PdfRectangle? region, PdfImageCacheParameters cacheParameters, IPdfExecutionObserver? observer);

    /// <summary>
    /// Returns the reader of <paramref name="window"/> of the selected <paramref name="samples"/>, as
    /// <see cref="CreateRowReader"/> describes.
    /// </summary>
    protected abstract IPdfImageRowReader CreateRowReaderCore(
        PdfImageSampleInfo samples,
        bool readsAlpha,
        bool invertsSamples,
        in PdfIntegerRectangle window,
        IPdfExecutionObserver observer,
        PdfMemoryPool memoryPool,
        int memoryCategory);

    /// <summary>
    /// Drops the decoder's references to the selected samples, releasing them in the cache.
    /// </summary>
    protected virtual void DropSamples()
    {
    }

    /// <summary>
    /// Returns the bytes of decoded data <see cref="DecodedCache"/> keeps in <see cref="PdfImageCacheMode.Automatic"/>
    /// mode.
    /// </summary>
    /// <param name="cacheParameters">When the decoded data of the image is dropped.</param>
    protected abstract long GetCacheCapacity(PdfImageCacheParameters cacheParameters);

    /// <summary>
    /// Returns the image's decoded stream, rented from the memory pool until <see cref="ReleaseSamples"/>.
    /// </summary>
    protected ReadOnlyMemory<byte> GetDecodedStream(IPdfExecutionObserver? observer)
    {
        if (_decodedStream == null)
        {
            _decodedStream = Image.Stream.DecodeAsMemory((int)PdfMemoryCategory.ImageStreams, expectedLength: null, observer);
        }

        return _decodedStream.Value.Segment;
    }

    /// <summary>
    /// Returns the color space of the image's samples: its /ColorSpace, DeviceGray for an image mask, otherwise
    /// <paramref name="dataColorSpace"/>.
    /// </summary>
    /// <param name="dataColorSpace">
    /// The color space the image's data defines, or the device color space of its component count, or
    /// <see langword="null"/> when there is neither.
    /// </param>
    /// <exception cref="InvalidOperationException">The image has no color space.</exception>
    protected PdfColorSpaceConverter ResolveColorSpace(PdfColorSpaceConverter? dataColorSpace)
    {
        if (Image.ColorSpace != null)
        {
            return Image.ColorSpace;
        }

        if (Image.HasImageMask)
        {
            return PdfDeviceGrayColorSpaceConverter.Instance;
        }

        if (dataColorSpace == null)
        {
            throw new InvalidOperationException($"Image has no color space (Reference={Image.Reference}).");
        }

        return dataColorSpace;
    }

    /// <summary>
    /// Maps regions of the grid samples are decoded on at <paramref name="descaleFactor"/> onto the stored sample grid,
    /// widened by one decoded sample on each side.
    /// </summary>
    /// <param name="regions">Regions in decoded samples.</param>
    /// <param name="descaleFactor">Power-of-two reduction the samples are reconstructed at.</param>
    protected static List<PdfIntegerRectangle> MapRegionsToStoredGrid(IReadOnlyList<PdfIntegerRectangle> regions, int descaleFactor)
    {
        List<PdfIntegerRectangle> mappedRegions = new(regions.Count);

        for (int index = 0; index < regions.Count; index++)
        {
            PdfIntegerRectangle region = regions[index];

            mappedRegions.Add(new PdfIntegerRectangle(
                (region.Left - 1) * descaleFactor,
                (region.Top - 1) * descaleFactor,
                (region.Right + 1) * descaleFactor,
                (region.Bottom + 1) * descaleFactor));
        }

        return mappedRegions;
    }

    /// <summary>
    /// Returns the largest power-of-two reduction, up to <paramref name="maxDescaleFactor"/>, whose reconstruction
    /// still carries at least <paramref name="targetSize"/> samples per axis.
    /// </summary>
    protected static int SelectDescaleFactor(
        in PdfIntegerSize sampleSize,
        in PdfIntegerSize targetSize,
        PdfColorSpaceConverter colorSpaceConverter,
        int maxDescaleFactor)
    {
        // Indexed samples are palette indices; never reconstruct them at a reduced size.
        if (colorSpaceConverter is PdfIndexedColorSpaceConverter)
        {
            return 1;
        }

        int descaleFactor = 1;
        for (int candidate = 2; candidate <= maxDescaleFactor; candidate *= 2)
        {
            if (Descale(sampleSize.Width, candidate) < targetSize.Width
                || Descale(sampleSize.Height, candidate) < targetSize.Height)
            {
                break;
            }

            descaleFactor = candidate;
        }

        return descaleFactor;
    }

    /// <summary>
    /// Sample count left of <paramref name="sampleCount"/> after reducing by <paramref name="descaleFactor"/>.
    /// </summary>
    /// <param name="sampleCount">Stored sample count.</param>
    /// <param name="descaleFactor">Power-of-two reduction.</param>
    protected static int Descale(int sampleCount, int descaleFactor) => Math.Max(1, (sampleCount + descaleFactor - 1) / descaleFactor);

    /// <summary>
    /// Returns the selected alpha when <paramref name="readsAlpha"/> is set, otherwise the selected colors.
    /// </summary>
    private PdfImageSampleInfo GetSelectedSamples(bool readsAlpha)
    {
        if (_selection == null)
        {
            throw new InvalidOperationException("No samples are selected.");
        }

        if (!readsAlpha)
        {
            return _selection.Samples;
        }
        else if (_selection.Alpha == null)
        {
            throw new InvalidOperationException("The selected samples carry no alpha.");
        }
        else
        {
            return _selection.Alpha;
        }
    }

    /// <inheritdoc />
    public override string ToString()
        => $"{Image.Width.ToString(CultureInfo.InvariantCulture)}x{Image.Height.ToString(CultureInfo.InvariantCulture)}";
}

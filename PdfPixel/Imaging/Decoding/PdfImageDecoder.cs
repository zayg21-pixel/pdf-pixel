using Microsoft.Extensions.Logging;
using PdfPixel.Color.ColorSpace;
using PdfPixel.Geometry;
using PdfPixel.Imaging.Processing;
using PdfPixel.Memory;
using PdfPixel.Streams;
using System;
using System.Collections.Generic;

namespace PdfPixel.Imaging.Decoding;

/// <summary>
/// Decodes the samples of one image: selects the resolution they are read at and reads their rows.
/// </summary>
public abstract class PdfImageDecoder
{
    private PdfMemoryBlock? _decodedStream;
    private PdfImageDecodeInfo? _selection;

    /// <summary>
    /// Initializes the decoder of <paramref name="image"/>, its decoded data kept in <paramref name="decodedCache"/> and
    /// rented from <paramref name="memoryPool"/>.
    /// </summary>
    private protected PdfImageDecoder(IPdfImage image, ILoggerFactory loggerFactory, PdfMemoryPool memoryPool, PdfDecodedImageCache decodedCache)
    {
        Image = image;
        LoggerFactory = loggerFactory;
        MemoryPool = memoryPool;
        DecodedCache = decodedCache;
        Logger = loggerFactory.CreateLogger(GetType());
    }

    /// <summary>
    /// Gets the image decoded.
    /// </summary>
    protected IPdfImage Image { get; }

    /// <summary>
    /// Gets the cache the decoded data of the image is kept in.
    /// </summary>
    protected PdfDecodedImageCache DecodedCache { get; }

    /// <summary>
    /// Gets the pool decoded data is rented from.
    /// </summary>
    protected PdfMemoryPool MemoryPool { get; }

    /// <summary>
    /// Gets the logger of the decoder.
    /// </summary>
    protected ILogger Logger { get; }

    /// <summary>
    /// Gets the logger factory.
    /// </summary>
    protected ILoggerFactory LoggerFactory { get; }

    /// <summary>
    /// Selects the samples <see cref="CreateRowReader"/> reads until the next selection: the smallest resolution with
    /// at least <paramref name="targetSize"/> samples per axis, and the region decoded and cached. An image decoded row
    /// by row whose decoded samples exceed <see cref="PdfImageCacheParameters.RowStreamingThreshold"/> caches nothing:
    /// each reader reads its rows straight from the encoded data.
    /// </summary>
    /// <param name="targetSize">The fewest samples per axis the image is drawn with.</param>
    /// <param name="region">The part of the unit square the image occupies that is decoded and cached, first row at the top; <see langword="null"/> for all of it.</param>
    /// <param name="cacheParameters">How the decoded data of the image is cached.</param>
    /// <param name="observer">Observer notified on progress; may be null.</param>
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

    /// <summary>
    /// Returns the reader of <paramref name="window"/> of the selected samples, its row rented from
    /// <paramref name="memoryPool"/> in <paramref name="memoryCategory"/> until it is disposed.
    /// </summary>
    /// <param name="readsAlpha">Whether the selected alpha is read instead of the selected colors.</param>
    /// <param name="invertsSamples">Whether every bit read is complemented.</param>
    /// <param name="window">The columns and rows of samples read.</param>
    /// <param name="observer">Observer notified as samples are decoded, which can cancel it.</param>
    /// <param name="memoryPool">The pool the row is rented from.</param>
    /// <param name="memoryCategory">The category the row is rented in.</param>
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

    /// <summary>
    /// Releases the selected samples.
    /// </summary>
    public void ReleaseSamples()
    {
        DropSamples();
        _selection = null;
        _decodedStream?.Dispose();
        _decodedStream = null;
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
    /// Returns the decode parameters of the filter the samples are encoded with, or <see langword="null"/> when it has
    /// none or they are of another type.
    /// </summary>
    protected T? GetDecodeParameters<T>()
        where T : PdfDecodeParameters
    {
        PdfStreamFilter[] filters = Image.Stream.Filters;

        return filters[filters.Length - 1].GetParameters<T>();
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

        if (Image.MaskKind == PdfImageMaskKind.Stencil)
        {
            return PdfDeviceGrayColorSpaceConverter.Instance;
        }

        if (dataColorSpace == null)
        {
            throw new InvalidOperationException($"Image has no color space ({Image}).");
        }

        return dataColorSpace;
    }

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

    /// <summary>
    /// Returns whether every one of <paramref name="filters"/> is known, so that data encoded with them can be decoded.
    /// </summary>
    internal static bool SupportsFilters(PdfStreamFilter[] filters)
    {
        for (int index = 0; index < filters.Length; index++)
        {
            if (filters[index].Filter == PdfFilterType.Unknown)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// Returns the decoder of <paramref name="image"/> for the last filter of its stream, one of those
    /// <see cref="SupportsFilters"/> accepts.
    /// </summary>
    internal static PdfImageDecoder Create(IPdfImage image, ILoggerFactory loggerFactory, PdfMemoryPool memoryPool, PdfImageCache imageCache)
    {
        PdfStreamFilter[] filters = image.Stream.Filters;

        if (filters.Length == 0)
        {
            return new RawImageDecoder(image, loggerFactory, memoryPool, imageCache);
        }

        PdfFilterType imageFilter = filters[filters.Length - 1].Filter;

        switch (imageFilter)
        {
            case PdfFilterType.DCTDecode:
            {
                return new JpegImageDecoder(image, loggerFactory, memoryPool, imageCache);
            }
            case PdfFilterType.JPXDecode:
            {
                return new JpxImageDecoder(image, loggerFactory, memoryPool, imageCache);
            }
            case PdfFilterType.CCITTFaxDecode:
            {
                return new CcittImageDecoder(image, loggerFactory, memoryPool, imageCache);
            }
            case PdfFilterType.JBIG2Decode:
            {
                return new Jbig2ImageDecoder(image, loggerFactory, memoryPool, imageCache);
            }
            case PdfFilterType.FlateDecode:
            case PdfFilterType.LZWDecode:
            case PdfFilterType.ASCIIHexDecode:
            case PdfFilterType.ASCII85Decode:
            case PdfFilterType.RunLengthDecode:
            case PdfFilterType.Crypt:
            {
                return new RawImageDecoder(image, loggerFactory, memoryPool, imageCache);
            }
            default:
            {
                throw new NotSupportedException($"Image filter {imageFilter} is not supported.");
            }
        }
    }

    /// <summary>
    /// Maps regions of the grid samples are decoded on at <paramref name="descaleFactor"/> onto the stored sample grid,
    /// widened by one decoded sample on each side.
    /// </summary>
    /// <param name="regions">Regions in decoded samples.</param>
    /// <param name="descaleFactor">Power-of-two reduction the samples are reconstructed at.</param>
    private protected static List<PdfIntegerRectangle> MapRegionsToStoredGrid(IReadOnlyList<PdfIntegerRectangle> regions, int descaleFactor)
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
    private protected static int SelectDescaleFactor(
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
    private protected static int Descale(int sampleCount, int descaleFactor) => Math.Max(1, (sampleCount + descaleFactor - 1) / descaleFactor);

    /// <inheritdoc />
    public override string ToString() => $"{GetType().Name} {Image}";
}

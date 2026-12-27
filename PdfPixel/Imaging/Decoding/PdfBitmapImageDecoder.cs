using Microsoft.Extensions.Logging;
using PdfPixel.Color.ColorSpace;
using PdfPixel.Geometry;
using PdfPixel.Imaging.Processing;
using PdfPixel.Memory;
using PdfPixel.Objects;
using System;

namespace PdfPixel.Imaging.Decoding;

/// <summary>
/// A decoder producing its 1-component samples whole, at their stored size, kept in the image cache and read through a
/// <see cref="PdfImageBitmapRowReader"/>.
/// </summary>
internal abstract class PdfBitmapImageDecoder : PdfImageDecoder
{
    private PdfImageSampleInfo? _sampleInfo;
    private PdfMemoryBlock? _bitmap;

    protected PdfBitmapImageDecoder(
        int width,
        int height,
        int bitsPerComponent,
        PdfColorSpaceConverter? colorSpace,
        PdfRange[]? decode,
        ILoggerFactory loggerFactory,
        PdfMemoryPool memoryPool,
        PdfImageCache imageCache)
        : base(width, height, bitsPerComponent, colorSpace, decode, loggerFactory, memoryPool, imageCache.WholeImages)
    {
    }

    /// <summary>
    /// Gets whether the decoded bitmap holds every bit of the samples complemented.
    /// </summary>
    protected virtual bool IsBitmapComplemented => false;

    /// <inheritdoc />
    /// <remarks>
    /// The samples are decoded whole, whatever <paramref name="targetSize"/> and <paramref name="region"/> ask for.
    /// </remarks>
    protected sealed override PdfImageDecodeInfo SelectSamplesCore(in PdfIntegerSize targetSize, PdfRectangle? region, PdfImageCacheParameters cacheParameters, IPdfExecutionObserver? observer)
    {
        if (_sampleInfo == null)
        {
            PdfColorSpaceConverter colorSpace = ResolveColorSpace(PdfDeviceGrayColorSpaceConverter.Instance);

            _sampleInfo = new PdfImageSampleInfo(GetSampleSize(), descaleFactor: 1, BitsPerComponent, componentCount: 1, colorSpace, Decode);
        }

        if (_bitmap == null)
        {
            _bitmap = DecodedCache.AcquireDecoded(this, PdfImageCacheKey.WholeImage);
        }

        if (_bitmap == null)
        {
            PdfMemoryBlock bitmap = DecodeBitmap(_sampleInfo, observer);

            DecodedCache.PutDecoded(this, PdfImageCacheKey.WholeImage, bitmap, cacheParameters.WholeImageCacheCapacity);
            _bitmap = bitmap;
        }

        return new PdfImageDecodeInfo(_sampleInfo, null);
    }

    /// <inheritdoc />
    protected sealed override IPdfImageRowReader CreateRowReaderCore(
        PdfImageSampleInfo samples,
        bool readsAlpha,
        bool invertsSamples,
        in PdfIntegerRectangle window,
        IPdfExecutionObserver observer,
        PdfMemoryPool memoryPool,
        int memoryCategory)
    {
        if (_bitmap == null)
        {
            throw new InvalidOperationException("No samples are selected.");
        }

        bool complementsRows = invertsSamples != IsBitmapComplemented;

        return new PdfImageBitmapRowReader(_bitmap.Value.Segment, samples.GetRowStride(samples.Size.Width), samples, complementsRows, window, memoryPool, memoryCategory);
    }

    /// <inheritdoc />
    protected sealed override void DropSamples()
    {
        if (_bitmap != null)
        {
            DecodedCache.ReleaseDecoded(this, PdfImageCacheKey.WholeImage);
            _bitmap = null;
        }
    }

    /// <summary>
    /// Returns the number of samples per axis.
    /// </summary>
    protected abstract PdfIntegerSize GetSampleSize();

    /// <summary>
    /// Decodes every row of <paramref name="samples"/>, <see cref="PdfImageSampleInfo.GetRowStride"/> of their width
    /// bytes each, into a block rented from the memory pool in <see cref="PdfMemoryCategory.WholeImages"/>; rows that
    /// cannot be decoded are zero.
    /// </summary>
    protected abstract PdfMemoryBlock DecodeBitmap(PdfImageSampleInfo samples, IPdfExecutionObserver? observer);
}

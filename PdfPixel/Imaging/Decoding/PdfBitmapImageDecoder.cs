using PdfPixel.Color.ColorSpace;
using PdfPixel.Geometry;
using PdfPixel.Imaging.Processing;
using PdfPixel.Memory;
using System;

namespace PdfPixel.Imaging.Decoding;

/// <summary>
/// A decoder producing its 1-component samples whole, at their stored size, kept in the image cache and read through a
/// <see cref="PdfImageBitmapRowReader"/>.
/// </summary>
internal abstract class PdfBitmapImageDecoder : PdfImageDecoder
{
    private readonly PdfColorSpaceConverter _colorSpaceConverter;

    private PdfImageSampleInfo? _sampleInfo;
    private ReadOnlyMemory<byte>? _bitmap;

    protected PdfBitmapImageDecoder(PdfImage image)
        : base(image)
    {
        _colorSpaceConverter = image.ColorSpace
            ?? PdfColorSpaceResolver.ResolveDeviceConverter(PdfColorSpaceType.DeviceGray);
    }

    /// <inheritdoc />
    protected sealed override PdfDecodedImageCache DecodedCache => Image.Document.ImageCache.WholeImages;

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
            _sampleInfo = new PdfImageSampleInfo(GetSampleSize(), descaleFactor: 1, Image.BitsPerComponent, componentCount: 1, _colorSpaceConverter);
        }

        if (_bitmap == null)
        {
            _bitmap = DecodedCache.AcquireDecoded(Image, PdfImageCacheKey.WholeImage);
        }

        if (_bitmap == null)
        {
            PdfMemoryBlock bitmap = DecodeBitmap(_sampleInfo, observer);

            DecodedCache.PutDecoded(Image, PdfImageCacheKey.WholeImage, bitmap);
            _bitmap = bitmap.Memory;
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

        return new PdfImageBitmapRowReader(_bitmap.Value, samples.GetRowStride(samples.Size.Width), samples, complementsRows, window, memoryPool, memoryCategory);
    }

    /// <inheritdoc />
    protected sealed override void DropSamples()
    {
        if (_bitmap != null)
        {
            DecodedCache.ReleaseDecoded(Image, PdfImageCacheKey.WholeImage);
            _bitmap = null;
        }
    }

    /// <inheritdoc />
    protected sealed override long GetCacheCapacity(PdfImageCacheParameters cacheParameters) => cacheParameters.WholeImageCacheCapacity;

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

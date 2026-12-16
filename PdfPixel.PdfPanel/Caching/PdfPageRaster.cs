using PdfPixel.Imaging.Processing.Pipeline;
using PdfPixel.Memory;
using PdfPixel.PdfPanel.Rendering;
using System;

namespace PdfPixel.PdfPanel.Caching;

/// <summary>
/// Opaque 8-bit pixels on their way to the panel over a block of a <see cref="PdfMemoryPool"/>, returned to the pool
/// when disposed.
/// </summary>
internal sealed class PdfPageRaster : IDisposable
{
    private readonly PdfMemoryBlock _block;

    private PdfPageRaster(in PdfMemoryBlock block, PdfImageSamples samples)
    {
        _block = block;
        Samples = samples;
    }

    /// <summary>
    /// Gets the pixels, valid until the raster is disposed.
    /// </summary>
    public PdfImageSamples Samples { get; }

    /// <summary>
    /// Rents a raster of <paramref name="width"/> by <paramref name="height"/> pixels in
    /// <paramref name="channelOrder"/> from <paramref name="memoryPool"/> in <paramref name="category"/>; its pixels are
    /// undefined.
    /// </summary>
    public static PdfPageRaster Rent(PdfMemoryPool memoryPool, int width, int height, PdfPanelTileChannelOrder channelOrder, PdfPanelMemoryCategory category)
    {
        PdfMemoryBlock block = memoryPool.Rent(width * height * PdfPageRasterExtensions.RasterBytesPerPixel, (int)category);

        return new PdfPageRaster(block, PdfPageRasterExtensions.CreateOpaqueSamples(block.Segment, width, height, channelOrder));
    }

    /// <inheritdoc />
    public void Dispose() => _block.Dispose();
}

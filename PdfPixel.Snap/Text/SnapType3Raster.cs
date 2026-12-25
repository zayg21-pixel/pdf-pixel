using PdfPixel.Geometry;
using PdfPixel.Memory;
using System;

namespace PdfPixel.Snap.Text;

/// <summary>
/// The content of a colored Type 3 glyph composited as an isolated group, relative to the whole pixel its origin is
/// placed in.
/// </summary>
internal sealed class SnapType3Raster : IDisposable
{
    private readonly PdfMemoryBlock _block;

    public SnapType3Raster(in PdfMatrix placement, in PdfIntegerRectangle bounds, in PdfIntegerRectangle painted, in PdfMemoryBlock block)
    {
        Placement = placement;
        Bounds = bounds;
        Painted = painted;
        _block = block;
    }

    /// <summary>
    /// Gets the matrix from glyph space to device space the raster was drawn at, translated to the subpixel position
    /// within the whole pixel the glyph's origin is placed in.
    /// </summary>
    public PdfMatrix Placement { get; }

    /// <summary>
    /// Gets the pixels the samples cover.
    /// </summary>
    public PdfIntegerRectangle Bounds { get; }

    /// <summary>
    /// Gets the pixels the glyph's content painted, within <see cref="Bounds"/>.
    /// </summary>
    public PdfIntegerRectangle Painted { get; }

    /// <summary>
    /// Gets the samples, one row of <see cref="Bounds"/> after the other.
    /// </summary>
    public Memory<byte> Samples => _block.Segment;

    /// <summary>
    /// Gets the bytes the raster holds.
    /// </summary>
    public int Size => _block.Length;

    /// <inheritdoc />
    public void Dispose() => _block.Dispose();
}

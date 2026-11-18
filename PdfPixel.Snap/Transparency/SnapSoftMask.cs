using PdfPixel.Geometry;
using PdfPixel.Imaging.Processing.Pipeline;
using PdfPixel.Memory;
using System;
using System.Runtime.InteropServices;

namespace PdfPixel.Snap.Transparency;

/// <summary>
/// A graphics-state soft mask, drawn when it was set.
/// </summary>
internal sealed class SnapSoftMask : IPdfImageRowTarget, IDisposable
{
    private readonly PdfMemoryBlock _block;

    /// <summary>
    /// Initializes a mask whose values are rented from <paramref name="scratch"/>; they are undefined until written.
    /// </summary>
    public SnapSoftMask(in PdfIntegerRectangle bounds, float outsideValue, SnapScratchBuffer scratch)
    {
        if (scratch == null)
        {
            throw new ArgumentNullException(nameof(scratch));
        }

        Bounds = bounds;
        OutsideValue = outsideValue;
        int valueCount = Math.Max(0, bounds.Width) * Math.Max(0, bounds.Height);
        _block = scratch.MemoryPool.Rent(valueCount * sizeof(float), (int)PdfSnapMemoryCategory.SoftMasks);
    }

    public PdfIntegerRectangle Bounds { get; }

    /// <summary>
    /// Gets the mask value of every pixel of <see cref="Bounds"/>, row by row.
    /// </summary>
    public Span<float> Values => MemoryMarshal.Cast<byte, float>(_block.Memory.Span);

    /// <summary>
    /// Gets the mask value outside <see cref="Bounds"/>.
    /// </summary>
    public float OutsideValue { get; }

    /// <inheritdoc />
    public int RowBytes => Bounds.Width * sizeof(float);

    /// <inheritdoc />
    public Span<byte> GetRow(int rowIndex) => MemoryMarshal.AsBytes(Values.Slice(rowIndex * Bounds.Width, Bounds.Width));

    /// <inheritdoc />
    public void Dispose() => _block.Dispose();
}

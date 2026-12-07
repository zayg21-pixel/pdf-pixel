using PdfPixel.Geometry;
using System;
using System.Runtime.CompilerServices;

namespace PdfPixel.Snap.Transparency;

internal sealed partial class SnapLayer
{
    /// <summary>
    /// Returns the layer's premultiplied result with the initial backdrop factored out, valid until the next read from
    /// a layer sharing the same scratch buffer.
    /// </summary>
    public ReadOnlySpan<float> ReadRow(int y, int left, int count)
    {
        ReadOnlySpan<float> results = _pixels.Read(y, left, count);

        if (_backdropSource != null && _groupAlpha != null)
        {
            Span<float> backdrops = _scratch.GetBackdrops(count * _pixelStride);
            Span<float> values = _scratch.GetGroupResults(count * _pixelStride);

            ReadInitialBackdrop(y, left, backdrops);
            SnapGroupCompositing.FactorOutBackdrop(results, backdrops, AsFloats(_groupAlpha.Value, GetPixelIndex(left, y), count), values, _componentCount);

            return values;
        }
        else
        {
            return results;
        }
    }

    public ReadOnlySpan<float> ReadShapeRow(int y, int left, int count)
    {
        if (_groupShape == null)
        {
            throw new InvalidOperationException("The layer does not keep its group shape.");
        }

        return AsFloats(_groupShape.Value, GetPixelIndex(left, y), count);
    }

    /// <summary>
    /// Reads the layer's initial backdrop over a run: what its backdrop source painted within the backdrop bounds,
    /// transparent elsewhere.
    /// </summary>
    private void ReadInitialBackdrop(int y, int left, in Span<float> values)
    {
        int start = Math.Max(left, _backdropBounds.Left);
        int end = Math.Min(left + (values.Length / _pixelStride), _backdropBounds.Right);

        if (_backdropSource != null && y >= _backdropBounds.Top && y < _backdropBounds.Bottom && start < end)
        {
            int runStart = (start - left) * _pixelStride;
            int runEnd = (end - left) * _pixelStride;

            values.Slice(0, runStart).Clear();
            _backdropSource.CopyPaintedRun(y, start, values.Slice(runStart, runEnd - runStart));
            values.Slice(runEnd).Clear();
        }
        else
        {
            values.Clear();
        }
    }

    /// <summary>
    /// Copies the pixels of a run, those outside what is painted on the row as transparent.
    /// </summary>
    private void CopyPaintedRun(int y, int left, in Span<float> values)
    {
        PdfIntegerRectangle paintedRow = _paintedRows.GetRow(y);
        int start = Math.Max(left, paintedRow.Left);
        int end = Math.Min(left + (values.Length / _pixelStride), paintedRow.Right);

        if (paintedRow.IsEmpty || end <= start)
        {
            values.Clear();
        }
        else
        {
            int runStart = (start - left) * _pixelStride;
            int runEnd = (end - left) * _pixelStride;

            values.Slice(0, runStart).Clear();
            _pixels.Read(y, start, end - start).CopyTo(values.Slice(runStart, runEnd - runStart));
            values.Slice(runEnd).Clear();
        }
    }

#if !NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
#endif
    private void CopyInitialBackdrop()
    {
        for (int y = Bounds.Top; y < Bounds.Bottom; y++)
        {
            using SnapLayerRun run = _pixels.Overwrite(y, Bounds.Left, Bounds.Width);

            ReadInitialBackdrop(y, Bounds.Left, run.Values);
        }
    }
}

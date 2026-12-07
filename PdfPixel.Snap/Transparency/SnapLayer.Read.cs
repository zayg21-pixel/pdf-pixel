using PdfPixel.Geometry;
using PdfPixel.Memory;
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
        int firstPixel = GetPixelIndex(left, y);
        ReadOnlySpan<float> results = _pixels.Read(y, left, count);

        if (_backdrop != null && _groupAlpha != null)
        {
            ReadOnlySpan<float> backdrops = AsFloats(_backdrop.Value, firstPixel * _pixelStride, count * _pixelStride);
            Span<float> values = _scratch.GetGroupResults(count * _pixelStride);
            SnapGroupCompositing.FactorOutBackdrop(results, backdrops, AsFloats(_groupAlpha.Value, firstPixel, count), values, _componentCount);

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
    /// Reads the backdrop a child group starts from: what is painted so far or, in a knockout group, its own initial
    /// backdrop (11.4.6 NOTE 6); transparent outside the layer.
    /// </summary>
    public void ReadBackdropRow(int y, int left, in Span<float> values)
    {
        int start = Math.Max(left, Bounds.Left);
        int end = Math.Min(left + (values.Length / _pixelStride), Bounds.Right);

        if (y >= Bounds.Top && y < Bounds.Bottom && start < end)
        {
            int runStart = (start - left) * _pixelStride;
            int runEnd = (end - left) * _pixelStride;

            values.Slice(0, runStart).Clear();
            CopyBackdropRun(y, start, values.Slice(runStart, runEnd - runStart));
            values.Slice(runEnd).Clear();
        }
        else
        {
            values.Clear();
        }
    }

    private void CopyBackdropRun(int y, int left, in Span<float> values)
    {
        if (Knockout)
        {
            if (_backdrop != null)
            {
                AsFloats(_backdrop.Value, GetPixelIndex(left, y) * _pixelStride, values.Length).CopyTo(values);
            }
        }
        else
        {
            CopyPaintedRun(y, left, values);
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
    private void CopyInitialBackdrop(SnapLayer parent, in PdfMemoryBlock backdrop)
    {
        int rowLength = Bounds.Width * _pixelStride;
        int backdropStart = (_backdropBounds.Left - Bounds.Left) * _pixelStride;
        int backdropLength = _backdropBounds.Width * _pixelStride;

        for (int y = Bounds.Top; y < Bounds.Bottom; y++)
        {
            using SnapLayerRun run = _pixels.Overwrite(y, Bounds.Left, Bounds.Width);
            Span<float> results = run.Values;

            if (y < _backdropBounds.Top || y >= _backdropBounds.Bottom)
            {
                results.Clear();
            }
            else
            {
                results.Slice(0, backdropStart).Clear();
                parent.ReadBackdropRow(y, _backdropBounds.Left, results.Slice(backdropStart, backdropLength));
                results.Slice(backdropStart + backdropLength).Clear();
            }

            results.CopyTo(AsFloats(backdrop, GetPixelIndex(Bounds.Left, y) * _pixelStride, rowLength));
        }
    }
}

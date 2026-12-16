using PdfPixel.Color.Paint;
using PdfPixel.Geometry;
using PdfPixel.Memory;
using PdfPixel.Snap.Painting;
using PdfPixel.Snap.Rasterization;
using PdfPixel.Snap.Transparency;
using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace PdfPixel.Snap.Shading;

/// <summary>
/// Paints a row of a function-based shading, interpolated from the grid of colors it was sampled into.
/// </summary>
internal readonly struct SnapFunctionShadingPainter : ISnapRowPainter
{
    private readonly PdfSnapSurface _surface;
    private readonly PdfMemoryBlock _gridColors;
    private readonly int _width;
    private readonly int _height;
    private readonly PdfMatrix _deviceToGrid;
    private readonly SnapElement _element;

    /// <summary>
    /// Initializes a painter of the grid of <paramref name="width"/> by <paramref name="height"/> colors held as floats
    /// in <paramref name="gridColors"/>.
    /// </summary>
    public SnapFunctionShadingPainter(
        PdfSnapSurface surface,
        in PdfMemoryBlock gridColors,
        int width,
        int height,
        in PdfMatrix deviceToGrid,
        PdfPaint paint,
        ulong keptComponents)
    {
        _surface = surface;
        _gridColors = gridColors;
        _width = width;
        _height = height;
        _deviceToGrid = deviceToGrid;
        _element = new SnapElement(paint, paint.Alpha, keptComponents);
    }

    /// <inheritdoc />
#if !NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
#endif
    public void PaintRow(in SnapCoverageRow row)
    {
        int componentCount = _surface.ComponentCount;
        int start = row.Start;
        Span<float> colors = _surface.GetRowColors(row.End - start);
        PdfPoint rowStart = _deviceToGrid.MapPoint(new PdfPoint(start + 0.5f, row.Y + 0.5f));
        ref float gridColors = ref MemoryMarshal.GetReference(MemoryMarshal.Cast<byte, float>(_gridColors.Span));

        foreach (SnapCoverageRun run in row.Runs)
        {
            SnapRowValues coverage = row.GetCoverage(run);
            ref float shape = ref MemoryMarshal.GetReference(coverage.Values);
            int shapeStep = coverage.Step;
            int firstIndex = run.Left - start;
            ref float color = ref Unsafe.Add(ref MemoryMarshal.GetReference(colors), firstIndex * componentCount);

            for (int index = firstIndex; index < firstIndex + run.Count; index++)
            {
                if (shape > 0)
                {
                    PdfPoint gridPoint = new(rowStart.X + (index * _deviceToGrid.ScaleX), rowStart.Y + (index * _deviceToGrid.SkewY));
                    SampleBilinear(ref gridColors, gridPoint, componentCount, ref color);
                }

                shape = ref Unsafe.Add(ref shape, shapeStep);
                color = ref Unsafe.Add(ref color, componentCount);
            }
        }

        _surface.PaintRow(row, new SnapRowValues(colors, false), SnapRowValues.One, SnapRowValues.One, _element);
    }

#if NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
#else
    [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
#endif
    private void SampleBilinear(ref float gridColors, in PdfPoint point, int componentCount, ref float color)
    {
        float gridX = point.X - 0.5f;
        float gridY = point.Y - 0.5f;
        var left = (int)Math.Floor(gridX);
        var top = (int)Math.Floor(gridY);
        float horizontalWeight = gridX - left;
        float verticalWeight = gridY - top;
        ref float topLeft = ref Unsafe.Add(ref gridColors, GetCell(left, top) * componentCount);
        ref float topRight = ref Unsafe.Add(ref gridColors, GetCell(left + 1, top) * componentCount);
        ref float bottomLeft = ref Unsafe.Add(ref gridColors, GetCell(left, top + 1) * componentCount);
        ref float bottomRight = ref Unsafe.Add(ref gridColors, GetCell(left + 1, top + 1) * componentCount);

        for (int component = 0; component < componentCount; component++)
        {
            float topLeftValue = Unsafe.Add(ref topLeft, component);
            float bottomLeftValue = Unsafe.Add(ref bottomLeft, component);
            float upper = topLeftValue + ((Unsafe.Add(ref topRight, component) - topLeftValue) * horizontalWeight);
            float lower = bottomLeftValue + ((Unsafe.Add(ref bottomRight, component) - bottomLeftValue) * horizontalWeight);
            Unsafe.Add(ref color, component) = upper + ((lower - upper) * verticalWeight);
        }
    }

    private int GetCell(int column, int row)
    {
        int clampedColumn = Math.Max(0, Math.Min(_width - 1, column));
        int clampedRow = Math.Max(0, Math.Min(_height - 1, row));

        return (clampedRow * _width) + clampedColumn;
    }
}

using PdfPixel.Color.Paint;
using PdfPixel.Geometry;
using PdfPixel.Snap.Painting;
using PdfPixel.Snap.Rasterization;
using PdfPixel.Snap.Transparency;
using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace PdfPixel.Snap.Pattern;

/// <summary>
/// Paints a row of a tiling pattern from its rasterized window, each pixel taking the window pixel its center maps to,
/// composited like a group.
/// </summary>
internal readonly struct SnapTilingPeriodPainter : ISnapRowPainter
{
    private readonly PdfSnapSurface _surface;
    private readonly SnapTilingWindow _window;
    private readonly PdfMatrix _deviceToPattern;
    private readonly SnapElement _element;

    public SnapTilingPeriodPainter(PdfSnapSurface surface, SnapTilingWindow window, in PdfMatrix deviceToPattern, PdfPaint paint)
    {
        _surface = surface;
        _window = window;
        _deviceToPattern = deviceToPattern;
        _element = new SnapElement(paint, paint.Alpha, keptComponents: 0);
    }

    /// <inheritdoc />
#if !NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
#endif
    public void PaintRow(in SnapCoverageRow row)
    {
        int componentCount = _surface.ComponentCount;
        int start = row.Start;
        int count = row.End - start;
        Span<float> colors = _surface.GetRowColors(count);
        Span<float> objectShapes = _surface.GetRowObjectShapes(count);
        Span<float> alphas = _surface.GetRowAlphas(count);
        PdfPoint rowStart = _deviceToPattern.MapPoint(new PdfPoint(start + 0.5f, row.Y + 0.5f));
        var colorByteCount = (uint)(componentCount * sizeof(float));
        ref float windowColors = ref MemoryMarshal.GetReference(_window.Colors);
        ref float windowShapes = ref MemoryMarshal.GetReference(_window.Shapes);
        ref float windowAlphas = ref MemoryMarshal.GetReference(_window.Alphas);

        foreach (SnapCoverageRun run in row.Runs)
        {
            SnapRowValues coverage = row.GetCoverage(run);
            ref float shape = ref MemoryMarshal.GetReference(coverage.Values);
            int shapeStep = coverage.Step;
            int firstIndex = run.Left - start;
            ref float color = ref Unsafe.Add(ref MemoryMarshal.GetReference(colors), firstIndex * componentCount);
            ref float objectShape = ref Unsafe.Add(ref MemoryMarshal.GetReference(objectShapes), firstIndex);
            ref float alpha = ref Unsafe.Add(ref MemoryMarshal.GetReference(alphas), firstIndex);

            for (int index = firstIndex; index < firstIndex + run.Count; index++)
            {
                if (shape > 0)
                {
                    float patternX = rowStart.X + (index * _deviceToPattern.ScaleX);
                    float patternY = rowStart.Y + (index * _deviceToPattern.SkewY);
                    int windowPixel = _window.GetPixel(patternX, patternY);

                    Unsafe.CopyBlockUnaligned(ref Unsafe.As<float, byte>(ref color), ref Unsafe.As<float, byte>(ref Unsafe.Add(ref windowColors, windowPixel * componentCount)), colorByteCount);
                    objectShape = Unsafe.Add(ref windowShapes, windowPixel);
                    alpha = Unsafe.Add(ref windowAlphas, windowPixel);
                }
                else
                {
                    objectShape = 0;
                    alpha = 0;
                }

                shape = ref Unsafe.Add(ref shape, shapeStep);
                color = ref Unsafe.Add(ref color, componentCount);
                objectShape = ref Unsafe.Add(ref objectShape, 1);
                alpha = ref Unsafe.Add(ref alpha, 1);
            }
        }

        _surface.PaintRow(row, new SnapRowValues(colors, false), new SnapRowValues(objectShapes, false), new SnapRowValues(alphas, false), _element);
    }
}

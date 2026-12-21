using PdfPixel.Geometry;
using PdfPixel.Snap.Painting;
using PdfPixel.Snap.Rasterization;
using PdfPixel.Snap.Transparency;
using System;
using System.Runtime.CompilerServices;

namespace PdfPixel.Snap.Shading;

/// <summary>
/// Paints a row of a shading (ISO 32000-2 8.7.4.5): the shading's color where it is defined, otherwise the background
/// when it has one, both within its bounding box when it has one, and nothing elsewhere.
/// </summary>
internal readonly struct SnapShadingPainter<TSampler> : ISnapRowPainter
    where TSampler : ISnapShadingSampler
{
    private readonly SnapShadingArea _area;
    private readonly TSampler _sampler;

    /// <summary>
    /// Initializes a painter of the colors <paramref name="sampler"/> gives over <paramref name="area"/>.
    /// </summary>
    public SnapShadingPainter(in SnapShadingArea area, TSampler sampler)
    {
        _area = area;
        _sampler = sampler;
    }

    /// <inheritdoc />
#if !NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
#endif
    public void PaintRow(in SnapCoverageRow row)
    {
        SnapColumnSpan columns = GetColumns(row.Y);

        if (!columns.IsEmpty)
        {
            PdfSnapSurface surface = _area.Surface;
            float[]? background = _area.Background;
            int start = row.Start;
            int count = row.End - start;
            Span<float> colors = surface.GetRowColors(count);
            Span<float> shapes = surface.GetRowObjectShapes(count);

            shapes.Slice(0, count).Clear();
            _sampler.SampleRow(row, columns, colors, shapes);

            if (background != null)
            {
                FillBackground(row, columns, colors, shapes, background);
            }

            SnapRowValues shapeValues = new(shapes, false);

            surface.PaintRow(row, new SnapRowValues(colors, false), shapeValues, shapeValues, _area.Element);
        }
    }

    /// <summary>
    /// Returns the columns of row <paramref name="y"/> the shading can paint: those of the bounds, within the
    /// bounding box when it has one; none in a row outside them.
    /// </summary>
    private SnapColumnSpan GetColumns(int y)
    {
        SnapColumnSpan columns = default;
        PdfIntegerRectangle bounds = _area.Bounds;
        SnapShadingBox? box = _area.Box;

        if (y >= bounds.Top && y < bounds.Bottom)
        {
            columns = new SnapColumnSpan(bounds.Left, bounds.Right);

            if (box != null)
            {
                columns = SnapColumnSpan.Intersect(columns, box.Value.GetColumns(y));
            }
        }

        return columns;
    }

    /// <summary>
    /// Writes <paramref name="background"/> to the covered pixels within <paramref name="columns"/> the shading leaves
    /// undefined.
    /// </summary>
    private static void FillBackground(in SnapCoverageRow row, in SnapColumnSpan columns, in Span<float> colors, in Span<float> shapes, float[] background)
    {
        int start = row.Start;
        int componentCount = background.Length;

        foreach (SnapCoverageRun run in row.Runs)
        {
            int first = Math.Max(run.Left, columns.Left);
            int last = Math.Min(run.Left + run.Count, columns.Right);

            for (int index = first - start; index < last - start; index++)
            {
                if (shapes[index] == 0)
                {
                    shapes[index] = 1;
                    background.CopyTo(colors.Slice(index * componentCount, componentCount));
                }
            }
        }
    }
}

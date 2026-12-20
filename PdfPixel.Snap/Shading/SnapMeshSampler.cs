using PdfPixel.Geometry;
using PdfPixel.Snap.Rasterization;
using System;
using System.Runtime.CompilerServices;

namespace PdfPixel.Snap.Shading;

/// <summary>
/// Gives a mesh shading's color at each pixel a triangle claims, from the rows its triangles gather.
/// </summary>
internal readonly struct SnapMeshSampler : ISnapShadingSampler
{
    private readonly SnapMeshRows _rows;
    private readonly int _componentCount;

    public SnapMeshSampler(SnapMeshRows rows, int componentCount)
    {
        _rows = rows;
        _componentCount = componentCount;
    }

    /// <inheritdoc />
#if !NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
#endif
    public void SampleRow(in SnapCoverageRow row, in SnapColumnSpan columns, in Span<float> colors, in Span<float> shapes)
    {
        PdfIntegerRectangle bounds = _rows.Bounds;

        if (row.Y >= bounds.Top && row.Y < bounds.Bottom)
        {
            int start = row.Start;
            SnapColumnSpan meshColumns = SnapColumnSpan.Intersect(columns, new SnapColumnSpan(bounds.Left, bounds.Right));

            _rows.MoveToRow(row.Y);

            foreach (SnapCoverageRun run in row.Runs)
            {
                int first = Math.Max(run.Left, meshColumns.Left);
                int last = Math.Min(run.Left + run.Count, meshColumns.Right);

                if (first < last)
                {
                    int count = last - first;
                    int index = first - start;

                    _rows.GetShapes(first, count).CopyTo(shapes.Slice(index, count));
                    _rows.GetColors(first, count).CopyTo(colors.Slice(index * _componentCount, count * _componentCount));
                }
            }
        }
    }
}

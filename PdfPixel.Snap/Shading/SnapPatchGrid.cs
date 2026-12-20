using PdfPixel.Snap.Rasterization;
using System;
using System.Numerics;

namespace PdfPixel.Snap.Shading;

/// <summary>
/// The cells a patch is subdivided into along each of its parameters.
/// </summary>
internal readonly struct SnapPatchGrid
{
    public SnapPatchGrid(int uSubdivisions, int vSubdivisions)
    {
        USubdivisions = uSubdivisions;
        VSubdivisions = vSubdivisions;
    }

    /// <summary>
    /// Gets the cells along u.
    /// </summary>
    public int USubdivisions { get; }

    /// <summary>
    /// Gets the cells along v.
    /// </summary>
    public int VSubdivisions { get; }

    /// <summary>
    /// Returns the grid <paramref name="surface"/> is subdivided into. A cubic whose control polygon's second
    /// differences reach D strays at most 3·D / (4·n²) from its chords when split into n pieces, which sets the
    /// subdivisions along u (the rows) and v (the columns) against <see cref="PdfSnapGrid.FlatnessTolerance"/>. A cell
    /// split into two triangles strays at most a quarter of its twist: the surface's, up to 9 times the control net's
    /// largest mixed difference, and the corner values' c00 − c03 + c33 − c30 against
    /// <paramref name="valueTolerances"/>, over the cells, which raises both counts together. No axis is split finer
    /// than the pixels the patch spans.
    /// </summary>
    /// <param name="surface">The patch's surface on the device.</param>
    /// <param name="valueCorners">The corners p00, p03, p33 and p30 of each vertex value.</param>
    /// <param name="valueTolerances">The largest error of each vertex value.</param>
    public static SnapPatchGrid Create(in SnapPatchSurface surface, in ReadOnlySpan<Vector4> valueCorners, in ReadOnlySpan<float> valueTolerances)
    {
        float uSubdivisions = MathF.Max(1, MathF.Ceiling(MathF.Sqrt(3 * surface.UCurvature / (4 * PdfSnapGrid.FlatnessTolerance))));
        float vSubdivisions = MathF.Max(1, MathF.Ceiling(MathF.Sqrt(3 * surface.VCurvature / (4 * PdfSnapGrid.FlatnessTolerance))));
        float twistCells = MathF.Max(9 * surface.Twist / (4 * PdfSnapGrid.FlatnessTolerance), GetColorTwistCells(valueCorners, valueTolerances));

        if (uSubdivisions * vSubdivisions < twistCells)
        {
            float scale = MathF.Sqrt(twistCells / (uSubdivisions * vSubdivisions));
            uSubdivisions = MathF.Ceiling(uSubdivisions * scale);
            vSubdivisions = MathF.Ceiling(vSubdivisions * scale);
        }

        return new SnapPatchGrid(ClampSubdivisions(uSubdivisions, surface.PixelSpan), ClampSubdivisions(vSubdivisions, surface.PixelSpan));
    }

    /// <summary>
    /// Returns how many cells the twist of the corner values needs for the colors to stay within their tolerances.
    /// </summary>
    private static float GetColorTwistCells(in ReadOnlySpan<Vector4> valueCorners, in ReadOnlySpan<float> valueTolerances)
    {
        Vector4 twistSigns = new(1, -1, 1, -1);
        float cells = 0;

        for (int value = 0; value < valueCorners.Length; value++)
        {
            if (valueTolerances[value] > 0)
            {
                cells = MathF.Max(cells, MathF.Abs(Vector4.Dot(valueCorners[value], twistSigns)) / (4 * valueTolerances[value]));
            }
        }

        return cells;
    }

    /// <summary>
    /// Returns <paramref name="subdivisions"/> from 1 to <paramref name="pixelSpan"/>; 1 when either is not a number.
    /// </summary>
    private static int ClampSubdivisions(float subdivisions, float pixelSpan)
    {
        if (float.IsNaN(subdivisions) || float.IsNaN(pixelSpan))
        {
            return 1;
        }

        return (int)MathF.Max(1, MathF.Min(pixelSpan, subdivisions));
    }
}

using PdfPixel.Geometry;
using PdfPixel.Snap.Text;
using System;

namespace PdfPixel.Snap.Rasterization;

public static partial class PdfSnapGrid
{
    /// <summary>
    /// The subpixel positions per axis a glyph's origin is placed at.
    /// </summary>
    internal const int GlyphSubpixelSteps = 4;

    /// <summary>
    /// Returns where a glyph drawn through <paramref name="glyphToDevice"/> with its origin at device point
    /// <paramref name="origin"/> lands: its origin rounded to the nearest 1/<see cref="GlyphSubpixelSteps"/> pixel, or
    /// to the nearest whole pixel across a device axis the glyph's baseline runs along.
    /// </summary>
    internal static SnapGlyphPlacement GetGlyphPlacement(in PdfMatrix glyphToDevice, in PdfPoint origin)
    {
        int stepX = GetGlyphSubpixelStep(origin.X, wholePixel: GlyphSnapsToColumns(glyphToDevice));
        int stepY = GetGlyphSubpixelStep(origin.Y, wholePixel: GlyphSnapsToRows(glyphToDevice));
        int originX = FloorDivide(stepX, GlyphSubpixelSteps);
        int originY = FloorDivide(stepY, GlyphSubpixelSteps);
        int subpixelX = stepX - (originX * GlyphSubpixelSteps);
        int subpixelY = stepY - (originY * GlyphSubpixelSteps);

        PdfMatrix subpixelPlacement = new(
            glyphToDevice.ScaleX,
            glyphToDevice.SkewX,
            subpixelX / (float)GlyphSubpixelSteps,
            glyphToDevice.SkewY,
            glyphToDevice.ScaleY,
            subpixelY / (float)GlyphSubpixelSteps);

        return new SnapGlyphPlacement(originX, originY, subpixelPlacement);
    }

    /// <summary>
    /// Whether the glyph's baseline runs along device x through <paramref name="glyphToDevice"/>, so it is placed on a
    /// whole pixel row.
    /// </summary>
    private static bool GlyphSnapsToRows(in PdfMatrix glyphToDevice) => glyphToDevice.SkewY == 0 && glyphToDevice.ScaleX != 0;

    /// <summary>
    /// Whether the glyph's baseline runs along device y through <paramref name="glyphToDevice"/>, so it is placed on a
    /// whole pixel column.
    /// </summary>
    private static bool GlyphSnapsToColumns(in PdfMatrix glyphToDevice) => glyphToDevice.ScaleX == 0 && glyphToDevice.SkewY != 0;

    private static int FloorDivide(int value, int divisor) => (int)Math.Floor(value / (double)divisor);

    /// <summary>
    /// Returns <paramref name="coordinate"/> rounded to the nearest 1/<see cref="GlyphSubpixelSteps"/> pixel, or to the
    /// nearest whole pixel when <paramref name="wholePixel"/> is set, in subpixel steps.
    /// </summary>
    private static int GetGlyphSubpixelStep(float coordinate, bool wholePixel)
    {
        if (wholePixel)
        {
            return (int)Math.Floor(coordinate + 0.5f) * GlyphSubpixelSteps;
        }
        else
        {
            return (int)Math.Floor((coordinate * GlyphSubpixelSteps) + 0.5f);
        }
    }
}

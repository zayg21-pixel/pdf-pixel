using PdfPixel.Geometry;
using PdfPixel.Snap.Rasterization;
using System;

namespace PdfPixel.Snap.Text;

/// <summary>
/// Thickens a glyph outline by the stem darkening amount for its dominant stem widths at the size it is drawn, so
/// thin stems keep their weight at small sizes.
/// </summary>
internal static class SnapStemDarkening
{
    // Stem widths, in ems, assumed when a font declares no StdVW, and for horizontal stems by the font's contrast
    // (StdVW more than twice StdHW is high contrast).
    private const float DefaultVerticalStemWidth = 0.075f;
    private const float HighContrastHorizontalStemWidth = 0.075f;
    private const float LowContrastHorizontalStemWidth = 0.110f;

    private const float MinimumPixelsPerEm = 4f;

    // Adobe's darkening curve: total darkening, in pixels, by stem width, in pixels.
    // It holds CurveMaximum up to CurveStem1, falls to CurvePlateau at CurveStem2, holds it to CurveStem3, then falls
    // to zero at CurveStem4.
    private const float CurveStem1 = 0.5f;
    private const float CurveStem2 = 1f;
    private const float CurveStem3 = 1.667f;
    private const float CurveStem4 = 2.333f;
    private const float CurveMaximum = 0.4f;
    private const float CurvePlateau = 0.275f;
    private const float CurveFirstSlope = (CurvePlateau - CurveMaximum) / (CurveStem2 - CurveStem1);
    private const float CurveLastSlope = CurvePlateau / (CurveStem4 - CurveStem3);

    /// <summary>
    /// Returns <paramref name="outline"/>, in glyph space, thickened for drawing through
    /// <paramref name="glyphToDevice"/>, or <paramref name="outline"/> itself when nothing darkens.
    /// </summary>
    /// <param name="outline">The glyph outline, in ems.</param>
    /// <param name="glyphToDevice">The matrix from glyph space to device pixels.</param>
    /// <param name="verticalStemWidth">The font's StdVW, in ems, if it declares one.</param>
    /// <param name="horizontalStemWidth">The font's StdHW, in ems, if it declares one.</param>
    public static PdfPath Darken(PdfPath outline, in PdfMatrix glyphToDevice, float? verticalStemWidth, float? horizontalStemWidth)
    {
        PdfSize pixelsPerEm = PdfSnapGrid.GetDeviceAxisLengths(glyphToDevice);

        float stemX = DefaultVerticalStemWidth;

        if (verticalStemWidth > 0)
        {
            stemX = verticalStemWidth.Value;
        }

        float stemY = LowContrastHorizontalStemWidth;

        if (horizontalStemWidth > 0 && stemX > 2 * horizontalStemWidth.Value)
        {
            stemY = HighContrastHorizontalStemWidth;
        }

        float darkenX = GetDarkening(stemX, pixelsPerEm.Width);
        float darkenY = GetDarkening(stemY, pixelsPerEm.Height);

        if (darkenX == 0 && darkenY == 0)
        {
            return outline;
        }

        return outline
            .Embolden(darkenX, darkenY)
            .Transform(PdfMatrix.CreateTranslation(0, darkenY));
    }

    /// <summary>
    /// Returns the darkening of each side of a stem <paramref name="stemWidth"/> ems wide drawn at
    /// <paramref name="pixelsPerEm"/>, in ems.
    /// </summary>
    private static float GetDarkening(float stemWidth, float pixelsPerEm)
    {
        float clampedPixelsPerEm = Math.Max(pixelsPerEm, MinimumPixelsPerEm);
        float stemPixels = stemWidth * clampedPixelsPerEm;

        float falling = CurveMaximum + ((stemPixels - CurveStem1) * CurveFirstSlope);
        float tail = (CurveStem4 - stemPixels) * CurveLastSlope;
        float amountPixels = Math.Min(Math.Max(falling, CurvePlateau), tail);

        return Math.Max(0f, Math.Min(amountPixels, CurveMaximum)) * 0.5f / clampedPixelsPerEm;
    }
}

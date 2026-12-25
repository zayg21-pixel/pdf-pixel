using PdfPixel.Geometry;

namespace PdfPixel.Snap.Text;

/// <summary>
/// Where a glyph lands on the device pixel grid: the whole pixel its origin is placed in and the subpixel position
/// within it.
/// </summary>
internal readonly struct SnapGlyphPlacement
{
    public SnapGlyphPlacement(int originX, int originY, in PdfMatrix subpixelPlacement)
    {
        OriginX = originX;
        OriginY = originY;
        SubpixelPlacement = subpixelPlacement;
    }

    /// <summary>
    /// Gets the column of the whole pixel the glyph's origin is placed in.
    /// </summary>
    public int OriginX { get; }

    /// <summary>
    /// Gets the row of the whole pixel the glyph's origin is placed in.
    /// </summary>
    public int OriginY { get; }

    /// <summary>
    /// Gets the matrix from glyph space to device space, translated to the subpixel position within the whole pixel the
    /// glyph's origin is placed in.
    /// </summary>
    public PdfMatrix SubpixelPlacement { get; }

    /// <summary>
    /// Gets the position of the glyph's origin within the whole pixel it is placed in.
    /// </summary>
    public PdfPoint SubpixelPosition => new(SubpixelPlacement.TranslateX, SubpixelPlacement.TranslateY);

    /// <summary>
    /// Gets the matrix from glyph space to device space, the glyph's origin at its rounded device position.
    /// </summary>
    public PdfMatrix DevicePlacement
    {
        get
        {
            return new PdfMatrix(
                SubpixelPlacement.ScaleX,
                SubpixelPlacement.SkewX,
                SubpixelPlacement.TranslateX + OriginX,
                SubpixelPlacement.SkewY,
                SubpixelPlacement.ScaleY,
                SubpixelPlacement.TranslateY + OriginY);
        }
    }
}

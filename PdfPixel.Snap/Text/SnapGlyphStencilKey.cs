using PdfPixel.Fonts;
using PdfPixel.Geometry;
using System;
using System.Runtime.CompilerServices;

namespace PdfPixel.Snap.Text;

/// <summary>
/// What a glyph stencil is rasterized from: the glyph, its placement at a subpixel position and whether coverage is
/// antialiased.
/// </summary>
internal readonly struct SnapGlyphStencilKey : IEquatable<SnapGlyphStencilKey>
{
    public SnapGlyphStencilKey(IPdfTypeface typeface, ushort glyphId, in PdfMatrix placement, bool areaCoverage)
    {
        Typeface = typeface;
        GlyphId = glyphId;
        Placement = placement;
        AreaCoverage = areaCoverage;
    }

    public IPdfTypeface Typeface { get; }

    public ushort GlyphId { get; }

    /// <summary>
    /// Gets the matrix from glyph space to device space, translated to the subpixel position within the whole pixel the
    /// glyph's origin is placed in.
    /// </summary>
    public PdfMatrix Placement { get; }

    /// <summary>
    /// Gets whether the coverage is antialiased.
    /// </summary>
    public bool AreaCoverage { get; }

    /// <inheritdoc />
    public bool Equals(SnapGlyphStencilKey other)
    {
        return GlyphId == other.GlyphId
            && ReferenceEquals(Typeface, other.Typeface)
            && Placement == other.Placement
            && AreaCoverage == other.AreaCoverage;
    }

    /// <inheritdoc />
    public override bool Equals(object? obj) => obj is SnapGlyphStencilKey other && Equals(other);

    /// <inheritdoc />
    public override int GetHashCode()
    {
        return HashCode.Combine(
            RuntimeHelpers.GetHashCode(Typeface),
            GlyphId,
            Placement.ScaleY,
            Placement.TranslateX,
            Placement.TranslateY);
    }
}

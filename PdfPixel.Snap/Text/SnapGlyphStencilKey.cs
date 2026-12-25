using PdfPixel.Fonts;
using PdfPixel.Geometry;
using System;
using System.Runtime.CompilerServices;

namespace PdfPixel.Snap.Text;

/// <summary>
/// What a glyph stencil is kept under: the glyph, its subpixel position and whether coverage is antialiased.
/// </summary>
internal readonly struct SnapGlyphStencilKey : IEquatable<SnapGlyphStencilKey>
{
    public SnapGlyphStencilKey(IPdfTypeface typeface, ushort glyphId, in PdfPoint subpixelPosition, bool areaCoverage)
    {
        Typeface = typeface;
        GlyphId = glyphId;
        SubpixelPosition = subpixelPosition;
        AreaCoverage = areaCoverage;
    }

    public IPdfTypeface Typeface { get; }

    public ushort GlyphId { get; }

    /// <summary>
    /// Gets the position of the glyph's origin within the whole pixel it is placed in.
    /// </summary>
    public PdfPoint SubpixelPosition { get; }

    /// <summary>
    /// Gets whether the coverage is antialiased.
    /// </summary>
    public bool AreaCoverage { get; }

    /// <inheritdoc />
    public bool Equals(SnapGlyphStencilKey other)
    {
        return GlyphId == other.GlyphId
            && ReferenceEquals(Typeface, other.Typeface)
            && SubpixelPosition == other.SubpixelPosition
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
            SubpixelPosition.X,
            SubpixelPosition.Y);
    }
}

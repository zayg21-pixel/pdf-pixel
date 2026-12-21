using PdfPixel.Commands;
using PdfPixel.Geometry;
using System;
using System.Runtime.CompilerServices;

namespace PdfPixel.Snap.Text;

/// <summary>
/// What the stencil of an uncolored Type 3 glyph is rasterized from: the recording of its glyph description, its
/// placement at a subpixel position and whether coverage is antialiased.
/// </summary>
internal readonly struct SnapType3StencilKey : IEquatable<SnapType3StencilKey>
{
    public SnapType3StencilKey(PdfCommandRecorder recording, in PdfMatrix placement, bool areaCoverage)
    {
        Recording = recording;
        Placement = placement;
        AreaCoverage = areaCoverage;
    }

    public PdfCommandRecorder Recording { get; }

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
    public bool Equals(SnapType3StencilKey other)
    {
        return ReferenceEquals(Recording, other.Recording)
            && Placement == other.Placement
            && AreaCoverage == other.AreaCoverage;
    }

    /// <inheritdoc />
    public override bool Equals(object? obj) => obj is SnapType3StencilKey other && Equals(other);

    /// <inheritdoc />
    public override int GetHashCode()
    {
        return HashCode.Combine(
            RuntimeHelpers.GetHashCode(Recording),
            Placement.ScaleY,
            Placement.TranslateX,
            Placement.TranslateY);
    }
}

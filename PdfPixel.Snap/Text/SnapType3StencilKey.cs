using PdfPixel.Commands;
using PdfPixel.Geometry;
using System;
using System.Runtime.CompilerServices;

namespace PdfPixel.Snap.Text;

/// <summary>
/// What the stencil of an uncolored Type 3 glyph is kept under: the recording of its glyph description, its subpixel
/// position and whether coverage is antialiased.
/// </summary>
internal readonly struct SnapType3StencilKey : IEquatable<SnapType3StencilKey>
{
    public SnapType3StencilKey(PdfCommandRecorder recording, in PdfPoint subpixelPosition, bool areaCoverage)
    {
        Recording = recording;
        SubpixelPosition = subpixelPosition;
        AreaCoverage = areaCoverage;
    }

    public PdfCommandRecorder Recording { get; }

    /// <summary>
    /// Gets the position of the glyph's origin within the whole pixel it is placed in.
    /// </summary>
    public PdfPoint SubpixelPosition { get; }

    /// <summary>
    /// Gets whether the coverage is antialiased.
    /// </summary>
    public bool AreaCoverage { get; }

    /// <inheritdoc />
    public bool Equals(SnapType3StencilKey other)
    {
        return ReferenceEquals(Recording, other.Recording)
            && SubpixelPosition == other.SubpixelPosition
            && AreaCoverage == other.AreaCoverage;
    }

    /// <inheritdoc />
    public override bool Equals(object? obj) => obj is SnapType3StencilKey other && Equals(other);

    /// <inheritdoc />
    public override int GetHashCode()
    {
        return HashCode.Combine(
            RuntimeHelpers.GetHashCode(Recording),
            SubpixelPosition.X,
            SubpixelPosition.Y);
    }
}

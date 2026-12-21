using PdfPixel.Color.ColorSpace;
using PdfPixel.Commands;
using PdfPixel.Geometry;
using PdfPixel.Snap.Color;
using System;
using System.Runtime.CompilerServices;

namespace PdfPixel.Snap.Text;

/// <summary>
/// What the raster of a colored Type 3 glyph is drawn from: the recording of its glyph description, its placement at a
/// subpixel position, whether coverage is antialiased and the components of the layer it composites into.
/// </summary>
internal readonly struct SnapType3RasterKey : IEquatable<SnapType3RasterKey>
{
    public SnapType3RasterKey(
        PdfCommandRecorder recording,
        in PdfMatrix placement,
        bool areaCoverage,
        PdfColorSpaceConverter colorSpace,
        PdfDeviceColorMapping deviceColorMapping,
        SnapSpotColorants spotColorants)
    {
        Recording = recording;
        Placement = placement;
        AreaCoverage = areaCoverage;
        ColorSpace = colorSpace;
        DeviceColorMapping = deviceColorMapping;
        SpotColorants = spotColorants;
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

    /// <summary>
    /// Gets the blending color space of the layer the raster composites into.
    /// </summary>
    public PdfColorSpaceConverter ColorSpace { get; }

    /// <summary>
    /// Gets the color spaces device colors of <see cref="ColorSpace"/> are interpreted in.
    /// </summary>
    public PdfDeviceColorMapping DeviceColorMapping { get; }

    /// <summary>
    /// Gets the spot colorants the layer the raster composites into keeps.
    /// </summary>
    public SnapSpotColorants SpotColorants { get; }

    /// <inheritdoc />
    public bool Equals(SnapType3RasterKey other)
    {
        return ReferenceEquals(Recording, other.Recording)
            && Placement == other.Placement
            && AreaCoverage == other.AreaCoverage
            && ReferenceEquals(ColorSpace, other.ColorSpace)
            && DeviceColorMapping.Equals(other.DeviceColorMapping)
            && SpotColorants.Equals(other.SpotColorants);
    }

    /// <inheritdoc />
    public override bool Equals(object? obj) => obj is SnapType3RasterKey other && Equals(other);

    /// <inheritdoc />
    public override int GetHashCode()
    {
        return HashCode.Combine(
            RuntimeHelpers.GetHashCode(Recording),
            Placement.ScaleY,
            Placement.TranslateX,
            Placement.TranslateY,
            RuntimeHelpers.GetHashCode(ColorSpace));
    }
}

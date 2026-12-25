using PdfPixel.Color.ColorSpace;
using PdfPixel.Commands;
using PdfPixel.Geometry;
using PdfPixel.Snap.Color;
using System;
using System.Runtime.CompilerServices;

namespace PdfPixel.Snap.Text;

/// <summary>
/// What the raster of a colored Type 3 glyph is kept under: the recording of its glyph description, its subpixel
/// position, whether coverage is antialiased and the components of the layer it composites into.
/// </summary>
internal readonly struct SnapType3RasterKey : IEquatable<SnapType3RasterKey>
{
    public SnapType3RasterKey(
        PdfCommandRecorder recording,
        in PdfPoint subpixelPosition,
        bool areaCoverage,
        PdfColorSpaceConverter colorSpace,
        PdfDeviceColorMapping deviceColorMapping,
        SnapSpotColorants spotColorants)
    {
        Recording = recording;
        SubpixelPosition = subpixelPosition;
        AreaCoverage = areaCoverage;
        ColorSpace = colorSpace;
        DeviceColorMapping = deviceColorMapping;
        SpotColorants = spotColorants;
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
            && SubpixelPosition == other.SubpixelPosition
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
            SubpixelPosition.X,
            SubpixelPosition.Y,
            RuntimeHelpers.GetHashCode(ColorSpace));
    }
}

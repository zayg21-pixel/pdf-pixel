using PdfPixel.Color.ColorSpace;
using System;
using System.Runtime.CompilerServices;

namespace PdfPixel.Commands;

/// <summary>
/// A color space content paints spot colorants in, with the default color spaces its device color spaces map to where
/// it paints them.
/// </summary>
public sealed class PdfSpotColorSpace : IEquatable<PdfSpotColorSpace>
{
    internal PdfSpotColorSpace(PdfColorSpaceConverter colorSpace, PdfDeviceColorMapping deviceColorMapping)
    {
        ColorSpace = colorSpace;
        DeviceColorMapping = deviceColorMapping;
    }

    /// <summary>
    /// Gets the color space naming the spot colorants.
    /// </summary>
    public PdfColorSpaceConverter ColorSpace { get; }

    /// <summary>
    /// Gets the default color spaces the device color spaces of <see cref="ColorSpace"/> map to.
    /// </summary>
    public PdfDeviceColorMapping DeviceColorMapping { get; }

    /// <inheritdoc/>
    public bool Equals(PdfSpotColorSpace? other)
    {
        return other != null
            && ReferenceEquals(ColorSpace, other.ColorSpace)
            && DeviceColorMapping.Equals(other.DeviceColorMapping);
    }

    /// <inheritdoc/>
    public override bool Equals(object? obj) => Equals(obj as PdfSpotColorSpace);

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine(RuntimeHelpers.GetHashCode(ColorSpace), DeviceColorMapping);
}

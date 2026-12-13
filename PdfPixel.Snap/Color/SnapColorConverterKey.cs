using PdfPixel.Color;
using PdfPixel.Color.ColorSpace;
using PdfPixel.Rendering;
using System;
using System.Runtime.CompilerServices;

namespace PdfPixel.Snap.Color;

/// <summary>
/// Identifies a <see cref="SnapColorConverter"/>, comparing color spaces and transfer function by reference, the
/// mappings and spot colorants by content.
/// </summary>
internal readonly struct SnapColorConverterKey : IEquatable<SnapColorConverterKey>
{
    public SnapColorConverterKey(
        PdfColorSpaceConverter sourceColorSpace,
        PdfDeviceColorMapping sourceDeviceColorMapping,
        PdfRenderingIntent renderingIntent,
        bool useBlackPointCompensation,
        PdfTransferFunction? transferFunction,
        PdfColorSpaceConverter targetColorSpace,
        PdfDeviceColorMapping targetDeviceColorMapping,
        SnapSpotColorants spotColorants)
    {
        SourceColorSpace = sourceColorSpace;
        SourceDeviceColorMapping = sourceDeviceColorMapping;
        RenderingIntent = renderingIntent;
        UseBlackPointCompensation = useBlackPointCompensation;
        TransferFunction = transferFunction;
        TargetColorSpace = targetColorSpace;
        TargetDeviceColorMapping = targetDeviceColorMapping;
        SpotColorants = spotColorants;
    }

    public PdfColorSpaceConverter SourceColorSpace { get; }

    /// <summary>
    /// Gets the color spaces device colors of the source are interpreted in.
    /// </summary>
    public PdfDeviceColorMapping SourceDeviceColorMapping { get; }

    public PdfRenderingIntent RenderingIntent { get; }

    public bool UseBlackPointCompensation { get; }

    public PdfTransferFunction? TransferFunction { get; }

    public PdfColorSpaceConverter TargetColorSpace { get; }

    /// <summary>
    /// Gets the color spaces device colors of the target are interpreted in.
    /// </summary>
    public PdfDeviceColorMapping TargetDeviceColorMapping { get; }

    public SnapSpotColorants SpotColorants { get; }

    /// <inheritdoc />
    public bool Equals(SnapColorConverterKey other)
    {
        return ReferenceEquals(SourceColorSpace, other.SourceColorSpace)
            && SourceDeviceColorMapping.Equals(other.SourceDeviceColorMapping)
            && RenderingIntent == other.RenderingIntent
            && UseBlackPointCompensation == other.UseBlackPointCompensation
            && ReferenceEquals(TransferFunction, other.TransferFunction)
            && ReferenceEquals(TargetColorSpace, other.TargetColorSpace)
            && TargetDeviceColorMapping.Equals(other.TargetDeviceColorMapping)
            && SpotColorants.Equals(other.SpotColorants);
    }

    /// <inheritdoc />
    public override bool Equals(object? obj) => obj is SnapColorConverterKey other && Equals(other);

    /// <inheritdoc />
    public override int GetHashCode()
    {
        return HashCode.Combine(
            RuntimeHelpers.GetHashCode(SourceColorSpace),
            SourceDeviceColorMapping,
            RenderingIntent,
            UseBlackPointCompensation,
            RuntimeHelpers.GetHashCode(TransferFunction),
            RuntimeHelpers.GetHashCode(TargetColorSpace),
            TargetDeviceColorMapping,
            SpotColorants);
    }
}

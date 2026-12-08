using PdfPixel.Color;
using PdfPixel.Color.ColorSpace;
using PdfPixel.Rendering;
using System;
using System.Runtime.CompilerServices;

namespace PdfPixel.Snap.Color;

/// <summary>
/// Identifies a <see cref="SnapColorConverter"/>, comparing color spaces, transfer function and device profiles by
/// reference and spot colorants by content.
/// </summary>
internal readonly struct SnapColorConverterKey : IEquatable<SnapColorConverterKey>
{
    public SnapColorConverterKey(
        PdfColorSpaceConverter sourceColorSpace,
        PdfDeviceColorMapping deviceColorMapping,
        PdfRenderingIntent renderingIntent,
        bool useBlackPointCompensation,
        PdfTransferFunction? transferFunction,
        PdfColorSpaceConverter targetColorSpace,
        SnapSpotColorants spotColorants,
        PdfDeviceProfiles deviceProfiles)
    {
        SourceColorSpace = sourceColorSpace;
        DeviceColorMapping = deviceColorMapping;
        RenderingIntent = renderingIntent;
        UseBlackPointCompensation = useBlackPointCompensation;
        TransferFunction = transferFunction;
        TargetColorSpace = targetColorSpace;
        SpotColorants = spotColorants;
        DeviceProfiles = deviceProfiles;
    }

    public PdfColorSpaceConverter SourceColorSpace { get; }

    /// <summary>
    /// Gets the color spaces device colors are interpreted in.
    /// </summary>
    public PdfDeviceColorMapping DeviceColorMapping { get; }

    public PdfRenderingIntent RenderingIntent { get; }

    public bool UseBlackPointCompensation { get; }

    public PdfTransferFunction? TransferFunction { get; }

    public PdfColorSpaceConverter TargetColorSpace { get; }

    public SnapSpotColorants SpotColorants { get; }

    /// <summary>
    /// Gets the color spaces device colors mean when they are converted.
    /// </summary>
    public PdfDeviceProfiles DeviceProfiles { get; }

    /// <inheritdoc />
    public bool Equals(SnapColorConverterKey other)
    {
        return ReferenceEquals(SourceColorSpace, other.SourceColorSpace)
            && DeviceColorMapping.Equals(other.DeviceColorMapping)
            && RenderingIntent == other.RenderingIntent
            && UseBlackPointCompensation == other.UseBlackPointCompensation
            && ReferenceEquals(TransferFunction, other.TransferFunction)
            && ReferenceEquals(TargetColorSpace, other.TargetColorSpace)
            && SpotColorants.Equals(other.SpotColorants)
            && ReferenceEquals(DeviceProfiles, other.DeviceProfiles);
    }

    /// <inheritdoc />
    public override bool Equals(object? obj) => obj is SnapColorConverterKey other && Equals(other);

    /// <inheritdoc />
    public override int GetHashCode()
    {
        return HashCode.Combine(
            RuntimeHelpers.GetHashCode(SourceColorSpace),
            DeviceColorMapping,
            RenderingIntent,
            UseBlackPointCompensation,
            RuntimeHelpers.GetHashCode(TransferFunction),
            RuntimeHelpers.GetHashCode(TargetColorSpace),
            SpotColorants,
            RuntimeHelpers.GetHashCode(DeviceProfiles));
    }
}

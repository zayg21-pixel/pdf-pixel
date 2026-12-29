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
        SnapSpotColorants sourceSpotColorants,
        PdfRenderingIntent renderingIntent,
        bool useBlackPointCompensation,
        PdfTransferFunction? transferFunction,
        PdfColorSpaceConverter targetColorSpace,
        PdfDeviceColorMapping targetDeviceColorMapping,
        SnapSpotColorants targetSpotColorants,
        ulong hiddenComponents)
    {
        HiddenComponents = hiddenComponents;
        SourceColorSpace = sourceColorSpace;
        SourceDeviceColorMapping = sourceDeviceColorMapping;
        SourceSpotColorants = sourceSpotColorants;
        RenderingIntent = renderingIntent;
        UseBlackPointCompensation = useBlackPointCompensation;
        TransferFunction = transferFunction;
        TargetColorSpace = targetColorSpace;
        TargetDeviceColorMapping = targetDeviceColorMapping;
        TargetSpotColorants = targetSpotColorants;
    }

    public PdfColorSpaceConverter SourceColorSpace { get; }

    /// <summary>
    /// Gets the color spaces device colors of the source are interpreted in.
    /// </summary>
    public PdfDeviceColorMapping SourceDeviceColorMapping { get; }

    /// <summary>
    /// Gets the spot colorants the source carries after its process components.
    /// </summary>
    public SnapSpotColorants SourceSpotColorants { get; }

    public PdfRenderingIntent RenderingIntent { get; }

    public bool UseBlackPointCompensation { get; }

    public PdfTransferFunction? TransferFunction { get; }

    public PdfColorSpaceConverter TargetColorSpace { get; }

    /// <summary>
    /// Gets the color spaces device colors of the target are interpreted in.
    /// </summary>
    public PdfDeviceColorMapping TargetDeviceColorMapping { get; }

    /// <summary>
    /// Gets the spot colorants the target keeps after its process components.
    /// </summary>
    public SnapSpotColorants TargetSpotColorants { get; }

    /// <summary>
    /// Gets the components of the source taken as 0, spot colorants included, one bit each from bit 0.
    /// </summary>
    public ulong HiddenComponents { get; }

    /// <summary>
    /// Gets whether the source's spot colorants are mixed into the target's process components: the source carries
    /// spot colorants the target does not keep as they are.
    /// </summary>
    public bool MixesSpotColorants => SourceSpotColorants.Count > 0 && !SourceSpotColorants.Equals(TargetSpotColorants);

    /// <inheritdoc />
    public bool Equals(SnapColorConverterKey other)
    {
        return ReferenceEquals(SourceColorSpace, other.SourceColorSpace)
            && SourceDeviceColorMapping.Equals(other.SourceDeviceColorMapping)
            && SourceSpotColorants.Equals(other.SourceSpotColorants)
            && RenderingIntent == other.RenderingIntent
            && UseBlackPointCompensation == other.UseBlackPointCompensation
            && ReferenceEquals(TransferFunction, other.TransferFunction)
            && ReferenceEquals(TargetColorSpace, other.TargetColorSpace)
            && TargetDeviceColorMapping.Equals(other.TargetDeviceColorMapping)
            && TargetSpotColorants.Equals(other.TargetSpotColorants)
            && HiddenComponents == other.HiddenComponents;
    }

    /// <inheritdoc />
    public override bool Equals(object? obj) => obj is SnapColorConverterKey other && Equals(other);

    /// <inheritdoc />
    public override int GetHashCode()
    {
        HashCode hash = default;

        hash.Add(RuntimeHelpers.GetHashCode(SourceColorSpace));
        hash.Add(SourceDeviceColorMapping);
        hash.Add(SourceSpotColorants);
        hash.Add(RenderingIntent);
        hash.Add(UseBlackPointCompensation);
        hash.Add(RuntimeHelpers.GetHashCode(TransferFunction));
        hash.Add(RuntimeHelpers.GetHashCode(TargetColorSpace));
        hash.Add(TargetDeviceColorMapping);
        hash.Add(TargetSpotColorants);
        hash.Add(HiddenComponents);

        return hash.ToHashCode();
    }
}

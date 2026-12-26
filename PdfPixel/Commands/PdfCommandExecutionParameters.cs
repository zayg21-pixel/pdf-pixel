using PdfPixel.Color.ColorSpace;
using PdfPixel.Imaging;
using System;

namespace PdfPixel.Commands;

/// <summary>
/// Execution parameters for <see cref="Execution.PdfCommandExecutionContext"/>.
/// Contains <see cref="IPdfCommand"/> specific parameters that can change between command execution.
/// </summary>
public class PdfCommandExecutionParameters : IEquatable<PdfCommandExecutionParameters>, ICloneable
{
    /// <summary>
    /// If true - antialiazing will be enabled for rendering useful for CPU rendering to avoid jagged edges.
    /// </summary>
    public bool Antialias { get; set; } = true;

    /// <summary>
    /// Whether overprint is applied, spot colorants kept as their own components; otherwise every object paints all
    /// components, spot colorants through their alternates.
    /// </summary>
    public bool ApplyOverprint { get; set; } = true;

    /// <summary>
    /// Whether the transfer functions of the graphics state are applied to the colors painted; a soft mask's transfer
    /// function is applied either way.
    /// </summary>
    public bool ApplyTransferFunction { get; set; } = true;

    /// <summary>
    /// Whether the content drawn is collected into <see cref="Execution.PdfCommandExecutionContext.ContentTree"/>.
    /// </summary>
    public bool CollectContent { get; set; } = true;

    /// <summary>
    /// The largest step, in device pixels, of a tiling pattern whose period is rasterized once and repeated.
    /// </summary>
    public int MaximumTilingPatternStep { get; set; } = 1024;

    /// <summary>
    /// The mapping device gray, RGB and CMYK values fall back to where the content's default color spaces leave them
    /// device colors; a device color space this mapping leaves too is converted by its own conversion.
    /// </summary>
    public PdfDeviceColorMapping DeviceColorMapping { get; set; } = PdfDeviceColorMapping.None;

    /// <summary>
    /// When the decoded data of the images drawn is dropped from the document's image cache.
    /// </summary>
    public PdfImageCacheParameters ImageCacheParameters { get; set; } = new();

    /// <inheritdoc />
    public bool Equals(PdfCommandExecutionParameters? other)
    {
        if (ReferenceEquals(null, other))
        {
            return false;
        }

        if (ReferenceEquals(this, other))
        {
            return true;
        }

        return Antialias == other.Antialias
            && ApplyOverprint == other.ApplyOverprint
            && ApplyTransferFunction == other.ApplyTransferFunction
            && CollectContent == other.CollectContent
            && MaximumTilingPatternStep == other.MaximumTilingPatternStep
            && DeviceColorMapping.Equals(other.DeviceColorMapping)
            && ImageCacheParameters.Equals(other.ImageCacheParameters);
    }

    /// <inheritdoc />
    public override bool Equals(object? obj) => Equals(obj as PdfCommandExecutionParameters);

    /// <inheritdoc />
    public override int GetHashCode()
    {
        return HashCode.Combine(
            Antialias,
            ApplyOverprint,
            ApplyTransferFunction,
            CollectContent,
            MaximumTilingPatternStep,
            DeviceColorMapping,
            ImageCacheParameters);
    }

    /// <summary>
    /// Determines whether two <see cref="PdfCommandExecutionParameters"/> instances are equal.
    /// </summary>
    public static bool operator ==(PdfCommandExecutionParameters? left, PdfCommandExecutionParameters? right)
    {
        if (ReferenceEquals(left, right))
        {
            return true;
        }

        return left?.Equals(right) ?? false;
    }

    /// <summary>
    /// Determines whether two <see cref="PdfCommandExecutionParameters"/> instances are not equal.
    /// </summary>
    public static bool operator !=(PdfCommandExecutionParameters left, PdfCommandExecutionParameters right) => !(left == right);

    /// <inheritdoc/>
    public PdfCommandExecutionParameters Clone()
    {
        return new()
        {
            Antialias = Antialias,
            ApplyOverprint = ApplyOverprint,
            ApplyTransferFunction = ApplyTransferFunction,
            CollectContent = CollectContent,
            MaximumTilingPatternStep = MaximumTilingPatternStep,
            DeviceColorMapping = DeviceColorMapping,
            ImageCacheParameters = ImageCacheParameters.Clone()
        };
    }

    object ICloneable.Clone() => Clone();
}

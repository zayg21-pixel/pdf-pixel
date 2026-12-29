using PdfPixel.Color.ColorSpace;
using PdfPixel.Imaging;
using PdfPixel.Objects;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;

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
    /// When the colorants of a page are separated, its spot colorants kept as their own components and overprint applied.
    /// </summary>
    public PdfColorantSeparation ColorantSeparation { get; set; } = PdfColorantSeparation.Automatic;

    /// <summary>
    /// The names of the colorants shown where the separated colorants of a page are mixed into the colors of the surface,
    /// Cyan, Magenta, Yellow and Black included, or <see langword="null"/> to show all of them. What the others cover
    /// stays knocked out. The process colors of a page that blends in no CMYK color space, and annotations, are always
    /// shown.
    /// </summary>
    public IReadOnlyList<PdfString>? VisibleColorants { get; set; }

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
    /// The color space of the output device the page is intended for, or <see langword="null"/> when it names none:
    /// device colors of as many components are in it, and the page is composed in it.
    /// </summary>
    public PdfColorSpaceConverter? OutputIntent { get; set; }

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
            && ColorantSeparation == other.ColorantSeparation
            && HasSameVisibleColorants(other)
            && ApplyTransferFunction == other.ApplyTransferFunction
            && CollectContent == other.CollectContent
            && MaximumTilingPatternStep == other.MaximumTilingPatternStep
            && ReferenceEquals(OutputIntent, other.OutputIntent)
            && ImageCacheParameters.Equals(other.ImageCacheParameters);
    }

    /// <inheritdoc />
    public override bool Equals(object? obj) => Equals(obj as PdfCommandExecutionParameters);

    /// <inheritdoc />
    public override int GetHashCode()
    {
        return HashCode.Combine(
            Antialias,
            ColorantSeparation,
            VisibleColorants?.Count,
            ApplyTransferFunction,
            CollectContent,
            MaximumTilingPatternStep,
            RuntimeHelpers.GetHashCode(OutputIntent),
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
            ColorantSeparation = ColorantSeparation,
            VisibleColorants = VisibleColorants,
            ApplyTransferFunction = ApplyTransferFunction,
            CollectContent = CollectContent,
            MaximumTilingPatternStep = MaximumTilingPatternStep,
            OutputIntent = OutputIntent,
            ImageCacheParameters = ImageCacheParameters.Clone()
        };
    }

    object ICloneable.Clone() => Clone();

    private bool HasSameVisibleColorants(PdfCommandExecutionParameters other)
    {
        if (VisibleColorants == null || other.VisibleColorants == null)
        {
            return VisibleColorants == other.VisibleColorants;
        }
        else
        {
            return VisibleColorants.SequenceEqual(other.VisibleColorants);
        }
    }
}

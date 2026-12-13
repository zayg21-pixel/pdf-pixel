using PdfPixel.Color.Transform;
using PdfPixel.Objects;
using System;
using System.Collections.Generic;

namespace PdfPixel.Color.ColorSpace;

/// <summary>
/// Base type for PDF color space converters producing sRGB output.
/// </summary>
public abstract class PdfColorSpaceConverter
{
    /// <summary>
    /// Gets the number of input components for the color space (e.g. 1=Gray, 3=RGB, 4=CMYK).
    /// </summary>
    public abstract int Components { get; }

    /// <summary>
    /// Gets a value indicating whether this converter represents a device (native) color space.
    /// </summary>
    public abstract bool IsDevice { get; }

    /// <summary>
    /// Optional transform mapping this space's real component values into the ICC profile connection
    /// space encoding (0..1). Null when component values are already in that encoding, which covers
    /// most color spaces. Used by <see cref="PdfIccColorSpaceConverter"/> to correctly feed real component
    /// values of its Alternate into an embedded ICC profile transform.
    /// </summary>
    public virtual IColorTransform? NormalizeTransform => null;

    /// <summary>
    /// Optional transform mapping the ICC profile connection space encoding (0..1) back to this space's real
    /// component values: the inverse of <see cref="NormalizeTransform"/>, null when that is null.
    /// </summary>
    public virtual IColorTransform? DenormalizeTransform => null;

    /// <summary>
    /// Gets the range of each component of the color space, or null when every component spans [0 1].
    /// </summary>
    public virtual PdfRange[]? ComponentRanges => null;

    /// <summary>
    /// Gets whether painting in the color space has no effect on the page (ISO 32000-2 8.6.6.4, 8.6.6.5): a Separation
    /// space for the None colorant, a DeviceN space whose colorants are all None, or a space built on one of these.
    /// </summary>
    public bool PaintsNothing
    {
        get
        {
            IReadOnlyList<PdfNamedColorant> colorants = Colorants;
            bool paintsNothing = colorants.Count > 0;

            foreach (PdfNamedColorant colorant in colorants)
            {
                paintsNothing &= colorant.Colorant == PdfColorant.None;
            }

            return paintsNothing;
        }
    }

    /// <summary>
    /// Gets the colorants painting in the color space shows: one per component of a Separation or DeviceN space, those
    /// of the space it is built on, none otherwise.
    /// </summary>
    public virtual IReadOnlyList<PdfNamedColorant> Colorants => Array.Empty<PdfNamedColorant>();

    /// <summary>
    /// Returns the component values of the initial color the CS and cs operators set for this color space.
    /// </summary>
    internal virtual float[] GetInitialComponents() => new float[Components];

    /// <summary>
    /// Returns the transform taking this space's component values to the profile connection space (CIE XYZ D50),
    /// or null when the space converts no colors itself.
    /// </summary>
    /// <param name="mapping">The color spaces a device color space the space falls back to is interpreted in.</param>
    /// <param name="renderingIntent">Rendering intent the colors are converted with.</param>
    /// <param name="useBlackPointCompensation">Whether black point compensation is applied.</param>
    public abstract ChainedColorTransform? GetProfileConnectionTransform(PdfDeviceColorMapping mapping, PdfRenderingIntent renderingIntent, bool useBlackPointCompensation);

    /// <summary>
    /// Returns the transform taking the profile connection space (CIE XYZ D50) to this space's component values, or
    /// null when the space converts no colors itself.
    /// </summary>
    /// <param name="mapping">The color spaces a device color space the space falls back to is interpreted in.</param>
    /// <param name="renderingIntent">Rendering intent the colors are converted with.</param>
    /// <param name="useBlackPointCompensation">Whether black point compensation is applied.</param>
    public abstract ChainedColorTransform? GetFromProfileConnectionTransform(PdfDeviceColorMapping mapping, PdfRenderingIntent renderingIntent, bool useBlackPointCompensation);
}

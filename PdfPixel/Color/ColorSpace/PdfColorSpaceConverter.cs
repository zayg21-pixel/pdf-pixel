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
    /// Gets the range of each component of the color space, or null when every component spans [0 1].
    /// </summary>
    public virtual PdfRange[]? ComponentRanges => null;

    /// <summary>
    /// Gets the colorants painting in the color space shows: one per component of a Separation or DeviceN space, those
    /// of the space it is built on, none otherwise.
    /// </summary>
    public virtual IReadOnlyList<PdfNamedColorant> Colorants => Array.Empty<PdfNamedColorant>();

    /// <summary>
    /// Returns the device color space of <paramref name="componentCount"/> components: DeviceGray for one, DeviceRGB for
    /// three, DeviceCMYK for four, or <see langword="null"/> for any other count.
    /// </summary>
    public static PdfColorSpaceConverter? GetDeviceColorSpace(int componentCount)
    {
        switch (componentCount)
        {
            case 1:
            {
                return PdfDeviceGrayColorSpaceConverter.Instance;
            }
            case 3:
            {
                return PdfDeviceRgbColorSpaceConverter.Instance;
            }
            case 4:
            {
                return PdfDeviceCmykColorSpaceConverter.Instance;
            }
            default:
            {
                return null;
            }
        }
    }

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

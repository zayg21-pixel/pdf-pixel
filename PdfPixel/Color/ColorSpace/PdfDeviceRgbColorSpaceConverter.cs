using PdfPixel.Color.Icc;
using PdfPixel.Color.Transform;

namespace PdfPixel.Color.ColorSpace;

/// <summary>
/// The DeviceRGB color space: three components giving the red, green, and blue additive primaries
/// of the output device, converted as sRGB when nothing maps it.
/// </summary>
public sealed class PdfDeviceRgbColorSpaceConverter : PdfColorSpaceConverter
{
    /// <summary>
    /// The shared instance of this color space.
    /// </summary>
    public static readonly PdfDeviceRgbColorSpaceConverter Instance = new();

    /// <inheritdoc />
    public override int Components => 3;

    /// <inheritdoc />
    public override bool IsDevice => true;

    /// <inheritdoc />
    public override ChainedColorTransform GetProfileConnectionTransform(PdfDeviceColorMapping mapping, PdfRenderingIntent renderingIntent, bool useBlackPointCompensation)
        => IccTransforms.SrgbToXyzD50Transform;

    /// <inheritdoc />
    public override ChainedColorTransform GetFromProfileConnectionTransform(PdfDeviceColorMapping mapping, PdfRenderingIntent renderingIntent, bool useBlackPointCompensation)
        => IccTransforms.XyzD50ToSrgbTransform;
}

using PdfPixel.Color.Icc;
using PdfPixel.Color.Transform;

namespace PdfPixel.Color.ColorSpace;

/// <summary>
/// The DeviceCMYK color space: four components giving the cyan, magenta, yellow, and black
/// subtractive colorants of the output device, converted through the bundled CMYK profile when nothing maps it.
/// </summary>
public sealed class PdfDeviceCmykColorSpaceConverter : PdfColorSpaceConverter
{
    /// <summary>
    /// The shared instance of this color space.
    /// </summary>
    public static readonly PdfDeviceCmykColorSpaceConverter Instance = new();

    private readonly IccProfileTransform _profileTransform = new(ProfileResources.GetCmykProfile());

    /// <inheritdoc />
    public override int Components => 4;

    /// <inheritdoc />
    public override bool IsDevice => true;

    /// <inheritdoc />
    internal override float[] GetInitialComponents() => [0f, 0f, 0f, 1f];

    /// <inheritdoc />
    public override ChainedColorTransform? GetProfileConnectionTransform(PdfDeviceColorMapping mapping, PdfRenderingIntent renderingIntent, bool useBlackPointCompensation)
        => _profileTransform.GetIntentToXyzTransform(renderingIntent.ToIccRenderingIntent(), useBlackPointCompensation);

    /// <inheritdoc />
    public override ChainedColorTransform? GetFromProfileConnectionTransform(PdfDeviceColorMapping mapping, PdfRenderingIntent renderingIntent, bool useBlackPointCompensation)
        => _profileTransform.GetXyzToDeviceTransform(renderingIntent.ToIccRenderingIntent(), useBlackPointCompensation);
}

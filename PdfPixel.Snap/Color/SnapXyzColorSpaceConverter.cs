using PdfPixel.Color;
using PdfPixel.Color.ColorSpace;
using PdfPixel.Color.Transform;

namespace PdfPixel.Snap.Color;

/// <summary>
/// The profile connection space as a color space: CIE XYZ relative to D50, where colors mix multiplicatively.
/// </summary>
internal sealed class SnapXyzColorSpaceConverter : PdfColorSpaceConverter
{
    private static readonly ChainedColorTransform IdentityTransform = new();

    private SnapXyzColorSpaceConverter()
    {
    }

    /// <summary>
    /// Gets the shared instance of the color space.
    /// </summary>
    public static SnapXyzColorSpaceConverter Instance { get; } = new();

    /// <inheritdoc />
    public override int Components => 3;

    /// <inheritdoc />
    public override bool IsDevice => false;

    /// <inheritdoc />
    public override ChainedColorTransform GetProfileConnectionTransform(PdfDeviceColorMapping mapping, PdfRenderingIntent renderingIntent, bool useBlackPointCompensation)
        => IdentityTransform;

    /// <inheritdoc />
    public override ChainedColorTransform GetFromProfileConnectionTransform(PdfDeviceColorMapping mapping, PdfRenderingIntent renderingIntent, bool useBlackPointCompensation)
        => IdentityTransform;
}

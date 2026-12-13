using PdfPixel.Color.Icc;
using PdfPixel.Color.Transform;
using System.Numerics;
using System.Runtime.CompilerServices;

namespace PdfPixel.Color.ColorSpace;

/// <summary>
/// The DeviceGray color space: one component giving the intensity of achromatic light, from black
/// at 0.0 to white at 1.0, converted as the sRGB gray (g, g, g) when nothing maps it.
/// </summary>
public sealed class PdfDeviceGrayColorSpaceConverter : PdfColorSpaceConverter
{
    /// <summary>
    /// The shared instance of this color space.
    /// </summary>
    public static readonly PdfDeviceGrayColorSpaceConverter Instance = new();

    private readonly ChainedColorTransform _toXyzTransform = new(
        new FunctionColorTransform(
#if !NETSTANDARD2_0
            [MethodImpl(MethodImplOptions.AggressiveOptimization)]
#endif
            (x) => new Vector4(x.X, x.X, x.X, 1f)),
        IccTransforms.SrgbToXyzD50Transform);

    /// <inheritdoc />
    public override int Components => 1;

    /// <inheritdoc />
    public override bool IsDevice => true;

    /// <inheritdoc />
    public override ChainedColorTransform GetProfileConnectionTransform(PdfDeviceColorMapping mapping, PdfRenderingIntent renderingIntent, bool useBlackPointCompensation)
        => _toXyzTransform;

    /// <inheritdoc />
    public override ChainedColorTransform GetFromProfileConnectionTransform(PdfDeviceColorMapping mapping, PdfRenderingIntent renderingIntent, bool useBlackPointCompensation)
        => IccTransforms.XyzD50ToSrgbGrayTransform;
}

using PdfPixel.Color.ColorSpace;
using PdfPixel.Rendering;
using System;
using System.Numerics;

namespace PdfPixel.Color.Transform;

/// <summary>
/// Creates the transforms from the colors of a color space into a target color space.
/// </summary>
public static class PdfColorTransformFactory
{
    private static readonly Vector4 RgbGrayWeights = new(0.3f, 0.59f, 0.11f, 0f);
    private static readonly Vector4 CmykGrayWeights = new(0.3f, 0.59f, 0.11f, 1f);

    private static readonly ChainedColorTransform GrayToRgbTransform = new(new FunctionColorTransform(ConvertGrayToRgb));
    private static readonly ChainedColorTransform GrayToCmykTransform = new(new FunctionColorTransform(ConvertGrayToCmyk));
    private static readonly ChainedColorTransform RgbToGrayTransform = new(new FunctionColorTransform(ConvertRgbToGray));
    private static readonly ChainedColorTransform CmykToGrayTransform = new(new FunctionColorTransform(ConvertCmykToGray));

    /// <summary>
    /// Returns the transform from colors of <paramref name="sourceColorSpace"/>, its device color spaces replaced by
    /// <paramref name="deviceColorMapping"/>, into <paramref name="targetColorSpace"/>: an indexed space through its
    /// palette, a Separation or DeviceN space through its tint transform, a pattern space through its underlying space,
    /// DeviceGray to and from DeviceRGB and DeviceCMYK by the formulas of ISO 32000-2 10.4.2.2 and 10.4.2.3, and any
    /// other through the profile connection space by <paramref name="renderingIntent"/>, with device spaces without a
    /// profile converted by <paramref name="deviceProfiles"/>.
    /// </summary>
    /// <param name="sourceColorSpace">The color space of the colors converted.</param>
    /// <param name="deviceColorMapping">The default color spaces that replace the device color spaces.</param>
    /// <param name="targetColorSpace">The color space the colors are converted into.</param>
    /// <param name="renderingIntent">The rendering intent of the conversion.</param>
    /// <param name="useBlackPointCompensation">Whether the conversion compensates black points.</param>
    /// <param name="deviceProfiles">The profiles device color spaces convert with.</param>
    public static IPdfColorTransform Create(
        PdfColorSpaceConverter sourceColorSpace,
        PdfDeviceColorMapping deviceColorMapping,
        PdfColorSpaceConverter targetColorSpace,
        PdfRenderingIntent renderingIntent,
        bool useBlackPointCompensation,
        PdfDeviceProfiles deviceProfiles)
    {
        if (sourceColorSpace == null)
        {
            throw new ArgumentNullException(nameof(sourceColorSpace));
        }

        if (deviceColorMapping == null)
        {
            throw new ArgumentNullException(nameof(deviceColorMapping));
        }

        if (targetColorSpace == null)
        {
            throw new ArgumentNullException(nameof(targetColorSpace));
        }

        if (deviceProfiles == null)
        {
            throw new ArgumentNullException(nameof(deviceProfiles));
        }

        TargetInfo target = new(targetColorSpace, renderingIntent, useBlackPointCompensation, deviceProfiles);

        return CreateTransform(sourceColorSpace, deviceColorMapping, target);
    }

    private static IPdfColorTransform CreateTransform(PdfColorSpaceConverter colorSpace, PdfDeviceColorMapping deviceColorMapping, in TargetInfo target)
    {
        PdfColorSpaceConverter mappedColorSpace = deviceColorMapping.Map(colorSpace);

        // A default color space converts with device color spaces as is, so its own device fallbacks do not map back to it.
        if (mappedColorSpace != colorSpace)
        {
            return CreateTransform(mappedColorSpace, PdfDeviceColorMapping.None, target);
        }

        switch (colorSpace)
        {
            case PdfIndexedColorSpaceConverter indexed:
            {
                return new PdfPaletteColorTransform(indexed.Palette, CreateTransform(indexed.BaseColorSpace, deviceColorMapping, target));
            }
            case PdfSeparationColorSpaceConverter separation:
            {
                return new PdfTintColorTransform(separation.Components, separation.TintTransform, CreateTransform(separation.AlternateSpace, deviceColorMapping, target));
            }
            case PdfDeviceNColorSpaceConverter deviceN:
            {
                return new PdfTintColorTransform(deviceN.Components, deviceN.TintTransform, CreateTransform(deviceN.AlternateSpace, deviceColorMapping, target));
            }
            case PdfPatternColorSpaceConverter { UnderlyingColorSpace: { } underlyingColorSpace }:
            {
                return CreateTransform(underlyingColorSpace, deviceColorMapping, target);
            }
            default:
            {
                return CreateTargetTransform(colorSpace, target);
            }
        }
    }

    private static PdfChainedColorTransform CreateTargetTransform(PdfColorSpaceConverter colorSpace, in TargetInfo target)
    {
        PdfColorSpaceConverter targetColorSpace = target.ColorSpace;
        int targetComponentCount = targetColorSpace.Components;
        ChainedColorTransform? deviceGrayTransform = GetDeviceGrayTransform(colorSpace, targetColorSpace);

        if (ReferenceEquals(colorSpace, targetColorSpace))
        {
            return new PdfChainedColorTransform(new ChainedColorTransform(), colorSpace.Components, targetComponentCount);
        }
        else if (deviceGrayTransform != null)
        {
            return new PdfChainedColorTransform(deviceGrayTransform, colorSpace.Components, targetComponentCount);
        }
        else
        {
            ChainedColorTransform profileConnectionTransform = colorSpace.GetProfileConnectionTransform(target.RenderingIntent, target.UseBlackPointCompensation)
                ?? target.DeviceProfiles.GetProfileConnectionTransform(colorSpace.Components, target.RenderingIntent, target.UseBlackPointCompensation);
            ChainedColorTransform fromProfileConnectionTransform = targetColorSpace.GetFromProfileConnectionTransform(target.RenderingIntent, target.UseBlackPointCompensation)
                ?? target.DeviceProfiles.GetFromProfileConnectionTransform(targetComponentCount, target.RenderingIntent, target.UseBlackPointCompensation);
            ChainedColorTransform toTargetTransform = new(profileConnectionTransform, fromProfileConnectionTransform);

            return new PdfChainedColorTransform(toTargetTransform, colorSpace.Components, targetComponentCount);
        }
    }

    /// <summary>
    /// Returns the conversion between DeviceGray and DeviceRGB or DeviceCMYK by ISO 32000-2 10.4.2.2 and 10.4.2.3, or
    /// <see langword="null"/> for any other pair.
    /// </summary>
    /// <remarks>
    /// ISO 32000-2 10.4.2.1 recommends ICC conversion for these pairs too. Through the device profiles, DeviceGray
    /// becomes a four-ink black in DeviceCMYK, where Acrobat keeps it in the black ink alone, and the CMYK luminosity
    /// formula of 11.5.3 no longer gives the gray back: soft masks drawn in a DeviceCMYK group lose their dark half.
    /// </remarks>
    private static ChainedColorTransform? GetDeviceGrayTransform(PdfColorSpaceConverter colorSpace, PdfColorSpaceConverter targetColorSpace)
    {
        if (colorSpace is PdfDeviceGrayColorSpaceConverter)
        {
            switch (targetColorSpace)
            {
                case PdfDeviceRgbColorSpaceConverter:
                {
                    return GrayToRgbTransform;
                }
                case PdfDeviceCmykColorSpaceConverter:
                {
                    return GrayToCmykTransform;
                }
                default:
                {
                    return null;
                }
            }
        }
        else if (targetColorSpace is PdfDeviceGrayColorSpaceConverter)
        {
            switch (colorSpace)
            {
                case PdfDeviceRgbColorSpaceConverter:
                {
                    return RgbToGrayTransform;
                }
                case PdfDeviceCmykColorSpaceConverter:
                {
                    return CmykToGrayTransform;
                }
                default:
                {
                    return null;
                }
            }
        }
        else
        {
            return null;
        }
    }

    private static Vector4 ConvertGrayToRgb(Vector4 color) => new(color.X, color.X, color.X, 1f);

    private static Vector4 ConvertGrayToCmyk(Vector4 color) => new(0f, 0f, 0f, 1f - color.X);

    private static Vector4 ConvertRgbToGray(Vector4 color) => new(ColorVectorUtilities.CustomDot(color, RgbGrayWeights), 1f, 1f, 1f);

    private static Vector4 ConvertCmykToGray(Vector4 color) => new(1f - Math.Min(1f, ColorVectorUtilities.CustomDot(color, CmykGrayWeights)), 1f, 1f, 1f);

    /// <summary>
    /// The target of a conversion: its color space, rendering intent, black point compensation and device profiles.
    /// </summary>
    private readonly struct TargetInfo
    {
        public TargetInfo(PdfColorSpaceConverter colorSpace, PdfRenderingIntent renderingIntent, bool useBlackPointCompensation, PdfDeviceProfiles deviceProfiles)
        {
            ColorSpace = colorSpace;
            RenderingIntent = renderingIntent;
            UseBlackPointCompensation = useBlackPointCompensation;
            DeviceProfiles = deviceProfiles;
        }

        public PdfColorSpaceConverter ColorSpace { get; }

        public PdfRenderingIntent RenderingIntent { get; }

        public bool UseBlackPointCompensation { get; }

        public PdfDeviceProfiles DeviceProfiles { get; }
    }
}

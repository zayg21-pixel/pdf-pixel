using PdfPixel.Color.ColorSpace;
using PdfPixel.Functions;
using PdfPixel.Objects;
using PdfPixel.Rendering;
using System;
using System.Collections.Generic;
using System.Numerics;

namespace PdfPixel.Color.Transform;

/// <summary>
/// Creates the transforms from the colors of a color space into a target color space.
/// </summary>
public static class PdfColorTransformFactory
{
    private static readonly PdfNamedColorant[] NoSpotColorants = [];

    private static readonly Vector4 RgbGrayWeights = new(0.3f, 0.59f, 0.11f, 0f);
    private static readonly Vector4 CmykGrayWeights = new(0.3f, 0.59f, 0.11f, 1f);

    private static readonly ChainedColorTransform GrayToRgbTransform = new(new FunctionColorTransform(ConvertGrayToRgb));
    private static readonly ChainedColorTransform GrayToCmykTransform = new(new FunctionColorTransform(ConvertGrayToCmyk));
    private static readonly ChainedColorTransform RgbToGrayTransform = new(new FunctionColorTransform(ConvertRgbToGray));
    private static readonly ChainedColorTransform CmykToGrayTransform = new(new FunctionColorTransform(ConvertCmykToGray));

    /// <summary>
    /// Returns the transform from colors of <paramref name="sourceColorSpace"/>, its device color spaces replaced by
    /// <paramref name="deviceColorMapping"/>, into <paramref name="targetColorSpace"/>: an indexed space through its
    /// palette, a Separation space for All into every component, a Separation or DeviceN space straight into the
    /// components its colorants name when <see cref="GetColorantMapping"/> finds them, through its tint
    /// transform otherwise, a pattern space through its underlying space, DeviceGray to and from DeviceRGB and DeviceCMYK by the formulas of ISO 32000-2 10.4.2.2 and 10.4.2.3, and any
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

    /// <summary>
    /// Returns the target components the colorants of a Separation or DeviceN space paint directly, or
    /// <see langword="null"/> when its tints convert through the alternate space (ISO 32000-2 8.6.6.4, 8.6.6.5, 11.7.3).
    /// </summary>
    /// <param name="sourceColorSpace">The color space of the colors painted.</param>
    /// <param name="targetColorSpace">The color space the colors are painted into.</param>
    /// <param name="deviceProfiles">The profiles device color spaces convert with.</param>
    /// <param name="targetSpotColorants">
    /// The spot colorants of the target, painted after its components; a source spot colorant paints the one of its name.
    /// </param>
    public static PdfColorantMapping? GetColorantMapping(
        PdfColorSpaceConverter sourceColorSpace,
        PdfColorSpaceConverter targetColorSpace,
        PdfDeviceProfiles deviceProfiles,
        IReadOnlyList<PdfNamedColorant> targetSpotColorants)
    {
        if (sourceColorSpace == null)
        {
            throw new ArgumentNullException(nameof(sourceColorSpace));
        }

        if (targetColorSpace == null)
        {
            throw new ArgumentNullException(nameof(targetColorSpace));
        }

        if (deviceProfiles == null)
        {
            throw new ArgumentNullException(nameof(deviceProfiles));
        }

        if (targetSpotColorants == null)
        {
            throw new ArgumentNullException(nameof(targetSpotColorants));
        }

        TargetColorants target = new(targetColorSpace.Components, deviceProfiles.IsDeviceCmyk(targetColorSpace), targetSpotColorants);

        return MapColorants(sourceColorSpace.Colorants, target);
    }

    /// <summary>
    /// Returns the transform from colors of <paramref name="sourceColorSpace"/> into the DeviceCMYK colors they paint
    /// in, when the color space their painting uses is DeviceCMYK (ISO 32000-2 11.7.4.3 NOTE 2): DeviceCMYK itself, the
    /// base of an indexed space, the underlying space of a pattern space, or the alternate space of a Separation or
    /// DeviceN space whose tints do not paint the colorants of <paramref name="targetColorSpace"/> directly; otherwise
    /// <see langword="null"/>.
    /// </summary>
    /// <param name="sourceColorSpace">The color space of the colors painted, device color spaces as written.</param>
    /// <param name="targetColorSpace">The color space the colors are painted into.</param>
    /// <param name="deviceProfiles">The profiles device color spaces convert with.</param>
    public static IPdfColorTransform? CreateDeviceCmykTransform(
        PdfColorSpaceConverter sourceColorSpace,
        PdfColorSpaceConverter targetColorSpace,
        PdfDeviceProfiles deviceProfiles)
    {
        if (sourceColorSpace == null)
        {
            throw new ArgumentNullException(nameof(sourceColorSpace));
        }

        if (targetColorSpace == null)
        {
            throw new ArgumentNullException(nameof(targetColorSpace));
        }

        if (deviceProfiles == null)
        {
            throw new ArgumentNullException(nameof(deviceProfiles));
        }

        if (deviceProfiles.IsDeviceCmyk(sourceColorSpace))
        {
            return new PdfChainedColorTransform(new ChainedColorTransform(), sourceColorSpace.Components, sourceColorSpace.Components);
        }

        switch (sourceColorSpace)
        {
            case PdfIndexedColorSpaceConverter indexed:
            {
                IPdfColorTransform? baseTransform = CreateDeviceCmykTransform(indexed.BaseColorSpace, targetColorSpace, deviceProfiles);

                if (baseTransform == null)
                {
                    return null;
                }
                else
                {
                    return new PdfPaletteColorTransform(indexed.Palette, baseTransform);
                }
            }
            case PdfPatternColorSpaceConverter { UnderlyingColorSpace: { } underlyingColorSpace }:
            {
                return CreateDeviceCmykTransform(underlyingColorSpace, targetColorSpace, deviceProfiles);
            }
            case PdfSeparationColorSpaceConverter separation:
            {
                if (separation.Colorants[0].Colorant == PdfColorant.All
                    || separation.PaintsNothing
                    || GetProcessColorantMapping(separation, targetColorSpace, deviceProfiles) != null)
                {
                    return null;
                }
                else
                {
                    return CreateTintDeviceCmykTransform(
                        separation.Components,
                        separation.TintTransform,
                        separation.AlternateSpace,
                        targetColorSpace,
                        deviceProfiles);
                }
            }
            case PdfDeviceNColorSpaceConverter deviceN:
            {
                if (deviceN.PaintsNothing || GetProcessColorantMapping(deviceN, targetColorSpace, deviceProfiles) != null)
                {
                    return null;
                }
                else
                {
                    return CreateTintDeviceCmykTransform(
                        deviceN.Components,
                        deviceN.TintTransform,
                        deviceN.AlternateSpace,
                        targetColorSpace,
                        deviceProfiles);
                }
            }
            default:
            {
                return null;
            }
        }
    }

    private static PdfTintColorTransform? CreateTintDeviceCmykTransform(
        int componentCount,
        PdfFunction? tintTransform,
        PdfColorSpaceConverter alternateSpace,
        PdfColorSpaceConverter targetColorSpace,
        PdfDeviceProfiles deviceProfiles)
    {
        IPdfColorTransform? alternateTransform = CreateDeviceCmykTransform(alternateSpace, targetColorSpace, deviceProfiles);

        if (alternateTransform == null)
        {
            return null;
        }
        else
        {
            return new PdfTintColorTransform(componentCount, tintTransform, alternateTransform);
        }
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
                PdfColorantMapping? mapping = GetProcessColorantMapping(separation, target.ColorSpace, target.DeviceProfiles);

                if (separation.Colorants[0].Colorant == PdfColorant.All)
                {
                    return new PdfAllColorantsColorTransform(target.ColorSpace.Components, isSubtractive: IsCmyk(target.ColorSpace));
                }
                else if (mapping == null)
                {
                    return new PdfTintColorTransform(separation.Components, separation.TintTransform, CreateTransform(separation.AlternateSpace, deviceColorMapping, target));
                }
                else
                {
                    return new PdfColorantColorTransform(mapping, target.ColorSpace.Components);
                }
            }
            case PdfDeviceNColorSpaceConverter deviceN:
            {
                PdfColorantMapping? mapping = GetProcessColorantMapping(deviceN, target.ColorSpace, target.DeviceProfiles);

                if (mapping == null)
                {
                    return new PdfTintColorTransform(deviceN.Components, deviceN.TintTransform, CreateTransform(deviceN.AlternateSpace, deviceColorMapping, target));
                }
                else
                {
                    return new PdfColorantColorTransform(mapping, target.ColorSpace.Components);
                }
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
        ChainedColorTransform? deviceGrayTransform = GetDeviceGrayTransform(colorSpace, targetColorSpace, target.DeviceProfiles);

        if (ReferenceEquals(colorSpace, targetColorSpace)
            || (target.DeviceProfiles.IsDeviceCmyk(colorSpace) && target.DeviceProfiles.IsDeviceCmyk(targetColorSpace)))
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
    private static ChainedColorTransform? GetDeviceGrayTransform(
        PdfColorSpaceConverter colorSpace,
        PdfColorSpaceConverter targetColorSpace,
        PdfDeviceProfiles deviceProfiles)
    {
        if (colorSpace is PdfDeviceGrayColorSpaceConverter)
        {
            if (targetColorSpace is PdfDeviceRgbColorSpaceConverter)
            {
                return GrayToRgbTransform;
            }
            else if (deviceProfiles.IsDeviceCmyk(targetColorSpace))
            {
                return GrayToCmykTransform;
            }
            else
            {
                return null;
            }
        }
        else if (targetColorSpace is PdfDeviceGrayColorSpaceConverter)
        {
            if (colorSpace is PdfDeviceRgbColorSpaceConverter)
            {
                return RgbToGrayTransform;
            }
            else if (deviceProfiles.IsDeviceCmyk(colorSpace))
            {
                return CmykToGrayTransform;
            }
            else
            {
                return null;
            }
        }
        else
        {
            return null;
        }
    }

    private static bool IsCmyk(PdfColorSpaceConverter colorSpace)
    {
        return colorSpace is PdfDeviceCmykColorSpaceConverter
            || (colorSpace is PdfIccColorSpaceConverter && colorSpace.Components == 4);
    }


    private static PdfColorantMapping? GetProcessColorantMapping(
        PdfColorSpaceConverter sourceColorSpace,
        PdfColorSpaceConverter targetColorSpace,
        PdfDeviceProfiles deviceProfiles)
    {
        TargetColorants target = new(targetColorSpace.Components, deviceProfiles.IsDeviceCmyk(targetColorSpace), NoSpotColorants);

        return MapColorants(sourceColorSpace.Colorants, target);
    }

    private static PdfColorantMapping? MapColorants(IReadOnlyList<PdfNamedColorant> colorants, in TargetColorants target)
    {
        List<PdfColorantComponent> components = [];
        HashSet<int> namedComponents = [];
        var mapsAll = true;

        for (int index = 0; index < colorants.Count && mapsAll; index++)
        {
            PdfNamedColorant colorant = colorants[index];

            if (colorant.Colorant != PdfColorant.None)
            {
                int? targetIndex = GetTargetIndex(colorant, target);

                if (targetIndex == null || !namedComponents.Add(targetIndex.Value))
                {
                    mapsAll = false;
                }
                else
                {
                    components.Add(new PdfColorantComponent(colorant.Component, targetIndex.Value));
                }
            }
        }

        if (!mapsAll || components.Count == 0)
        {
            return null;
        }
        else
        {
            return new PdfColorantMapping(colorants.Count, components);
        }
    }

    private static int? GetTargetIndex(PdfNamedColorant colorant, in TargetColorants target)
    {
        int? targetIndex = null;

        if (colorant.IsSpot)
        {
            for (int spotIndex = 0; spotIndex < target.SpotColorants.Count && targetIndex == null; spotIndex++)
            {
                if (target.SpotColorants[spotIndex].Name == colorant.Name)
                {
                    targetIndex = target.ComponentCount + spotIndex;
                }
            }
        }
        else if (target.HasProcessColorants)
        {
            targetIndex = GetProcessColorantIndex(colorant.Colorant);
        }

        return targetIndex;
    }

    private static int? GetProcessColorantIndex(PdfColorant colorant)
    {
        switch (colorant)
        {
            case PdfColorant.Cyan:
            {
                return 0;
            }
            case PdfColorant.Magenta:
            {
                return 1;
            }
            case PdfColorant.Yellow:
            {
                return 2;
            }
            case PdfColorant.Black:
            {
                return 3;
            }
            default:
            {
                return null;
            }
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

    /// <summary>
    /// The colorants a target paints directly.
    /// </summary>
    private readonly struct TargetColorants
    {
        public TargetColorants(int componentCount, bool hasProcessColorants, IReadOnlyList<PdfNamedColorant> spotColorants)
        {
            ComponentCount = componentCount;
            HasProcessColorants = hasProcessColorants;
            SpotColorants = spotColorants;
        }

        public int ComponentCount { get; }

        public bool HasProcessColorants { get; }

        public IReadOnlyList<PdfNamedColorant> SpotColorants { get; }
    }
}

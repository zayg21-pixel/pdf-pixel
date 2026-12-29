using PdfPixel.Color.ColorSpace;
using PdfPixel.Color.Icc;
using PdfPixel.Objects;
using PdfPixel.Rendering;
using System;
using System.Collections.Generic;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace PdfPixel.Color.Transform;

/// <summary>
/// Creates the transforms from the colors of a color space into a target color space.
/// </summary>
public static class PdfColorTransformFactory
{
    private static readonly PdfString[] NoNamedColorants = [];

    private static readonly Vector4 RgbGrayWeights = new(0.3f, 0.59f, 0.11f, 0f);
    private static readonly Vector4 CmykGrayWeights = new(0.3f, 0.59f, 0.11f, 1f);

    private static readonly ChainedColorTransform GrayToRgbTransform = new(IccTransforms.GrayToRgbTransform);
    private static readonly ChainedColorTransform GrayToCmykTransform = new(new FunctionColorTransform(ConvertGrayToCmyk));
    private static readonly ChainedColorTransform RgbToGrayTransform = new(new FunctionColorTransform(ConvertRgbToGray));
    private static readonly ChainedColorTransform CmykToGrayTransform = new(new FunctionColorTransform(ConvertCmykToGray));

    /// <summary>
    /// Returns the transform from colors of <paramref name="sourceColorSpace"/> into <paramref name="targetColorSpace"/>:
    /// an indexed space through its palette, a Separation space for All into every component, a Separation or DeviceN
    /// space straight into the components its colorants name when <see cref="GetColorantMapping"/> finds them, through
    /// its tint transform otherwise, a pattern space through its underlying space, DeviceGray to and from DeviceRGB and
    /// DeviceCMYK by the formulas of ISO 32000-2 10.4.2.2 and 10.4.2.3, and any other through the profile connection
    /// space by <paramref name="renderingIntent"/>, where a device color space of the source that
    /// <paramref name="sourceMapping"/> maps, and of the target that <paramref name="targetMapping"/> maps, converts
    /// through the color space it maps it to.
    /// </summary>
    /// <param name="sourceColorSpace">The color space of the colors converted.</param>
    /// <param name="sourceMapping">The color spaces device colors of the source are interpreted in.</param>
    /// <param name="targetColorSpace">The color space the colors are converted into.</param>
    /// <param name="targetMapping">The color spaces device colors of the target are interpreted in.</param>
    /// <param name="renderingIntent">The rendering intent of the conversion.</param>
    /// <param name="useBlackPointCompensation">Whether the conversion compensates black points.</param>
    public static IPdfColorTransform Create(
        PdfColorSpaceConverter sourceColorSpace,
        PdfDeviceColorMapping sourceMapping,
        PdfColorSpaceConverter targetColorSpace,
        PdfDeviceColorMapping targetMapping,
        PdfRenderingIntent renderingIntent,
        bool useBlackPointCompensation)
    {
        if (sourceColorSpace == null)
        {
            throw new ArgumentNullException(nameof(sourceColorSpace));
        }

        if (sourceMapping == null)
        {
            throw new ArgumentNullException(nameof(sourceMapping));
        }

        if (targetColorSpace == null)
        {
            throw new ArgumentNullException(nameof(targetColorSpace));
        }

        if (targetMapping == null)
        {
            throw new ArgumentNullException(nameof(targetMapping));
        }

        TargetInfo target = new(targetColorSpace, sourceMapping, targetMapping, renderingIntent, useBlackPointCompensation);

        return CreateTransform(sourceColorSpace, target);
    }

    /// <summary>
    /// Returns the target components the colorants of a Separation or DeviceN space paint directly, or
    /// <see langword="null"/> when its tints convert through the alternate space (ISO 32000-2 8.6.6.4, 8.6.6.5, 11.7.3).
    /// Process colorants the target does not name paint directly only into a DeviceCMYK or ICC CMYK target (11.7.2).
    /// </summary>
    /// <param name="sourceColorSpace">The color space of the colors painted.</param>
    /// <param name="targetColorSpace">
    /// The color space the colors are painted into, a device color space only when it is a device color.
    /// </param>
    /// <param name="targetNamedColorants">
    /// The names of the colorants the target holds after its components; a source colorant paints the one of its name,
    /// a process colorant too.
    /// </param>
    public static PdfColorantMapping? GetColorantMapping(
        PdfColorSpaceConverter sourceColorSpace,
        PdfColorSpaceConverter targetColorSpace,
        IReadOnlyList<PdfString> targetNamedColorants)
    {
        if (sourceColorSpace == null)
        {
            throw new ArgumentNullException(nameof(sourceColorSpace));
        }

        if (targetColorSpace == null)
        {
            throw new ArgumentNullException(nameof(targetColorSpace));
        }

        if (targetNamedColorants == null)
        {
            throw new ArgumentNullException(nameof(targetNamedColorants));
        }

        bool targetIsCmyk = IsCmyk(targetColorSpace);
        TargetColorants target = new(targetColorSpace.Components, targetIsCmyk, targetNamedColorants);

        return MapColorants(sourceColorSpace.Colorants, target);
    }

    /// <summary>
    /// Returns the target component the colorant <paramref name="name"/> paints directly, or <see langword="null"/> when
    /// the target has none for it.
    /// </summary>
    /// <param name="name">The name of the colorant.</param>
    /// <param name="targetColorSpace">
    /// The color space painted into; Cyan, Magenta, Yellow and Black name the components of a CMYK one.
    /// </param>
    /// <param name="targetNamedColorants">The names of the colorants the target holds after its components.</param>
    public static int? FindColorantComponent(
        in PdfString name,
        PdfColorSpaceConverter targetColorSpace,
        IReadOnlyList<PdfString> targetNamedColorants)
    {
        if (targetColorSpace == null)
        {
            throw new ArgumentNullException(nameof(targetColorSpace));
        }

        if (targetNamedColorants == null)
        {
            throw new ArgumentNullException(nameof(targetNamedColorants));
        }

        TargetColorants target = new(targetColorSpace.Components, IsCmyk(targetColorSpace), targetNamedColorants);

        return FindTargetIndex(name, GetProcessColorantIndex(name.AsEnum<PdfColorant>()), target);
    }

    /// <summary>
    /// Returns the transform from colors of <paramref name="sourceColorSpace"/> into the DeviceCMYK colors they paint
    /// in, when the color space their painting uses is DeviceCMYK as a device color (ISO 32000-2 8.6.7, 11.7.4.3 NOTE
    /// 2): DeviceCMYK itself, the base of an indexed space, the underlying space of a pattern space, or the alternate
    /// space of a Separation or DeviceN space whose tints do not paint the colorants of the target directly; otherwise
    /// <see langword="null"/>.
    /// </summary>
    /// <param name="sourceColorSpace">The color space of the colors painted.</param>
    /// <param name="sourceMapping">The color spaces device colors of the source are interpreted in.</param>
    /// <param name="targetColorSpace">The color space the colors are painted into.</param>
    /// <param name="targetMapping">The color spaces device colors of the target are interpreted in.</param>
    public static IPdfColorTransform? CreateDeviceCmykTransform(
        PdfColorSpaceConverter sourceColorSpace,
        PdfDeviceColorMapping sourceMapping,
        PdfColorSpaceConverter targetColorSpace,
        PdfDeviceColorMapping targetMapping)
    {
        if (sourceColorSpace == null)
        {
            throw new ArgumentNullException(nameof(sourceColorSpace));
        }

        if (sourceMapping == null)
        {
            throw new ArgumentNullException(nameof(sourceMapping));
        }

        if (targetColorSpace == null)
        {
            throw new ArgumentNullException(nameof(targetColorSpace));
        }

        if (targetMapping == null)
        {
            throw new ArgumentNullException(nameof(targetMapping));
        }

        // A default color space replaces DeviceCMYK, and its colors are no longer device colors.
        if (!ReferenceEquals(sourceMapping.Cmyk, targetMapping.Cmyk))
        {
            return null;
        }

        bool targetIsCmyk = IsCmyk(targetColorSpace);

        return CreateDeviceCmykTransform(sourceColorSpace, targetIsCmyk);
    }

    private static IPdfColorTransform? CreateDeviceCmykTransform(
        PdfColorSpaceConverter sourceColorSpace,
        bool targetIsCmyk)
    {
        if (sourceColorSpace is PdfDeviceCmykColorSpaceConverter)
        {
            return new PdfChainedColorTransform(new ChainedColorTransform(), sourceColorSpace.Components, sourceColorSpace.Components);
        }

        switch (sourceColorSpace)
        {
            case PdfIndexedColorSpaceConverter indexed:
            {
                IPdfColorTransform? baseTransform = CreateDeviceCmykTransform(indexed.BaseColorSpace, targetIsCmyk);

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
                return CreateDeviceCmykTransform(underlyingColorSpace, targetIsCmyk);
            }
            case PdfTintColorSpaceConverter tintColorSpace:
            {
                if (tintColorSpace.PaintsAllColorants
                    || tintColorSpace.MarksNothing
                    || GetProcessColorantMapping(tintColorSpace, targetIsCmyk) != null)
                {
                    return null;
                }
                else
                {
                    return CreateTintDeviceCmykTransform(tintColorSpace);
                }
            }
            default:
            {
                return null;
            }
        }
    }

    private static PdfTintColorTransform? CreateTintDeviceCmykTransform(PdfTintColorSpaceConverter colorSpace)
    {
        PdfColorSpaceConverter alternateSpace = colorSpace.AlternateSpace;

        if (alternateSpace is PdfDeviceCmykColorSpaceConverter)
        {
            PdfChainedColorTransform alternateTransform = new(new ChainedColorTransform(), alternateSpace.Components, alternateSpace.Components);

            return new PdfTintColorTransform(colorSpace.TintTransform, alternateTransform);
        }
        else
        {
            return null;
        }
    }

    private static IPdfColorTransform CreateTransform(PdfColorSpaceConverter colorSpace, in TargetInfo target)
    {
        switch (colorSpace)
        {
            case PdfIndexedColorSpaceConverter indexed:
            {
                return new PdfPaletteColorTransform(indexed.Palette, CreateTransform(indexed.BaseColorSpace, target));
            }
            case PdfTintColorSpaceConverter tintColorSpace:
            {
                PdfColorantMapping? colorantMapping = GetProcessColorantMapping(tintColorSpace, IsCmyk(target.ColorSpace));

                if (tintColorSpace.PaintsAllColorants)
                {
                    return new PdfAllColorantsColorTransform(target.Components, isSubtractive: IsCmyk(target.ColorSpace));
                }
                else if (colorantMapping == null)
                {
                    return new PdfTintColorTransform(tintColorSpace.TintTransform, CreateTargetTransform(tintColorSpace.AlternateSpace, target));
                }
                else
                {
                    return new PdfColorantColorTransform(colorantMapping, target.Components);
                }
            }
            case PdfPatternColorSpaceConverter { UnderlyingColorSpace: { } underlyingColorSpace }:
            {
                return CreateTransform(underlyingColorSpace, target);
            }
            default:
            {
                return CreateTargetTransform(colorSpace, target);
            }
        }
    }

    /// <summary>
    /// Returns the transform from <paramref name="colorSpace"/>, a device color space when it is a device color, into
    /// the target: unchanged into the same color space, by the DeviceGray formulas between device colors both mappings
    /// interpret alike, otherwise through the profile connection space, each side through the color space its mapping
    /// gives it.
    /// </summary>
    private static PdfChainedColorTransform CreateTargetTransform(PdfColorSpaceConverter colorSpace, in TargetInfo target)
    {
        PdfColorSpaceConverter targetColorSpace = target.ColorSpace;
        int targetComponentCount = targetColorSpace.Components;
        ChainedColorTransform? deviceGrayTransform = null;

        if (ReferenceEquals(target.SourceMapping.Find(colorSpace), target.TargetMapping.Find(colorSpace)))
        {
            deviceGrayTransform = GetDeviceGrayTransform(colorSpace, targetColorSpace);
        }

        if (ReferenceEquals(target.SourceMapping.Interpret(colorSpace), target.TargetMapping.Interpret(targetColorSpace)))
        {
            return new PdfChainedColorTransform(new ChainedColorTransform(), colorSpace.Components, targetComponentCount);
        }
        else if (deviceGrayTransform != null)
        {
            return new PdfChainedColorTransform(deviceGrayTransform, colorSpace.Components, targetComponentCount);
        }
        else
        {
            PdfColorSpaceConverter? sourceProfile = target.SourceMapping.Find(colorSpace);
            ChainedColorTransform? profileConnectionTransform;

            if (sourceProfile == null)
            {
                profileConnectionTransform = colorSpace.GetProfileConnectionTransform(target.SourceMapping, target.RenderingIntent, target.UseBlackPointCompensation);
            }
            else
            {
                profileConnectionTransform = sourceProfile.GetProfileConnectionTransform(PdfDeviceColorMapping.None, target.RenderingIntent, target.UseBlackPointCompensation);
            }

            PdfColorSpaceConverter? targetProfile = target.TargetMapping.Find(targetColorSpace);
            ChainedColorTransform? fromProfileConnectionTransform;

            if (targetProfile == null)
            {
                fromProfileConnectionTransform = targetColorSpace.GetFromProfileConnectionTransform(target.TargetMapping, target.RenderingIntent, target.UseBlackPointCompensation);
            }
            else
            {
                fromProfileConnectionTransform = targetProfile.GetFromProfileConnectionTransform(PdfDeviceColorMapping.None, target.RenderingIntent, target.UseBlackPointCompensation);
            }

            if (profileConnectionTransform == null)
            {
                throw new InvalidOperationException("The color space has no conversion to the profile connection space.");
            }

            if (fromProfileConnectionTransform == null)
            {
                throw new InvalidOperationException("The color space has no conversion from the profile connection space.");
            }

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
    /// becomes a four-ink black in DeviceCMYK, where Acrobat's separations keep it in the black ink alone, and the CMYK luminosity
    /// formula of 11.5.3 no longer gives the gray back: soft masks drawn in a DeviceCMYK group lose their dark half.
    /// </remarks>
    private static ChainedColorTransform? GetDeviceGrayTransform(PdfColorSpaceConverter colorSpace, PdfColorSpaceConverter targetColorSpace)
    {
        if (colorSpace is PdfDeviceGrayColorSpaceConverter)
        {
            if (targetColorSpace is PdfDeviceRgbColorSpaceConverter)
            {
                return GrayToRgbTransform;
            }
            else if (targetColorSpace is PdfDeviceCmykColorSpaceConverter)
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
            else if (colorSpace is PdfDeviceCmykColorSpaceConverter)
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


    /// <summary>
    /// Returns the process components the colorants of <paramref name="sourceColorSpace"/> paint directly into a
    /// CMYK target, or <see langword="null"/>.
    /// </summary>
    private static PdfColorantMapping? GetProcessColorantMapping(PdfColorSpaceConverter sourceColorSpace, bool targetIsCmyk)
    {
        TargetColorants target = new(PdfDeviceCmykColorSpaceConverter.Instance.Components, targetIsCmyk, NoNamedColorants);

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
        int? processIndex = GetProcessColorantIndex(colorant.Colorant);
        PdfString? name = null;

        if (colorant.IsSpot)
        {
            name = colorant.Name;
        }
        else if (processIndex != null)
        {
            // An NChannel space may name a process colorant differently.
            name = colorant.Colorant.AsPdfString();
        }

        return FindTargetIndex(name, processIndex, target);
    }

    private static int? FindTargetIndex(PdfString? name, int? processIndex, in TargetColorants target)
    {
        int? targetIndex = null;

        for (int namedIndex = 0; namedIndex < target.NamedColorants.Count && targetIndex == null; namedIndex++)
        {
            if (target.NamedColorants[namedIndex] == name)
            {
                targetIndex = target.ComponentCount + namedIndex;
            }
        }

        if (targetIndex == null && target.HasProcessColorants)
        {
            targetIndex = processIndex;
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

    private static void ConvertGrayToCmyk(Span<Vector4> colors)
    {
        ref Vector4 color = ref MemoryMarshal.GetReference(colors);

        for (int index = 0; index < colors.Length; index++)
        {
            color = new Vector4(0f, 0f, 0f, 1f - color.X);
            color = ref Unsafe.Add(ref color, 1);
        }
    }

    private static void ConvertRgbToGray(Span<Vector4> colors)
    {
        ref Vector4 color = ref MemoryMarshal.GetReference(colors);

        for (int index = 0; index < colors.Length; index++)
        {
            color = new Vector4(ColorVectorUtilities.CustomDot(color, RgbGrayWeights), 1f, 1f, 1f);
            color = ref Unsafe.Add(ref color, 1);
        }
    }

    private static void ConvertCmykToGray(Span<Vector4> colors)
    {
        ref Vector4 color = ref MemoryMarshal.GetReference(colors);

        for (int index = 0; index < colors.Length; index++)
        {
            color = new Vector4(1f - Math.Min(1f, ColorVectorUtilities.CustomDot(color, CmykGrayWeights)), 1f, 1f, 1f);
            color = ref Unsafe.Add(ref color, 1);
        }
    }

    /// <summary>
    /// The target of a conversion: its color space, a device color space when it is a device color, the color spaces
    /// device colors of the source and of the target are interpreted in, the rendering intent and black point
    /// compensation.
    /// </summary>
    private readonly struct TargetInfo
    {
        public TargetInfo(
            PdfColorSpaceConverter colorSpace,
            PdfDeviceColorMapping sourceMapping,
            PdfDeviceColorMapping targetMapping,
            PdfRenderingIntent renderingIntent,
            bool useBlackPointCompensation)
        {
            ColorSpace = colorSpace;
            SourceMapping = sourceMapping;
            TargetMapping = targetMapping;
            RenderingIntent = renderingIntent;
            UseBlackPointCompensation = useBlackPointCompensation;
        }

        public PdfColorSpaceConverter ColorSpace { get; }

        public int Components => ColorSpace.Components;

        public PdfDeviceColorMapping SourceMapping { get; }

        public PdfDeviceColorMapping TargetMapping { get; }

        public PdfRenderingIntent RenderingIntent { get; }

        public bool UseBlackPointCompensation { get; }
    }

    /// <summary>
    /// The colorants a target paints directly.
    /// </summary>
    private readonly struct TargetColorants
    {
        public TargetColorants(int componentCount, bool hasProcessColorants, IReadOnlyList<PdfString> namedColorants)
        {
            ComponentCount = componentCount;
            HasProcessColorants = hasProcessColorants;
            NamedColorants = namedColorants;
        }

        public int ComponentCount { get; }

        public bool HasProcessColorants { get; }

        public IReadOnlyList<PdfString> NamedColorants { get; }
    }
}

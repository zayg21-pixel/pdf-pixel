using PdfPixel.Color.Transform;
using PdfPixel.Functions;
using PdfPixel.Objects;
using System.Collections.Generic;

namespace PdfPixel.Color.ColorSpace;

/// <summary>
/// A color space whose color values are tints of named colorants: Separation or DeviceN.
/// </summary>
public abstract class PdfTintColorSpaceConverter : PdfColorSpaceConverter
{
    /// <summary>
    /// The name of the cyan process colorant.
    /// </summary>
    public static readonly PdfString CyanColorantName = PdfColorant.Cyan.AsPdfString();

    /// <summary>
    /// The name of the magenta process colorant.
    /// </summary>
    public static readonly PdfString MagentaColorantName = PdfColorant.Magenta.AsPdfString();

    /// <summary>
    /// The name of the yellow process colorant.
    /// </summary>
    public static readonly PdfString YellowColorantName = PdfColorant.Yellow.AsPdfString();

    /// <summary>
    /// The name of the black process colorant.
    /// </summary>
    public static readonly PdfString BlackColorantName = PdfColorant.Black.AsPdfString();

    /// <summary>
    /// The names of the cyan, magenta, yellow and black process colorants, in the order of the CMYK components.
    /// </summary>
    public static readonly IReadOnlyList<PdfString> CmykColorantNames = [CyanColorantName, MagentaColorantName, YellowColorantName, BlackColorantName];

    /// <summary>
    /// The name that stands for every colorant at once (ISO 32000-2 8.6.6.4).
    /// </summary>
    public static readonly PdfString AllColorantName = PdfColorant.All.AsPdfString();

    /// <summary>
    /// The name that stands for no colorant: painting in it marks nothing (ISO 32000-2 8.6.6.4).
    /// </summary>
    public static readonly PdfString NoneColorantName = PdfColorant.None.AsPdfString();

    private protected PdfTintColorSpaceConverter(PdfColorSpaceConverter alternateSpace, PdfFunction tintTransform)
    {
        AlternateSpace = alternateSpace;
        TintTransform = tintTransform;
    }

    /// <summary>
    /// Gets the colorants this space's components are tints of, one per component.
    /// </summary>
    public override abstract IReadOnlyList<PdfNamedColorant> Colorants { get; }

    /// <summary>
    /// Gets the color space the colorants are approximated in (alternateSpace).
    /// </summary>
    public PdfColorSpaceConverter AlternateSpace { get; }

    /// <summary>
    /// Gets the function mapping the tints to the alternate color space (tintTransform).
    /// </summary>
    public PdfFunction TintTransform { get; }

    /// <summary>
    /// Gets whether every colorant of the space is None, so that painting in it marks nothing (ISO 32000-2 8.6.6.4,
    /// 8.6.6.5).
    /// </summary>
    public bool MarksNothing { get; private protected set; }

    /// <summary>
    /// Gets whether the space is for the All colorant, so that its tint applies to every colorant (ISO 32000-2 8.6.6.4).
    /// </summary>
    public bool PaintsAllColorants { get; private protected set; }

    /// <inheritdoc />
    public override int Components => (Colorants.Count > 0) ? Colorants.Count : 1;

    /// <inheritdoc />
    public override bool IsDevice => false;

    /// <inheritdoc />
    internal override float[] GetInitialComponents()
    {
        var components = new float[Components];

        for (int componentIndex = 0; componentIndex < components.Length; componentIndex++)
        {
            components[componentIndex] = 1f;
        }

        return components;
    }

    /// <inheritdoc />
    public override ChainedColorTransform? GetProfileConnectionTransform(PdfDeviceColorMapping mapping, PdfRenderingIntent renderingIntent, bool useBlackPointCompensation) => null;

    /// <inheritdoc />
    public override ChainedColorTransform? GetFromProfileConnectionTransform(PdfDeviceColorMapping mapping, PdfRenderingIntent renderingIntent, bool useBlackPointCompensation) => null;
}

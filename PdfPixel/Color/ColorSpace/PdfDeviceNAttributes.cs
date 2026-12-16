using PdfPixel.Objects;
using PdfPixel.Parsing;
using System.Collections.Generic;

namespace PdfPixel.Color.ColorSpace;

/// <summary>
/// Additional information about the components of a DeviceN color space (attributes dictionary).
/// </summary>
public sealed class PdfDeviceNAttributes
{
    internal PdfDeviceNAttributes(PdfDictionary dictionary, PdfColorSpaceResolver resolver)
    {
        Subtype = dictionary.GetName(PdfTokens.SubtypeKey)?.AsEnum<PdfDeviceNSubtype>() ?? PdfDeviceNSubtype.DeviceN;
        Colorants = ReadColorants(dictionary.GetDictionary(PdfTokens.ColorantsKey), resolver);

        PdfDictionary? processDictionary = dictionary.GetDictionary(PdfTokens.ProcessKey);
        if (processDictionary != null)
        {
            Process = new PdfDeviceNProcess(processDictionary, resolver);
        }

        PdfDictionary? mixingHintsDictionary = dictionary.GetDictionary(PdfTokens.MixingHintsKey);
        if (mixingHintsDictionary != null)
        {
            MixingHints = new PdfDeviceNMixingHints(mixingHintsDictionary);
        }
    }

    /// <summary>
    /// Gets the preferred treatment of the color space (Subtype), DeviceN when absent.
    /// </summary>
    public PdfDeviceNSubtype Subtype { get; }

    /// <summary>
    /// Gets the Separation color space describing each colorant alone, keyed by colorant name (Colorants), or
    /// <see langword="null"/> when absent. It may hold colorants the color space does not use.
    /// </summary>
    public IReadOnlyDictionary<PdfString, PdfSeparationColorSpaceConverter>? Colorants { get; }

    /// <summary>
    /// Gets the process color space whose components the color space includes (Process), or <see langword="null"/>
    /// when absent.
    /// </summary>
    public PdfDeviceNProcess? Process { get; }

    /// <summary>
    /// Gets the attributes of the inks for blending (MixingHints), or <see langword="null"/> when absent.
    /// </summary>
    public PdfDeviceNMixingHints? MixingHints { get; }

    private static Dictionary<PdfString, PdfSeparationColorSpaceConverter>? ReadColorants(PdfDictionary? dictionary, PdfColorSpaceResolver resolver)
    {
        if (dictionary == null)
        {
            return null;
        }

        Dictionary<PdfString, PdfSeparationColorSpaceConverter> colorants = [];

        foreach (PdfString colorantName in dictionary.Keys)
        {
            if (resolver.ResolveByObject(dictionary.GetObject(colorantName), defaultComponents: -1) is PdfSeparationColorSpaceConverter separation)
            {
                colorants[colorantName] = separation;
            }
        }

        return colorants;
    }
}

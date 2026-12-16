using PdfPixel.Functions;
using PdfPixel.Objects;
using PdfPixel.Parsing;
using System.Collections.Generic;

namespace PdfPixel.Color.ColorSpace;

/// <summary>
/// Attributes of the inks of a DeviceN color space for blending them instead of through its tint transform (mixing
/// hints dictionary). Entries are keyed by colorant name and may name colorants the color space does not use; the key
/// Default holds the value of every colorant without an entry of its own.
/// </summary>
public sealed class PdfDeviceNMixingHints
{
    internal PdfDeviceNMixingHints(PdfDictionary dictionary)
    {
        Solidities = ReadSolidities(dictionary.GetDictionary(PdfTokens.SoliditiesKey));
        PrintingOrder = dictionary.GetArray(PdfTokens.PrintingOrderKey)?.GetNames();
        DotGain = ReadDotGain(dictionary.GetDictionary(PdfTokens.DotGainKey));
    }

    /// <summary>
    /// Gets the solidity of each ink, from 0 (transparent) to 1 (covering the inks beneath) (Solidities), or
    /// <see langword="null"/> when absent.
    /// </summary>
    public IReadOnlyDictionary<PdfString, float>? Solidities { get; }

    /// <summary>
    /// Gets the colorant names in the order the inks are laid down (PrintingOrder), or <see langword="null"/> when
    /// absent.
    /// </summary>
    public IReadOnlyList<PdfString>? PrintingOrder { get; }

    /// <summary>
    /// Gets the function mapping each ink's tint to its printed amount (DotGain), or <see langword="null"/> when absent.
    /// </summary>
    public IReadOnlyDictionary<PdfString, PdfFunction>? DotGain { get; }

    private static Dictionary<PdfString, float>? ReadSolidities(PdfDictionary? dictionary)
    {
        if (dictionary == null)
        {
            return null;
        }

        Dictionary<PdfString, float> solidities = [];

        foreach (PdfString colorantName in dictionary.Keys)
        {
            float? solidity = dictionary.GetFloat(colorantName);

            if (solidity != null)
            {
                solidities[colorantName] = solidity.Value;
            }
        }

        return solidities;
    }

    private static Dictionary<PdfString, PdfFunction>? ReadDotGain(PdfDictionary? dictionary)
    {
        if (dictionary == null)
        {
            return null;
        }

        Dictionary<PdfString, PdfFunction> dotGain = [];

        foreach (PdfString colorantName in dictionary.Keys)
        {
            PdfFunction? function = PdfFunctions.GetFunction(dictionary, colorantName);

            if (function != null)
            {
                dotGain[colorantName] = function;
            }
        }

        return dotGain;
    }
}

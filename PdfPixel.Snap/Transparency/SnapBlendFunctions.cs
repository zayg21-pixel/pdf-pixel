using PdfPixel.Color.ColorSpace;
using PdfPixel.Snap.Color;
using PdfPixel.Snap.Painting;
using PdfPixel.Transparency;
using System;

namespace PdfPixel.Snap.Transparency;

/// <summary>
/// The blend functions B(Cb, Cs) of ISO 32000-2 11.3.5; subtractive components are complemented before and after
/// (11.3.4).
/// </summary>
internal static partial class SnapBlendFunctions
{
    /// <summary>
    /// Writes B(Cb, Cs) to <paramref name="results"/> for every pixel of a row whose shape is above zero; the
    /// <paramref name="componentCount"/> components past those of <paramref name="colorSpace"/> are spot colorants.
    /// </summary>
    public static void BlendRow(
        PdfBlendMode blendMode,
        in ReadOnlySpan<float> backdrops,
        in SnapRowValues sources,
        in SnapRowValues shapes,
        in Span<float> results,
        PdfColorSpaceConverter colorSpace,
        int componentCount)
    {
        SnapBlendingColorModel colorModel = colorSpace.GetBlendingColorModel();
        int processComponentCount = colorSpace.Components;

        if (IsNonSeparable(blendMode))
        {
            BlendNonSeparableRow(blendMode, backdrops, sources.Values, sources.Step, shapes, results, colorModel, componentCount);
        }
        else
        {
            BlendSeparableRow(blendMode, backdrops, sources.Values, sources.Step, shapes, results, componentCount, 0, processComponentCount, colorModel == SnapBlendingColorModel.Cmyk);
        }

        if (componentCount > processComponentCount)
        {
            BlendSeparableRow(
                GetSpotBlendMode(blendMode),
                backdrops,
                sources.Values,
                sources.Step,
                shapes,
                results,
                componentCount,
                processComponentCount,
                componentCount - processComponentCount,
                isSubtractive: true);
        }
    }

    /// <summary>
    /// Returns the blend mode spot colorants blend with: Normal in place of a mode that is not separable and
    /// white-preserving (ISO 32000-2 11.7.4.2).
    /// </summary>
    private static PdfBlendMode GetSpotBlendMode(PdfBlendMode blendMode)
    {
        if (IsNonSeparable(blendMode) || blendMode == PdfBlendMode.Difference || blendMode == PdfBlendMode.Exclusion)
        {
            return PdfBlendMode.Normal;
        }
        else
        {
            return blendMode;
        }
    }

    private static bool IsNonSeparable(PdfBlendMode blendMode)
    {
        switch (blendMode)
        {
            case PdfBlendMode.Hue:
            case PdfBlendMode.Saturation:
            case PdfBlendMode.Color:
            case PdfBlendMode.Luminosity:
            {
                return true;
            }
            default:
            {
                return false;
            }
        }
    }
}

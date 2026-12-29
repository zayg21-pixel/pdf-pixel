using PdfPixel.Color.ColorSpace;
using System;

namespace PdfPixel.Color;

/// <summary>
/// Reads the output device a page is intended for from its output intents.
/// </summary>
public static class PdfOutputIntentExtensions
{
    /// <summary>
    /// Returns the color space of the first output intent in effect for <paramref name="page"/>, or
    /// <see langword="null"/> when there is none or its profile is absent or unreadable.
    /// </summary>
    public static PdfColorSpaceConverter? GetOutputIntentColorSpace(this IPdfPage page)
    {
        if (page == null)
        {
            throw new ArgumentNullException(nameof(page));
        }

        PdfColorSpaceConverter? colorSpace = null;

        if (page.OutputIntents?.Count > 0)
        {
            PdfOutputIntent outputIntent = page.OutputIntents[0];

            if (outputIntent.DestinationOutputProfile != null)
            {
                colorSpace = outputIntent.DestinationOutputColorSpace;
            }
        }

        return colorSpace;
    }
}

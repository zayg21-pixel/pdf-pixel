using PdfPixel.Geometry;
using PdfPixel.Text;
using System;
using System.Collections.Generic;

namespace PdfPixel.PdfPanel.Text;

/// <summary>
/// Builds the strips of text highlights in unscaled page space.
/// </summary>
internal static class PdfPanelHighlightBuilder
{
    /// <summary>
    /// Returns the characters of <paramref name="range"/> as one strip per line, merging characters whose top differs
    /// by less than <paramref name="lineMergeThreshold"/> of the strip height.
    /// </summary>
    public static List<PdfRectangle> GetStrips(PdfWord[] words, in PdfPanelTextRange range, float lineMergeThreshold)
    {
        List<PdfRectangle> strips = [];
        PdfRectangle? currentStrip = null;

        foreach (PdfCharacter character in PdfPanelText.EnumerateCharacters(words, range))
        {
            PdfRectangle box = character.BoundingBox;

            if (currentStrip == null)
            {
                currentStrip = box;
            }
            else if (Math.Abs(box.Top - currentStrip.Value.Top) < currentStrip.Value.Height * lineMergeThreshold)
            {
                currentStrip = PdfRectangle.Union(currentStrip.Value, box);
            }
            else
            {
                strips.Add(currentStrip.Value);
                currentStrip = box;
            }
        }

        if (currentStrip != null)
        {
            strips.Add(currentStrip.Value);
        }

        return strips;
    }
}

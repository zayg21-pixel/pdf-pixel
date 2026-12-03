using PdfPixel.Geometry;
using System;
using System.Collections.Generic;

namespace PdfPixel.PdfPanel.Text;

/// <summary>
/// Builds the strips of text highlights in unscaled page space.
/// </summary>
internal static class PdfPanelHighlightBuilder
{
    /// <summary>
    /// Returns the character bounding boxes <paramref name="boundingBoxes"/> as one strip per line, merging boxes whose
    /// top differs by less than <paramref name="lineMergeThreshold"/> of the strip height.
    /// </summary>
    public static List<PdfRectangle> GetStrips(in ReadOnlySpan<PdfRectangle> boundingBoxes, float lineMergeThreshold)
    {
        List<PdfRectangle> strips = [];
        PdfRectangle? currentStrip = null;

        foreach (PdfRectangle box in boundingBoxes)
        {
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

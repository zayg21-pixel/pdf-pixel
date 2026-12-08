using PdfPixel.Color;
using PdfPixel.Color.Paint;
using PdfPixel.Commands;
using PdfPixel.Geometry;
using PdfPixel.Transparency;
using System;

namespace PdfPixel.PdfPanel.Text;

/// <summary>
/// Records text highlights in unscaled page space.
/// </summary>
internal static class PdfPanelHighlightBuilder
{
    /// <summary>
    /// Records the character bounding boxes <paramref name="boundingBoxes"/> as one strip per line, merging boxes whose
    /// top differs by less than <paramref name="lineMergeThreshold"/> of the strip height, multiplying what is under them
    /// by <paramref name="color"/>.
    /// </summary>
    public static void DrawHighlight(PdfCommandRecorder recorder, in ReadOnlySpan<PdfRectangle> boundingBoxes, in PdfRgbaColor color, float lineMergeThreshold)
    {
        PdfPaint paint = new PdfPaint(PdfPaintStyle.Fill, color).WithBlendMode(PdfBlendMode.Multiply);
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
                DrawStrip(recorder, currentStrip.Value, paint);
                currentStrip = box;
            }
        }

        if (currentStrip != null)
        {
            DrawStrip(recorder, currentStrip.Value, paint);
        }
    }

    private static void DrawStrip(PdfCommandRecorder recorder, in PdfRectangle strip, PdfPaint paint)
    {
        PdfPathBuilder builder = new();
        builder.AddRect(strip);

        recorder.Process(new DrawPathCommand(builder.ToPath(), paint));
    }
}

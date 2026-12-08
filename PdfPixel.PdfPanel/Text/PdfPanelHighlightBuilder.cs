using PdfPixel.Color;
using PdfPixel.Color.Paint;
using PdfPixel.Commands;
using PdfPixel.Geometry;
using PdfPixel.Text;
using PdfPixel.Transparency;
using System;

namespace PdfPixel.PdfPanel.Text;

/// <summary>
/// Records text highlights in unscaled page space.
/// </summary>
internal static class PdfPanelHighlightBuilder
{
    /// <summary>
    /// Records the characters of <paramref name="text"/> in <paramref name="range"/> as one strip per line, merging the
    /// bounding boxes of characters at the same angle whose top differs by less than
    /// <paramref name="lineMergeThreshold"/> of the strip height, each strip rotated by its characters' angle. The strips
    /// are one path, so what is under them is multiplied by <paramref name="color"/> once where they overlap.
    /// </summary>
    public static void DrawHighlight(PdfCommandRecorder recorder, PdfPageText text, in PdfPanelTextRange range, in PdfRgbaColor color, float lineMergeThreshold)
    {
        PdfPathBuilder builder = new();
        ReadOnlySpan<PdfRectangle> boundingBoxes = text.BoundingBoxes;
        PdfRectangle? currentStrip = null;
        float currentAngle = 0;

        for (int characterIndex = range.StartIndex; characterIndex < range.StartIndex + range.Length; characterIndex++)
        {
            PdfRectangle box = boundingBoxes[characterIndex];
            float angle = text.GetAngle(characterIndex);

            if (currentStrip == null)
            {
                currentStrip = box;
                currentAngle = angle;
            }
            else if (angle == currentAngle && Math.Abs(box.Top - currentStrip.Value.Top) < currentStrip.Value.Height * lineMergeThreshold)
            {
                currentStrip = PdfRectangle.Union(currentStrip.Value, box);
            }
            else
            {
                AddStrip(builder, currentStrip.Value, currentAngle);
                currentStrip = box;
                currentAngle = angle;
            }
        }

        if (currentStrip == null)
        {
            return;
        }

        AddStrip(builder, currentStrip.Value, currentAngle);

        PdfPaint paint = new PdfPaint(PdfPaintStyle.Fill, color).WithBlendMode(PdfBlendMode.Multiply);
        recorder.Process(new DrawPathCommand(builder.ToPath(), paint));
    }

    /// <summary>
    /// Adds <paramref name="strip"/> rotated by <paramref name="angle"/> as a subpath of <paramref name="builder"/>.
    /// </summary>
    private static void AddStrip(PdfPathBuilder builder, in PdfRectangle strip, float angle)
    {
        PdfMatrix rotation = PdfMatrix.CreateRotation(angle);

        builder.MoveTo(rotation.MapPoint(new PdfPoint(strip.Left, strip.Top)));
        builder.LineTo(rotation.MapPoint(new PdfPoint(strip.Right, strip.Top)));
        builder.LineTo(rotation.MapPoint(new PdfPoint(strip.Right, strip.Bottom)));
        builder.LineTo(rotation.MapPoint(new PdfPoint(strip.Left, strip.Bottom)));
        builder.Close();
    }
}

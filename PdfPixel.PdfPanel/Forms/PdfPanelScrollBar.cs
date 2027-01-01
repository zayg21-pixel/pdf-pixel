using PdfPixel.Color;
using PdfPixel.Color.ColorSpace;
using PdfPixel.Color.Paint;
using PdfPixel.Commands;
using PdfPixel.Geometry;
using System;

namespace PdfPixel.PdfPanel.Forms;

/// <summary>
/// Draws the vertical scroll bar of an edited form field.
/// </summary>
internal static class PdfPanelScrollBar
{
    private const float Thickness = 4f;
    private const float Distance = 2f;
    private const float MinimumLength = 12f;
    private const float MaximumBoxFraction = 1f / 4f;

    private static readonly PdfPaint Paint = new PdfPaint(PdfPaintStyle.Fill)
        .WithSolidColor(PdfDeviceRgbColorSpaceConverter.Instance, new PdfColor([135f / 255f, 135f / 255f, 135f / 255f]));

    /// <summary>
    /// Draws the scroll bar at the right edge of <paramref name="box"/>, whose y axis points up.
    /// </summary>
    /// <param name="processor">The command processor to emit commands to.</param>
    /// <param name="box">The area that scrolls.</param>
    /// <param name="position">The scroll position, from 0 at the start to 1 at the end.</param>
    /// <param name="visibleFraction">The part of the content that is visible.</param>
    /// <param name="unit">One point at a zoom of 100%, in the space of <paramref name="box"/>.</param>
    public static void Draw(IPdfCommandProcessor processor, in PdfRectangle box, float position, float visibleFraction, float unit)
    {
        float thickness = Math.Min(Thickness * unit, box.Width * MaximumBoxFraction);
        float distance = Math.Min(Distance * unit, thickness);
        float trackLength = box.Height - (distance * 2f);

        if (trackLength <= 0f)
        {
            return;
        }

        float length = Math.Min(Math.Max(trackLength * visibleFraction, MinimumLength * unit), trackLength);
        float start = box.Bottom - distance - (position * (trackLength - length));
        PdfRectangle thumb = new(box.Right - distance - thickness, start - length, box.Right - distance, start);

        PdfPathBuilder builder = new();
        builder.AddRoundRect(thumb, thickness / 2f, thickness / 2f);
        processor.Process(new DrawPathCommand(builder.ToPath(), Paint));
    }
}

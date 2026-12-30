using PdfPixel.Annotations;
using PdfPixel.Annotations.Icons;
using PdfPixel.Annotations.Rendering;
using PdfPixel.Commands;
using PdfPixel.Geometry;
using PdfPixel.Objects;
using PdfPixel.Rendering;
using System;

namespace PdfPixel.Forms.Rendering;

/// <summary>
/// Draws a check box or radio button that has no appearance stream for its state.
/// </summary>
internal static class PdfToggleButtonRenderer
{
    private const float DefaultCornerRadius = 1f;

    public static void Render(
        IPdfCommandProcessor processor,
        IPdfPageInternal page,
        PdfWidgetAnnotation widget,
        PdfString? defaultAppearance,
        PdfToggleButtonMark mark,
        bool isRound,
        bool isOn,
        PdfRenderer renderer,
        PdfRenderingParameters renderingParameters,
        IPdfExecutionObserver observer)
    {
        PdfRectangle box = widget.Rectangle;
        PdfAnnotationBorderStyle borderStyle;

        if (isRound && widget.BorderStyle?.StyleType != PdfAnnotationBorderStyleType.Underline)
        {
            box = CreateCenteredSquare(box);
            borderStyle = CreateBorderStyle(widget.BorderStyle, box.Width / 2f);
        }
        else if (widget.BorderStyle?.HasRoundedCorners == true)
        {
            borderStyle = widget.BorderStyle;
        }
        else
        {
            borderStyle = CreateBorderStyle(widget.BorderStyle, DefaultCornerRadius);
        }

        PdfAppearanceRenderer.DrawFieldBox(processor, box, borderStyle, widget.AppearanceCharacteristics);

        if (!isOn)
        {
            return;
        }

        PdfRectangle markBox = box.Inflate(-borderStyle.StrokeStyle.LineWidth);
        PdfAnnotationIconDefinition? icon = PdfAnnotationGraphics.GetAnnotationIcon(mark.ToString(), PdfAnnotationVisualStateKind.Normal);

        if (icon == null || markBox.Width <= 0f || markBox.Height <= 0f)
        {
            return;
        }

        PdfGraphicsState state = PdfAppearanceRenderer.CreateState(processor, page, renderer, defaultAppearance, renderingParameters, observer);
        PdfAnnotationGraphics.RenderIcon(processor, icon, markBox, state.FillPaint, interiorPaint: null);
    }

    private static PdfRectangle CreateCenteredSquare(in PdfRectangle rectangle)
    {
        float size = Math.Min(rectangle.Width, rectangle.Height);
        float left = rectangle.Left + ((rectangle.Width - size) / 2f);
        float top = rectangle.Top + ((rectangle.Height - size) / 2f);

        return new PdfRectangle(left, top, left + size, top + size);
    }

    private static PdfAnnotationBorderStyle CreateBorderStyle(PdfAnnotationBorderStyle? borderStyle, float cornerRadius)
    {
        return new(
            borderStyle?.StyleType ?? PdfAnnotationBorderStyleType.Solid,
            PdfAppearanceRenderer.GetStrokeStyle(borderStyle),
            cornerRadius,
            cornerRadius);
    }
}

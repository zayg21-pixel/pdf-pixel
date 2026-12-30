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
        PdfAnnotationBorderStyle? borderStyle = widget.BorderStyle;

        if (isRound && borderStyle?.StyleType != PdfAnnotationBorderStyleType.Underline)
        {
            box = CreateCenteredSquare(box);
            borderStyle = PdfAppearanceRenderer.CreateBorderStyle(borderStyle, box.Width / 2f);
        }

        PdfAppearanceRenderer.DrawFieldBox(processor, box, borderStyle, widget.AppearanceCharacteristics);

        if (!isOn)
        {
            return;
        }

        PdfRectangle markBox = box.Inflate(-PdfAppearanceRenderer.GetStrokeStyle(borderStyle).LineWidth);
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
}

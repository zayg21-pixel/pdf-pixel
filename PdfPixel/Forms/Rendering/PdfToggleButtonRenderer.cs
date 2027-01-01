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
        PdfToggleButtonFormField field,
        PdfAnnotationVisualStateKind visualState,
        bool isOn,
        PdfRenderer renderer,
        PdfRenderingParameters renderingParameters,
        IPdfExecutionObserver observer)
    {
        PdfFieldBox fieldBox = field.CreateBox(widget);

        fieldBox.Draw(processor, visualState);

        if (!isOn)
        {
            return;
        }

        PdfAnnotationIconDefinition? icon = PdfAnnotationGraphics.GetAnnotationIcon(field.GetMark(widget).ToString()).Normal;

        if (icon == null || !fieldBox.ContentBox.HasArea)
        {
            return;
        }

        PdfGraphicsState state = PdfAppearanceRenderer.CreateState(processor, page, renderer, field.DefaultAppearance, renderingParameters, observer);
        PdfAnnotationGraphics.RenderIcon(processor, icon, fieldBox.ContentBox, state.FillPaint, interiorPaint: null);
    }
}

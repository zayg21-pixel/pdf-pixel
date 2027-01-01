using PdfPixel.Annotations;
using PdfPixel.Annotations.Icons;
using PdfPixel.Annotations.Rendering;
using PdfPixel.Commands;
using PdfPixel.Geometry;
using PdfPixel.Objects;
using System;

namespace PdfPixel.Forms.Rendering;

/// <summary>
/// Draws a check box or radio button that has no appearance stream for its state.
/// </summary>
internal static class PdfToggleButtonRenderer
{
    public static void Render(
        IPdfCommandProcessor processor,
        PdfWidgetAnnotation widget,
        PdfToggleButtonFormField field,
        PdfAnnotationVisualStateKind visualState,
        bool isOn,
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

        PdfFieldTextStyle style = new(widget, renderingParameters, observer);
        style.Apply(processor);
        PdfAnnotationGraphics.RenderIcon(processor, icon, fieldBox.ContentBox, style.State.FillPaint, interiorPaint: null);
    }
}

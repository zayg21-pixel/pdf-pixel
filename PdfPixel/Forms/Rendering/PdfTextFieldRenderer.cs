using PdfPixel.Annotations;
using PdfPixel.Commands;
using PdfPixel.Objects;

namespace PdfPixel.Forms.Rendering;

/// <summary>
/// Draws a text field that has no appearance stream.
/// </summary>
internal static class PdfTextFieldRenderer
{
    public static void Render(
        IPdfCommandProcessor processor,
        PdfWidgetAnnotation widget,
        PdfTextFormField field,
        PdfRenderingParameters renderingParameters,
        IPdfExecutionObserver observer)
    {
        PdfFieldBox fieldBox = new(widget);

        fieldBox.Draw(processor, PdfAnnotationVisualStateKind.Normal);

        if (!fieldBox.ContentBox.HasArea)
        {
            return;
        }

        if (field.CellCount != null)
        {
            fieldBox.DrawCellDividers(processor, field.CellCount.Value);
        }

        string text = field.Value?.DecodePdfString() ?? string.Empty;

        if (text.Length == 0)
        {
            return;
        }

        PdfFieldTextStyle style = new(widget, renderingParameters, observer);
        PdfFieldTextContent content = new(style, fieldBox.ContentBox, field) { Text = text };

        processor.Process(SaveStateCommand.Instance);
        fieldBox.ClipContent(processor);
        content.Draw(processor);
        processor.Process(RestoreStateCommand.Instance);
    }
}

using PdfPixel.Annotations;
using PdfPixel.Commands;
using PdfPixel.Geometry;
using PdfPixel.Rendering;

namespace PdfPixel.Forms.Rendering;

/// <summary>
/// Draws a combo box or a list box that has no appearance stream.
/// </summary>
internal static class PdfChoiceFieldRenderer
{
    public static void Render(
        IPdfCommandProcessor processor,
        PdfWidgetAnnotation widget,
        PdfChoiceFormField field,
        PdfAnnotationVisualStateKind visualState,
        PdfRenderingParameters renderingParameters,
        IPdfExecutionObserver observer)
    {
        PdfFieldBox fieldBox = new(widget);
        PdfRectangle contentBox = fieldBox.ContentBox;

        fieldBox.Draw(processor, visualState);

        if (!contentBox.HasArea)
        {
            return;
        }

        PdfFieldTextStyle style = new(widget, renderingParameters, observer);

        processor.Process(SaveStateCommand.Instance);
        fieldBox.ClipContent(processor);

        if (field.IsListBox)
        {
            PdfFieldOptionRows rows = new(style, field.Options, contentBox);
            rows.Draw(processor, field.SelectedIndices, field.TopIndex);
        }
        else
        {
            PdfFieldComboBoxContent content = new(style, contentBox);
            content.DrawArrow(processor, isOpen: false);
            content.DrawValue(processor, field);
        }

        processor.Process(RestoreStateCommand.Instance);
    }
}

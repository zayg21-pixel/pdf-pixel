using PdfPixel.Annotations;
using PdfPixel.Color.Paint;
using PdfPixel.Commands;
using PdfPixel.Geometry;
using PdfPixel.Objects;
using PdfPixel.Rendering;
using System;

namespace PdfPixel.Forms.Rendering;

/// <summary>
/// Draws a combo box or a list box that has no appearance stream.
/// </summary>
internal static class PdfChoiceFieldRenderer
{
    private const float ArrowAreaWidth = 14f;
    private const float ArrowRightOffset = 8f;
    private const float ArrowWidth = 7f;
    private const float ArrowHeight = 3.75f;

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
            DrawComboBox(processor, style, field, contentBox);
        }

        processor.Process(RestoreStateCommand.Instance);
    }

    private static void DrawComboBox(
        IPdfCommandProcessor processor,
        PdfFieldTextStyle style,
        PdfChoiceFormField field,
        in PdfRectangle contentBox)
    {
        style.Apply(processor);

        float arrowScale = Math.Min(1f, Math.Min(contentBox.Height, contentBox.Width / 2f) / ArrowAreaWidth);
        DrawArrow(processor, style.State.FillPaint, contentBox, arrowScale);

        string text = GetSelectedText(field);

        if (text.Length == 0)
        {
            return;
        }

        PdfRectangle valueBox = new(contentBox.Left, contentBox.Top, contentBox.Right - (ArrowAreaWidth * arrowScale), contentBox.Bottom);

        processor.ClipRectangle(valueBox);
        PdfFieldTextRenderer.DrawSingleLine(processor, style, text, valueBox);
    }

    private static string GetSelectedText(PdfChoiceFormField field)
    {
        if (field.SelectedIndices.Count > 0)
        {
            return PdfFieldTextRenderer.GetOptionText(field.Options[field.SelectedIndices[0]]);
        }

        return (field.Value.Count > 0) ? PdfFieldTextRenderer.JoinLines(field.Value[0].DecodePdfString()) : string.Empty;
    }

    private static void DrawArrow(IPdfCommandProcessor processor, PdfPaint paint, in PdfRectangle contentBox, float scale)
    {
        float centerX = contentBox.Right - (ArrowRightOffset * scale);
        float halfWidth = ArrowWidth * scale / 2f;
        float halfHeight = ArrowHeight * scale / 2f;

        PdfPathBuilder builder = new();
        builder.MoveTo(centerX - halfWidth, contentBox.MidY + halfHeight);
        builder.LineTo(centerX + halfWidth, contentBox.MidY + halfHeight);
        builder.LineTo(centerX, contentBox.MidY - halfHeight);
        builder.Close();

        processor.Process(new DrawPathCommand(builder.ToPath(), paint));
    }
}

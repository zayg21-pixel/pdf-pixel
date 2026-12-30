using PdfPixel.Annotations;
using PdfPixel.Annotations.Rendering;
using PdfPixel.Color;
using PdfPixel.Color.Paint;
using PdfPixel.Commands;
using PdfPixel.Geometry;
using PdfPixel.Objects;
using PdfPixel.Rendering;
using PdfPixel.Text;
using System;
using System.Linq;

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

    private static readonly PdfPaint SelectionPaint = PdfAnnotationPaintFactory
        .CreatePaint(new PdfColor([26f / 255f, 115f / 255f, 232f / 255f]))
        .WithAlpha(0.25f);

    public static void Render(
        IPdfCommandProcessor processor,
        IPdfPageInternal page,
        PdfWidgetAnnotation widget,
        PdfChoiceFormField field,
        PdfRenderer renderer,
        PdfRenderingParameters renderingParameters,
        IPdfExecutionObserver observer)
    {
        PdfAppearanceRenderer.DrawFieldBox(processor, widget.Rectangle, widget.BorderStyle, widget.AppearanceCharacteristics);

        PdfAnnotationBorderStyle borderStyle = PdfAppearanceRenderer.GetFieldBorderStyle(widget.BorderStyle);
        float borderWidth = borderStyle.StrokeStyle.LineWidth;
        PdfRectangle contentBox = widget.Rectangle.Inflate(-borderWidth);

        if (!contentBox.HasArea)
        {
            return;
        }

        PdfGraphicsState state = PdfAppearanceRenderer.CreateState(processor, page, renderer, field.DefaultAppearance, renderingParameters, observer);

        processor.Process(SaveStateCommand.Instance);
        PdfAppearanceRenderer.ClipFieldContent(processor, widget.Rectangle, borderStyle, borderWidth);

        if ((field.Flags & PdfFormFieldFlags.Combo) != 0)
        {
            DrawComboBox(processor, page, renderer, state, field, contentBox);
        }
        else
        {
            DrawOptions(processor, page, renderer, state, field, contentBox);
        }

        processor.Process(RestoreStateCommand.Instance);
    }

    private static void DrawComboBox(
        IPdfCommandProcessor processor,
        IPdfPageInternal page,
        PdfRenderer renderer,
        PdfGraphicsState state,
        PdfChoiceFormField field,
        in PdfRectangle contentBox)
    {
        float arrowScale = Math.Min(1f, Math.Min(contentBox.Height, contentBox.Width / 2f) / ArrowAreaWidth);
        DrawArrow(processor, state.FillPaint, contentBox, arrowScale);

        string text = GetSelectedText(field);

        if (text.Length == 0)
        {
            return;
        }

        PdfRectangle valueBox = new(contentBox.Left, contentBox.Top, contentBox.Right - (ArrowAreaWidth * arrowScale), contentBox.Bottom);
        PdfPath valuePath = PdfAnnotationGeometry.CreateRectanglePath(valueBox, borderStyle: null);

        processor.Process(new DrawPathCommand(valuePath, new PdfPaint(PdfPaintStyle.Clip)));
        PdfFieldTextRenderer.DrawSingleLine(processor, page, renderer, state, text, valueBox, field.TextAlignment);
    }

    private static string GetSelectedText(PdfChoiceFormField field)
    {
        if (field.SelectedIndices.Count > 0)
        {
            return GetOptionText(field.Options[field.SelectedIndices[0]]);
        }

        return (field.Value.Count > 0) ? PdfFieldTextRenderer.JoinLines(field.Value[0].DecodePdfString()) : string.Empty;
    }

    private static string GetOptionText(PdfChoiceFormFieldOption option) => PdfFieldTextRenderer.JoinLines(option.DisplayText.DecodePdfString());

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

    private static void DrawOptions(
        IPdfCommandProcessor processor,
        IPdfPageInternal page,
        PdfRenderer renderer,
        PdfGraphicsState state,
        PdfChoiceFormField field,
        in PdfRectangle contentBox)
    {
        PdfRectangle textBox = PdfFieldTextRenderer.GetTextBox(contentBox);
        PdfTextLayoutOptions options = PdfAppearanceRenderer.CreateLayoutOptions(state.TextState, field.TextAlignment);
        options.MaximumWidth = textBox.Width;
        options.WrapLines = false;

        float rowTop = textBox.Bottom;

        for (int index = Math.Max(field.TopIndex, 0); index < field.Options.Count && rowTop > contentBox.Top; index++)
        {
            PdfTextLayout layout = PdfAppearanceRenderer.CreateTextLayout(page.Document, state, GetOptionText(field.Options[index]), options);
            PdfRectangle row = new(contentBox.Left, rowTop - layout.LineHeight, contentBox.Right, rowTop);

            if (field.SelectedIndices.Contains(index))
            {
                processor.Process(new DrawPathCommand(PdfAnnotationGeometry.CreateRectanglePath(row, borderStyle: null), SelectionPaint));
            }

            PdfPoint origin = new(textBox.Left, PdfFieldTextRenderer.GetCenteredTop(row, layout));
            PdfFieldTextRenderer.DrawLine(processor, page, renderer, state, layout, origin);

            rowTop = row.Top;
        }
    }
}

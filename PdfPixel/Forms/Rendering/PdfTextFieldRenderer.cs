using PdfPixel.Annotations;
using PdfPixel.Annotations.Rendering;
using PdfPixel.Color.Paint;
using PdfPixel.Commands;
using PdfPixel.Geometry;
using PdfPixel.Objects;
using PdfPixel.Text;
using System;

namespace PdfPixel.Forms.Rendering;

/// <summary>
/// Draws a text field that has no appearance stream.
/// </summary>
internal static class PdfTextFieldRenderer
{
    private const float MinimumMultilineFontSize = 4f;
    private const char PasswordCharacter = '\u2022';

    public static void Render(
        IPdfCommandProcessor processor,
        PdfWidgetAnnotation widget,
        PdfTextFormField field,
        PdfRenderingParameters renderingParameters,
        IPdfExecutionObserver observer)
    {
        PdfFieldBox fieldBox = new(widget);
        PdfRectangle contentBox = fieldBox.ContentBox;

        fieldBox.Draw(processor, PdfAnnotationVisualStateKind.Normal);

        if (!contentBox.HasArea)
        {
            return;
        }

        int? cellCount = field.CellCount;

        if (cellCount != null)
        {
            DrawCellDividers(processor, contentBox, cellCount.Value, fieldBox.BorderStrokeStyle, widget.AppearanceCharacteristics);
        }

        string text = GetText(field);

        if (text.Length == 0)
        {
            return;
        }

        PdfFieldTextStyle style = new(widget, renderingParameters, observer);

        processor.Process(SaveStateCommand.Instance);
        fieldBox.ClipContent(processor);
        style.Apply(processor);

        if (cellCount != null)
        {
            DrawCells(processor, style, text, contentBox, cellCount.Value);
        }
        else if ((field.Flags & PdfFormFieldFlags.Multiline) != 0)
        {
            DrawLines(processor, style, text, contentBox);
        }
        else
        {
            PdfFieldTextRenderer.DrawSingleLine(processor, style, text, contentBox);
        }

        processor.Process(RestoreStateCommand.Instance);
    }

    private static string GetText(PdfTextFormField field)
    {
        string text = field.Value?.DecodePdfString() ?? string.Empty;

        if ((field.Flags & PdfFormFieldFlags.Password) != 0)
        {
            return new string(PasswordCharacter, text.Length);
        }

        if ((field.Flags & PdfFormFieldFlags.Multiline) != 0)
        {
            return text;
        }

        return PdfFieldTextRenderer.JoinLines(text);
    }

    private static void DrawLines(
        IPdfCommandProcessor processor,
        PdfFieldTextStyle style,
        string text,
        in PdfRectangle contentBox)
    {
        PdfRectangle textBox = PdfFieldTextRenderer.GetTextBox(contentBox);
        PdfTextLayoutOptions options = style.CreateLayoutOptions(style.Alignment);
        options.MaximumWidth = textBox.Width;
        options.MaximumHeight = textBox.Height;

        if (style.State.TextState.FontSize == 0f)
        {
            options.FontSizeFit = PdfTextFontSizeFit.Shrink;
            options.MinimumFontSize = MinimumMultilineFontSize;
        }

        PdfTextLayout layout = style.CreateLayout(text, options);

        style.DrawLayout(processor, layout, new PdfPoint(textBox.Left, textBox.Bottom));
    }

    private static void DrawCells(
        IPdfCommandProcessor processor,
        PdfFieldTextStyle style,
        string text,
        in PdfRectangle contentBox,
        int cellCount)
    {
        float cellWidth = contentBox.Width / cellCount;
        PdfRectangle textBox = PdfFieldTextRenderer.GetTextBox(contentBox);
        PdfTextLayoutOptions options = PdfFieldTextRenderer.CreateSingleLineOptions(style, textBox, PdfTextAlignment.Left);
        options.MaximumWidth = contentBox.Width;
        options.CellWidth = cellWidth;

        PdfTextLayout layout = style.CreateLayout(text, options);
        int emptyCellCount = Math.Max(cellCount - layout.Lines[0].GlyphCount, 0);
        int firstCell = style.Alignment switch
        {
            PdfTextAlignment.Centered => emptyCellCount / 2,
            PdfTextAlignment.Right => emptyCellCount,
            _ => 0
        };

        PdfPoint origin = new(contentBox.Left + (firstCell * cellWidth), PdfFieldTextRenderer.GetCenteredTop(textBox, layout));
        style.DrawLayout(processor, layout, origin);
    }

    private static void DrawCellDividers(
        IPdfCommandProcessor processor,
        in PdfRectangle contentBox,
        int cellCount,
        PdfStrokeStyle strokeStyle,
        PdfAppearanceCharacteristics? characteristics)
    {
        PdfPaint? borderPaint = PdfAnnotationPaintFactory.ResolvePaint(characteristics?.BorderColor);
        float cellWidth = contentBox.Width / cellCount;

        if (borderPaint == null || strokeStyle.LineWidth <= 0f || cellWidth <= strokeStyle.LineWidth)
        {
            return;
        }

        PdfPathBuilder builder = new();

        for (int index = 1; index < cellCount; index++)
        {
            float dividerX = contentBox.Left + (index * cellWidth);
            builder.MoveTo(dividerX, contentBox.Top);
            builder.LineTo(dividerX, contentBox.Bottom);
        }

        processor.Process(new DrawPathCommand(builder.ToPath(), PdfAnnotationPaintFactory.CreateStrokePaint(borderPaint, strokeStyle)));
    }
}

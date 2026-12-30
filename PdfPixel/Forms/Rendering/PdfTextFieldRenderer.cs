using PdfPixel.Annotations;
using PdfPixel.Annotations.Rendering;
using PdfPixel.Color.Paint;
using PdfPixel.Commands;
using PdfPixel.Geometry;
using PdfPixel.Objects;
using PdfPixel.Rendering;
using PdfPixel.Text;
using System;

namespace PdfPixel.Forms.Rendering;

/// <summary>
/// Draws a text field that has no appearance stream.
/// </summary>
internal static class PdfTextFieldRenderer
{
    private const float MaximumPadding = 2f;
    private const float PaddingFraction = 1f / 8f;
    private const float MinimumMultilineFontSize = 4f;
    private const char PasswordCharacter = '\u2022';

    public static void Render(
        IPdfCommandProcessor processor,
        IPdfPageInternal page,
        PdfWidgetAnnotation widget,
        PdfTextFormField field,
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

        int? cellCount = field.CellCount;

        if (cellCount != null)
        {
            DrawCellDividers(processor, contentBox, cellCount.Value, borderStyle.StrokeStyle, widget.AppearanceCharacteristics);
        }

        string text = GetText(field);

        if (text.Length == 0)
        {
            return;
        }

        PdfGraphicsState state = PdfAppearanceRenderer.CreateState(processor, page, renderer, field.DefaultAppearance, renderingParameters, observer);

        processor.Process(SaveStateCommand.Instance);
        PdfAppearanceRenderer.ClipFieldContent(processor, widget.Rectangle, borderStyle, borderWidth);

        if (cellCount != null)
        {
            DrawCells(processor, page, renderer, state, text, contentBox, cellCount.Value, field.TextAlignment);
        }
        else if ((field.Flags & PdfFormFieldFlags.Multiline) != 0)
        {
            DrawLines(processor, page, renderer, state, text, contentBox, field.TextAlignment);
        }
        else
        {
            DrawSingleLine(processor, page, renderer, state, text, contentBox, field.TextAlignment);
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

        return text.Replace("\r\n", " ").Replace('\r', ' ').Replace('\n', ' ');
    }

    private static void DrawSingleLine(
        IPdfCommandProcessor processor,
        IPdfPageInternal page,
        PdfRenderer renderer,
        PdfGraphicsState state,
        string text,
        in PdfRectangle contentBox,
        PdfTextAlignment alignment)
    {
        PdfRectangle textBox = GetTextBox(contentBox);
        PdfTextLayoutOptions options = CreateSingleLineOptions(state, textBox, alignment);
        PdfTextLayout layout = PdfAppearanceRenderer.CreateTextLayout(page.Document, state, text, options);

        // A line wider than the field shows its beginning.
        float left = textBox.Left - Math.Min(layout.Lines[0].Left, 0f);

        PdfAppearanceRenderer.DrawTextLayout(processor, renderer, page.Document, state, layout, new PdfPoint(left, GetCenteredTop(textBox, layout)));
    }

    private static void DrawLines(
        IPdfCommandProcessor processor,
        IPdfPageInternal page,
        PdfRenderer renderer,
        PdfGraphicsState state,
        string text,
        in PdfRectangle contentBox,
        PdfTextAlignment alignment)
    {
        PdfRectangle textBox = GetTextBox(contentBox);
        PdfTextLayoutOptions options = PdfAppearanceRenderer.CreateLayoutOptions(state.TextState, alignment);
        options.MaximumWidth = textBox.Width;
        options.MaximumHeight = textBox.Height;

        if (state.TextState.FontSize == 0f)
        {
            options.FontSizeFit = PdfTextFontSizeFit.Shrink;
            options.MinimumFontSize = MinimumMultilineFontSize;
        }

        PdfTextLayout layout = PdfAppearanceRenderer.CreateTextLayout(page.Document, state, text, options);

        PdfAppearanceRenderer.DrawTextLayout(processor, renderer, page.Document, state, layout, new PdfPoint(textBox.Left, textBox.Bottom));
    }

    private static void DrawCells(
        IPdfCommandProcessor processor,
        IPdfPageInternal page,
        PdfRenderer renderer,
        PdfGraphicsState state,
        string text,
        in PdfRectangle contentBox,
        int cellCount,
        PdfTextAlignment alignment)
    {
        float cellWidth = contentBox.Width / cellCount;
        PdfRectangle textBox = GetTextBox(contentBox);
        PdfTextLayoutOptions options = CreateSingleLineOptions(state, textBox, PdfTextAlignment.Left);
        options.CellWidth = cellWidth;

        PdfTextLayout layout = PdfAppearanceRenderer.CreateTextLayout(page.Document, state, text, options);
        int emptyCellCount = Math.Max(cellCount - layout.Lines[0].GlyphCount, 0);
        int firstCell = alignment switch
        {
            PdfTextAlignment.Centered => emptyCellCount / 2,
            PdfTextAlignment.Right => emptyCellCount,
            _ => 0
        };

        PdfPoint origin = new(contentBox.Left + (firstCell * cellWidth), GetCenteredTop(textBox, layout));
        PdfAppearanceRenderer.DrawTextLayout(processor, renderer, page.Document, state, layout, origin);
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

    private static PdfTextLayoutOptions CreateSingleLineOptions(PdfGraphicsState state, in PdfRectangle textBox, PdfTextAlignment alignment)
    {
        PdfTextLayoutOptions options = PdfAppearanceRenderer.CreateLayoutOptions(state.TextState, alignment);
        options.MaximumWidth = textBox.Width;
        options.MaximumHeight = textBox.Height;
        options.WrapLines = false;

        if (state.TextState.FontSize == 0f)
        {
            options.FontSizeFit = PdfTextFontSizeFit.Fill;
        }

        return options;
    }

    private static PdfRectangle GetTextBox(in PdfRectangle contentBox)
    {
        float padding = Math.Min(MaximumPadding, Math.Min(contentBox.Width, contentBox.Height) * PaddingFraction);

        return contentBox.Inflate(-padding);
    }

    private static float GetCenteredTop(in PdfRectangle textBox, PdfTextLayout layout) => textBox.Bottom - ((textBox.Height - layout.Height) / 2f);
}

using PdfPixel.Annotations;
using PdfPixel.Annotations.Rendering;
using PdfPixel.Color.Paint;
using PdfPixel.Commands;
using PdfPixel.Fonts;
using PdfPixel.Fonts.Substitution;
using PdfPixel.Geometry;
using PdfPixel.Objects;
using PdfPixel.Parsing;
using PdfPixel.Rendering;
using PdfPixel.Rendering.Operators;
using PdfPixel.Rendering.Text;
using PdfPixel.Resources;
using PdfPixel.Text.Layout;
using PdfPixel.Text.RichText;
using System;
using System.Collections.Generic;

namespace PdfPixel.Forms.Rendering;

/// <summary>
/// Renders the primitives appearances are drawn from: background, border and text in a box, with a default appearance applied.
/// </summary>
internal static class PdfAppearanceRenderer
{
    private const float DefaultFontSize = 12f;

    private static readonly PdfSubstitutionInfo DefaultFont = new(
        PdfStandardFontName.Helvetica,
        PdfSubstitutionInfo.NormalWeight,
        PdfSubstitutionInfo.NormalWidth,
        italicAngle: 0f);

    private static readonly PdfStrokeStyle DefaultBorderStrokeStyle = new();

    /// <summary>
    /// Creates the graphics state <paramref name="defaultAppearance"/> sets, with its names resolved against the
    /// interactive form's default resources. Operators not allowed in a default appearance are skipped.
    /// </summary>
    /// <param name="processor">The command processor to emit commands to.</param>
    /// <param name="document">The document of the interactive form.</param>
    /// <param name="inheritedResources">The resources nested content without its own resources resolves against.</param>
    /// <param name="clipBounds">Initial clip bounds.</param>
    /// <param name="renderer">The renderer context.</param>
    /// <param name="defaultAppearance">The default appearance string, or null when absent.</param>
    /// <param name="renderingParameters">Parameters for PDF page rendering.</param>
    /// <param name="observer">Observer for long-running operations, or null for none.</param>
    public static PdfGraphicsState CreateState(
        IPdfCommandProcessor processor,
        IPdfDocumentInternal document,
        PdfResourceNode inheritedResources,
        in PdfRectangle clipBounds,
        PdfRenderer renderer,
        PdfString? defaultAppearance,
        PdfRenderingParameters renderingParameters,
        IPdfExecutionObserver? observer)
    {
        PdfContentHost host = new(document, GetDefaultResources(document), structuralParents: null);
        PdfGraphicsState state = new(inheritedResources, clipBounds, new HashSet<uint>(), observer, renderingParameters);
        state.TextState = state.TextState.WithFont(document.FontProvider.GetNamedFont(DefaultFont), DefaultFontSize);

        if (defaultAppearance != null)
        {
            ApplyDefaultAppearance(processor, renderer, host, defaultAppearance.Value, ref state);
        }

        return state;
    }

    /// <summary>
    /// Returns the interactive form's default resources, or those of the document when it has none.
    /// </summary>
    public static PdfResourceNode GetDefaultResources(IPdfDocumentInternal document)
        => document.InteractiveForm?.DefaultResources ?? document.ContentHost.Resources;

    /// <summary>
    /// Fills the area enclosed by the border of <paramref name="borderStyle"/> inside <paramref name="box"/>, with
    /// <paramref name="borderEffect"/> applied, with <paramref name="paint"/>.
    /// </summary>
    /// <param name="processor">The command processor to emit commands to.</param>
    /// <param name="box">The box the border lies inside.</param>
    /// <param name="borderStyle">The border style, or null for a solid border of width 1.</param>
    /// <param name="borderEffect">The border effect.</param>
    /// <param name="paint">The paint the background is filled with.</param>
    public static void DrawBackground(
        IPdfCommandProcessor processor,
        in PdfRectangle box,
        PdfAnnotationBorderStyle? borderStyle,
        in PdfAnnotationBorderEffect borderEffect,
        PdfPaint paint)
    {
        PdfPath backgroundPath = CreateBorderPath(box, borderStyle, GetStrokeStyle(borderStyle).LineWidth, borderEffect);

        processor.Process(new DrawPathCommand(backgroundPath, paint));
    }

    /// <summary>
    /// Strokes a border of <paramref name="borderStyle"/> inside <paramref name="box"/>, with <paramref name="borderEffect"/> applied.
    /// </summary>
    /// <param name="processor">The command processor to emit commands to.</param>
    /// <param name="box">The box the border lies inside.</param>
    /// <param name="borderStyle">The border style, or null for a solid border of width 1.</param>
    /// <param name="borderEffect">The border effect.</param>
    /// <param name="paint">The paint whose color the border is stroked in.</param>
    public static void DrawBorder(
        IPdfCommandProcessor processor,
        in PdfRectangle box,
        PdfAnnotationBorderStyle? borderStyle,
        in PdfAnnotationBorderEffect borderEffect,
        PdfPaint paint)
    {
        PdfStrokeStyle strokeStyle = GetStrokeStyle(borderStyle);
        float lineWidth = strokeStyle.LineWidth;
        if (lineWidth <= 0)
        {
            return;
        }

        PdfPath borderPath;
        if (borderStyle?.StyleType == PdfAnnotationBorderStyleType.Underline)
        {
            borderPath = CreateUnderlinePath(box, lineWidth);
        }
        else
        {
            borderPath = CreateBorderPath(box, borderStyle, lineWidth, borderEffect);
        }

        processor.Process(new DrawPathCommand(borderPath, PdfAnnotationPaintFactory.CreateStrokePaint(paint, strokeStyle, borderEffect)));
    }

    /// <summary>
    /// Draws the band that makes a beveled border look raised and an inset one recessed, lit from the top left: as wide
    /// as the line of the border and directly inside it. Any other border has none.
    /// </summary>
    /// <param name="processor">The command processor to emit commands to.</param>
    /// <param name="borderStyle">The border style, or null for a solid border of width 1.</param>
    /// <param name="outerPath">The outer edge of the band, the inner one of the line.</param>
    /// <param name="innerPath">The inner edge of the band.</param>
    /// <param name="invert">Whether a beveled border looks recessed and an inset one raised.</param>
    public static void DrawBevel(
        IPdfCommandProcessor processor,
        PdfAnnotationBorderStyle? borderStyle,
        PdfPath outerPath,
        PdfPath innerPath,
        bool invert)
    {
        bool isBeveled = borderStyle?.StyleType == PdfAnnotationBorderStyleType.Beveled;
        bool isInset = borderStyle?.StyleType == PdfAnnotationBorderStyleType.Inset;
        PdfRectangle bounds = outerPath.GetBounds();
        float bandWidth = GetStrokeStyle(borderStyle).LineWidth;

        if ((!isBeveled && !isInset) || MathF.Min(bounds.Width, bounds.Height) <= bandWidth * 2f)
        {
            return;
        }

        PdfPathBuilder builder = new();
        builder.AddPath(outerPath);
        builder.AddPath(innerPath);
        PdfPath bandPath = builder.ToPath(PdfPathFillType.EvenOdd);

        PdfPath topLeftArea = PdfAnnotationGeometry.CreateBoxSidesPath(bounds, new PdfPoint(bounds.Left, bounds.Bottom));
        PdfPath bottomRightArea = PdfAnnotationGeometry.CreateBoxSidesPath(bounds, new PdfPoint(bounds.Right, bounds.Top));

        if (isBeveled != invert)
        {
            DrawClipped(processor, bandPath, topLeftArea, PdfAnnotationPaintFactory.CreateLightPaint());
            DrawClipped(processor, bandPath, bottomRightArea, PdfAnnotationPaintFactory.CreateShadePaint());
        }
        else
        {
            DrawClipped(processor, bandPath, topLeftArea, PdfAnnotationPaintFactory.CreateShadePaint());
            DrawClipped(processor, bandPath, bottomRightArea, PdfAnnotationPaintFactory.CreateLightPaint());
        }
    }

    /// <summary>
    /// Returns the stroke style of <paramref name="borderStyle"/>, solid of width 1 when it is null.
    /// </summary>
    public static PdfStrokeStyle GetStrokeStyle(PdfAnnotationBorderStyle? borderStyle) => borderStyle?.StrokeStyle ?? DefaultBorderStrokeStyle;

    /// <summary>
    /// Returns <paramref name="borderStyle"/>, solid of width 1 when it is null, with corners of
    /// <paramref name="cornerRadius"/>.
    /// </summary>
    public static PdfAnnotationBorderStyle CreateBorderStyle(PdfAnnotationBorderStyle? borderStyle, float cornerRadius)
    {
        return new(
            borderStyle?.StyleType ?? PdfAnnotationBorderStyleType.Solid,
            GetStrokeStyle(borderStyle),
            cornerRadius,
            cornerRadius);
    }

    /// <summary>
    /// Draws <paramref name="text"/> from the top of <paramref name="textBox"/> down, wrapped to its width and aligned
    /// by <paramref name="alignment"/>, in the font, size and paint of <paramref name="state"/>, at 12 points when the
    /// size is 0 (auto size).
    /// </summary>
    /// <param name="processor">The command processor to emit commands to.</param>
    /// <param name="renderer">The renderer context.</param>
    /// <param name="document">The document whose fonts the text falls back to.</param>
    /// <param name="state">The graphics state a default appearance set.</param>
    /// <param name="text">The text to draw.</param>
    /// <param name="textBox">The box the text is laid out in.</param>
    /// <param name="alignment">The justification of each line.</param>
    /// <returns>The area the lines take: across the widest line, and from the top of the box down by one line height
    /// per line.</returns>
    public static PdfRectangle DrawText(
        IPdfCommandProcessor processor,
        PdfRenderer renderer,
        IPdfDocumentInternal document,
        PdfGraphicsState state,
        string text,
        in PdfRectangle textBox,
        PdfTextAlignment alignment)
    {
        PdfTextLayoutOptions options = CreateLayoutOptions(state.TextState, alignment);
        options.MaximumWidth = textBox.Width;

        PdfTextLayout layout = CreateTextLayout(document, state, text, options);

        return DrawTextLayout(processor, renderer, state, layout, new PdfPoint(textBox.Left, textBox.Bottom));
    }

    /// <summary>
    /// Draws <paramref name="richText"/> as <see cref="DrawText"/> does, in its own styles. The state and
    /// <paramref name="alignment"/> are for what it does not style.
    /// </summary>
    public static void DrawRichText(
        IPdfCommandProcessor processor,
        PdfRenderer renderer,
        IPdfDocumentInternal document,
        PdfGraphicsState state,
        PdfRichText richText,
        in PdfRectangle textBox,
        PdfTextAlignment alignment)
    {
        PdfTextLayoutOptions options = CreateLayoutOptions(state.TextState, alignment);
        options.MaximumWidth = textBox.Width;

        PdfTextLayout layout = CreateRichTextLayout(document, state, richText, options);

        DrawTextLayout(processor, renderer, state, layout, new PdfPoint(textBox.Left, textBox.Bottom));
    }

    /// <summary>
    /// Returns options with the spacing, scaling and leading of <paramref name="textState"/>.
    /// </summary>
    public static PdfTextLayoutOptions CreateLayoutOptions(PdfTextState textState, PdfTextAlignment alignment)
    {
        PdfTextLayoutOptions options = new()
        {
            Alignment = alignment,
            CharacterSpacing = textState.CharacterSpacing,
            WordSpacing = textState.WordSpacing,
            HorizontalScaling = textState.HorizontalScaling / 100f
        };

        if (textState.Leading > 0)
        {
            options.LineHeight = textState.Leading;
        }

        return options;
    }

    /// <summary>
    /// Lays out <paramref name="text"/> in the font and size of <paramref name="state"/>, from 12 points when the size is
    /// 0 (auto size).
    /// </summary>
    public static PdfTextLayout CreateTextLayout(
        IPdfDocumentInternal document,
        PdfGraphicsState state,
        string text,
        PdfTextLayoutOptions options)
    {
        return new(text, CreateTextStyle(document, state), options);
    }

    /// <summary>
    /// Lays out <paramref name="richText"/>, with the font, size and paint of <paramref name="state"/> where it has none,
    /// 12 points when the size is 0 (auto size).
    /// </summary>
    public static PdfTextLayout CreateRichTextLayout(
        IPdfDocumentInternal document,
        PdfGraphicsState state,
        PdfRichText richText,
        PdfTextLayoutOptions options)
    {
        return PdfRichTextLayoutFactory.Create(richText, CreateTextStyle(document, state), state.FillPaint, document.FontProvider, options);
    }

    /// <summary>
    /// Returns the font and size of <paramref name="state"/>, 12 points when the size is 0 (auto size).
    /// </summary>
    public static PdfTextStyle CreateTextStyle(IPdfDocumentInternal document, PdfGraphicsState state)
    {
        float fontSize = state.TextState.FontSize;

        if (fontSize == 0f)
        {
            fontSize = DefaultFontSize;
        }

        return new PdfTextStyle(GetNamedFont(document, state), fontSize);
    }

    /// <summary>
    /// Draws <paramref name="layout"/> from <paramref name="origin"/>, its top-left corner, down, in the paint of
    /// <paramref name="state"/>, except in styles that have their own.
    /// </summary>
    /// <returns>The area the lines take: across the widest line, and from the top down by one line height per line.</returns>
    public static PdfRectangle DrawTextLayout(
        IPdfCommandProcessor processor,
        PdfRenderer renderer,
        PdfGraphicsState state,
        PdfTextLayout layout,
        in PdfPoint origin)
    {
        PdfTextState textState = state.TextState;
        PdfPaint fillPaint = state.FillPaint;
        PdfMatrix textMatrix = state.TextMatrix;
        float textLeft = float.PositiveInfinity;
        float textRight = float.NegativeInfinity;

        foreach (PdfTextLine line in layout.Lines)
        {
            float lineStart = origin.X + line.Left;
            float baseline = origin.Y - line.Baseline;

            foreach (PdfTextRun run in layout.GetRuns(line))
            {
                state.TextState = textState.WithFont(run.Style.Font, run.FontSize);
                state.FillPaint = run.Style.Paint ?? fillPaint;
                state.TextMatrix = textMatrix.WithTranslation(lineStart + run.Left, baseline + run.Rise);
                renderer.DrawTextSequence(processor, layout.GetGlyphs(run), state, run.Style.Font);

                PdfPath? decorationPath = PdfTextDecorationGeometry.CreatePath(run, layout.GetGlyphs(run), state.TextMatrix);

                if (decorationPath != null)
                {
                    processor.Process(new DrawPathCommand(decorationPath, state.FillPaint));
                }
            }

            textLeft = MathF.Min(textLeft, lineStart);
            textRight = MathF.Max(textRight, lineStart + line.Width);
        }

        state.TextState = textState;
        state.FillPaint = fillPaint;
        state.TextMatrix = textMatrix;

        return new PdfRectangle(textLeft, origin.Y - layout.Height, textRight, origin.Y);
    }

    private static void ApplyDefaultAppearance(
        IPdfCommandProcessor processor,
        PdfRenderer renderer,
        PdfContentHost host,
        in PdfString defaultAppearance,
        ref PdfGraphicsState state)
    {
        IPdfDocumentInternal document = host.Document;
        PdfValueList<PdfContentStreamValue> operandStack = new();
        GraphicsStateOperators graphicsStateOperators = new(renderer, host, processor, operandStack, new Stack<PdfGraphicsState>());
        ColorOperators colorOperators = new(operandStack, host);
        TextOperators textOperators = new(renderer, host, new PdfTextObjectBuffer(processor), operandStack);

        PdfParseContext parseContext = new(defaultAppearance.Value.Span, document);
        PdfParser parser = new(parseContext, document, PdfParserMode.ContentStream);

        while (parser.TryReadContentStreamValue(out PdfContentStreamValue value))
        {
            if (value.Kind != PdfContentStreamValueKind.Operator)
            {
                operandStack.Add(value);
                continue;
            }

            PdfOperator op = value.GetOperator();
            if (IsDefaultAppearanceOperator(op))
            {
                PdfString? fontName = (op == PdfOperator.TextFont) ? GetFontName(operandStack, parseContext) : null;

                bool handled = graphicsStateOperators.ProcessOperator(op, parseContext, ref state)
                    || colorOperators.ProcessOperator(op, parseContext, ref state)
                    || textOperators.ProcessOperator(op, parseContext, ref state);

                if (handled && fontName != null && state.TextState.Font == null)
                {
                    PdfNamedFont font = document.FontProvider.GetNamedFont(PdfFontNames.ParseFontName(fontName.Value.ToString()));
                    state.TextState = state.TextState.WithFont(font, state.TextState.FontSize);
                }
            }

            operandStack.Clear();
        }
    }

    private static PdfPath CreateBorderPath(
        in PdfRectangle box,
        PdfAnnotationBorderStyle? borderStyle,
        float lineWidth,
        in PdfAnnotationBorderEffect borderEffect)
    {
        PdfPath rectanglePath = PdfAnnotationGeometry.CreateRectanglePath(box.Inflate(-lineWidth / 2f), borderStyle);

        return borderEffect.Apply(rectanglePath, lineWidth);
    }

    private static void DrawClipped(IPdfCommandProcessor processor, PdfPath path, PdfPath clipPath, PdfPaint paint)
    {
        processor.Process(SaveStateCommand.Instance);
        processor.ClipPath(clipPath);
        processor.Process(new DrawPathCommand(path, paint));
        processor.Process(RestoreStateCommand.Instance);
    }

    private static PdfPath CreateUnderlinePath(in PdfRectangle box, float lineWidth)
    {
        float lineY = box.Top + (lineWidth / 2f);

        PdfPathBuilder builder = new();
        builder.MoveTo(box.Left, lineY);
        builder.LineTo(box.Right, lineY);

        return builder.ToPath();
    }

    private static PdfNamedFont GetNamedFont(IPdfDocumentInternal document, PdfGraphicsState state)
    {
        if (state.TextState.Font is PdfNamedFont namedFont)
        {
            return namedFont;
        }

        PdfSubstitutionInfo substitutionInfo = state.TextState.Font?.SubstitutionInfo ?? DefaultFont;
        return document.FontProvider.GetNamedFont(substitutionInfo);
    }

    private static PdfString? GetFontName(PdfValueList<PdfContentStreamValue> operandStack, in PdfParseContext parseContext)
    {
        ReadOnlySpan<PdfContentStreamValue> operands = operandStack.Span;
        if (operands.Length < 2)
        {
            return null;
        }

        return operands[operands.Length - 2].GetPdfValue(parseContext).AsName();
    }

    private static bool IsDefaultAppearanceOperator(PdfOperator op)
    {
        switch (op)
        {
            case PdfOperator.LineWidth:
            case PdfOperator.LineCap:
            case PdfOperator.LineJoin:
            case PdfOperator.MiterLimit:
            case PdfOperator.DashPattern:
            case PdfOperator.RenderingIntent:
            case PdfOperator.Flatness:
            case PdfOperator.GraphicsStateParameters:
            case PdfOperator.StrokeColorSpace:
            case PdfOperator.FillColorSpace:
            case PdfOperator.StrokeColor:
            case PdfOperator.StrokeColorN:
            case PdfOperator.FillColor:
            case PdfOperator.FillColorN:
            case PdfOperator.StrokeGray:
            case PdfOperator.FillGray:
            case PdfOperator.StrokeRgb:
            case PdfOperator.FillRgb:
            case PdfOperator.StrokeCmyk:
            case PdfOperator.FillCmyk:
            case PdfOperator.CharacterSpacing:
            case PdfOperator.WordSpacing:
            case PdfOperator.HorizontalScaling:
            case PdfOperator.TextLeading:
            case PdfOperator.TextFont:
            case PdfOperator.TextRenderingMode:
            case PdfOperator.TextRise:
            case PdfOperator.TextMatrix:
                return true;

            default:
                return false;
        }
    }
}

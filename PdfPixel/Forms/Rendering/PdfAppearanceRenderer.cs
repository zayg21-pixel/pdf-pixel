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
using PdfPixel.Text;
using System;
using System.Collections.Generic;

namespace PdfPixel.Forms.Rendering;

/// <summary>
/// Renders the primitives appearances are drawn from: background, border and text in a box, with a default appearance applied.
/// </summary>
internal static class PdfAppearanceRenderer
{
    private const float DefaultFontSize = 12f;
    private const float DefaultFieldCornerRadius = 1f;

    /// <summary>
    /// Acrobat's default resource names for the standard 14 fonts.
    /// </summary>
    private static readonly Dictionary<PdfString, PdfString> ShortFontNames = new()
    {
        [(PdfString)"Helv"u8] = (PdfString)"Helvetica"u8,
        [(PdfString)"HeBo"u8] = (PdfString)"Helvetica-Bold"u8,
        [(PdfString)"HeOb"u8] = (PdfString)"Helvetica-Oblique"u8,
        [(PdfString)"HeBO"u8] = (PdfString)"Helvetica-BoldOblique"u8,
        [(PdfString)"TiRo"u8] = (PdfString)"Times-Roman"u8,
        [(PdfString)"TiBo"u8] = (PdfString)"Times-Bold"u8,
        [(PdfString)"TiIt"u8] = (PdfString)"Times-Italic"u8,
        [(PdfString)"TiBI"u8] = (PdfString)"Times-BoldItalic"u8,
        [(PdfString)"Cour"u8] = (PdfString)"Courier"u8,
        [(PdfString)"CoBo"u8] = (PdfString)"Courier-Bold"u8,
        [(PdfString)"CoOb"u8] = (PdfString)"Courier-Oblique"u8,
        [(PdfString)"CoBO"u8] = (PdfString)"Courier-BoldOblique"u8,
        [(PdfString)"Symb"u8] = (PdfString)"Symbol"u8,
        [(PdfString)"ZaDb"u8] = (PdfString)"ZapfDingbats"u8
    };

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
    /// <param name="page">The page the appearance is drawn on.</param>
    /// <param name="renderer">The renderer context.</param>
    /// <param name="defaultAppearance">The default appearance string, or null when absent.</param>
    /// <param name="renderingParameters">Parameters for PDF page rendering.</param>
    /// <param name="observer">Observer for long-running operations.</param>
    public static PdfGraphicsState CreateState(
        IPdfCommandProcessor processor,
        IPdfPageInternal page,
        PdfRenderer renderer,
        PdfString? defaultAppearance,
        PdfRenderingParameters renderingParameters,
        IPdfExecutionObserver observer)
    {
        IPdfDocumentInternal document = page.Document;
        PdfResourceNode resources = document.InteractiveForm?.DefaultResources ?? document.ContentHost.Resources;
        PdfContentHost host = new(document, resources, structuralParents: null);
        PdfGraphicsState state = new(page.Resources, page.MediaBox, new HashSet<uint>(), observer, renderingParameters);
        state.TextState = state.TextState.WithFont(document.FontProvider.GetNamedFont(DefaultFont), DefaultFontSize);

        if (defaultAppearance != null)
        {
            ApplyDefaultAppearance(processor, renderer, host, defaultAppearance.Value, ref state);
        }

        return state;
    }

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
    /// Returns the stroke style of <paramref name="borderStyle"/>, solid of width 1 when it is null.
    /// </summary>
    public static PdfStrokeStyle GetStrokeStyle(PdfAnnotationBorderStyle? borderStyle) => borderStyle?.StrokeStyle ?? DefaultBorderStrokeStyle;

    /// <summary>
    /// Returns the border style the box of a field is drawn with: <paramref name="borderStyle"/>, with slightly rounded
    /// corners when it has square ones.
    /// </summary>
    public static PdfAnnotationBorderStyle GetFieldBorderStyle(PdfAnnotationBorderStyle? borderStyle)
    {
        if (borderStyle != null && (borderStyle.HasRoundedCorners || borderStyle.StyleType == PdfAnnotationBorderStyleType.Underline))
        {
            return borderStyle;
        }

        return CreateBorderStyle(borderStyle, DefaultFieldCornerRadius);
    }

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
    /// Draws the background and the border of a field, the background up to the outer edge of the border.
    /// </summary>
    public static void DrawFieldBox(
        IPdfCommandProcessor processor,
        in PdfRectangle box,
        PdfAnnotationBorderStyle? borderStyle,
        PdfAppearanceCharacteristics? characteristics)
    {
        PdfPaint? backgroundPaint = PdfAnnotationPaintFactory.ResolvePaint(characteristics?.BackgroundColor);
        PdfPaint? borderPaint = PdfAnnotationPaintFactory.ResolvePaint(characteristics?.BorderColor);
        PdfAnnotationBorderStyle fieldBorderStyle = GetFieldBorderStyle(borderStyle);

        if (backgroundPaint != null)
        {
            PdfPath backgroundPath = CreateFieldBackgroundPath(box, fieldBorderStyle, hasBorder: borderPaint != null);
            processor.Process(new DrawPathCommand(backgroundPath, backgroundPaint));
        }

        if (borderPaint != null)
        {
            DrawBorder(processor, box, fieldBorderStyle, borderEffect: default, borderPaint);
        }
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
        ResolveAutoSize(state);

        PdfTextLayout layout = CreateTextLayout(document, state, text, textBox.Width, alignment);

        return DrawTextLayout(processor, renderer, document, state, layout, new PdfPoint(textBox.Left, textBox.Bottom));
    }

    /// <summary>
    /// Lays out <paramref name="text"/> in the font and size of <paramref name="state"/>, wrapped to
    /// <paramref name="maximumWidth"/> when it is given.
    /// </summary>
    public static PdfTextLayout CreateTextLayout(
        IPdfDocumentInternal document,
        PdfGraphicsState state,
        string text,
        float? maximumWidth,
        PdfTextAlignment alignment)
    {
        PdfNamedFont font = GetNamedFont(document, state);
        PdfTextLayoutOptions options = CreateLayoutOptions(state.TextState, maximumWidth, alignment);

        return new PdfTextLayout(text, font.Shaper, state.TextState.FontSize, options);
    }

    /// <summary>
    /// Sets the font size of <paramref name="state"/> to the largest one <paramref name="text"/> fits
    /// <paramref name="size"/> in without wrapping.
    /// </summary>
    public static void FitFontSize(IPdfDocumentInternal document, PdfGraphicsState state, string text, in PdfSize size)
    {
        state.TextState = state.TextState.WithFontSize(DefaultFontSize);

        PdfTextLayout layout = CreateTextLayout(document, state, text, maximumWidth: null, PdfTextAlignment.Left);
        float scale = Math.Min(size.Width / layout.Width, size.Height / layout.Height);

        state.TextState = state.TextState.WithFontSize(DefaultFontSize * scale);
    }

    /// <summary>
    /// Draws <paramref name="layout"/> from <paramref name="origin"/>, its top-left corner, down, in the font, size and
    /// paint of <paramref name="state"/>.
    /// </summary>
    /// <returns>The area the lines take: across the widest line, and from the top down by one line height per line.</returns>
    public static PdfRectangle DrawTextLayout(
        IPdfCommandProcessor processor,
        PdfRenderer renderer,
        IPdfDocumentInternal document,
        PdfGraphicsState state,
        PdfTextLayout layout,
        in PdfPoint origin)
    {
        PdfNamedFont font = GetNamedFont(document, state);
        PdfMatrix textMatrix = state.TextMatrix;
        float baseline = origin.Y - layout.FirstBaseline;
        float textLeft = float.PositiveInfinity;
        float textRight = float.NegativeInfinity;

        foreach (PdfTextLine line in layout.Lines)
        {
            float lineStart = origin.X + line.Left;

            state.TextMatrix = new PdfMatrix(textMatrix.ScaleX, textMatrix.SkewX, lineStart, textMatrix.SkewY, textMatrix.ScaleY, baseline);
            renderer.DrawTextSequence(processor, layout.GetGlyphs(line), state, font);

            textLeft = MathF.Min(textLeft, lineStart);
            textRight = MathF.Max(textRight, lineStart + line.Width);
            baseline -= layout.LineHeight;
        }

        return new PdfRectangle(textLeft, origin.Y - layout.Height, textRight, origin.Y);
    }

    private static PdfTextLayoutOptions CreateLayoutOptions(PdfTextState textState, float? maximumWidth, PdfTextAlignment alignment)
    {
        PdfTextLayoutOptions options = new()
        {
            MaximumWidth = maximumWidth,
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
                    PdfNamedFont font = document.FontProvider.GetNamedFont(ParseFontName(fontName.Value));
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

    private static PdfPath CreateFieldBackgroundPath(in PdfRectangle box, PdfAnnotationBorderStyle borderStyle, bool hasBorder)
    {
        PdfAnnotationBorderStyle? cornerStyle = borderStyle;

        if (borderStyle.StyleType == PdfAnnotationBorderStyleType.Underline)
        {
            cornerStyle = null;
        }
        else if (hasBorder)
        {
            // The radii of the border are those of the middle of its line.
            cornerStyle = borderStyle.WithCornerOffset(borderStyle.StrokeStyle.LineWidth / 2f);
        }

        return PdfAnnotationGeometry.CreateRectanglePath(box, cornerStyle);
    }

    private static PdfPath CreateUnderlinePath(in PdfRectangle box, float lineWidth)
    {
        float lineY = box.Top + (lineWidth / 2f);

        PdfPathBuilder builder = new();
        builder.MoveTo(box.Left, lineY);
        builder.LineTo(box.Right, lineY);

        return builder.ToPath();
    }

    private static void ResolveAutoSize(PdfGraphicsState state)
    {
        if (state.TextState.FontSize == 0)
        {
            state.TextState = state.TextState.WithFontSize(DefaultFontSize);
        }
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

    private static PdfSubstitutionInfo ParseFontName(in PdfString fontName)
    {
        PdfString baseFont = (ShortFontNames.TryGetValue(fontName, out PdfString fullName)) ? fullName : fontName;

        return PdfSubstitutionInfo.Parse(baseFont, descriptor: null);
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

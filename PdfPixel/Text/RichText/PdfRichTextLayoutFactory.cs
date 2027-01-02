using PdfPixel.Color.ColorSpace;
using PdfPixel.Color.Paint;
using PdfPixel.Fonts;
using PdfPixel.Fonts.Substitution;
using PdfPixel.Text.Layout;
using System;
using System.Collections.Generic;

namespace PdfPixel.Text.RichText;

/// <summary>
/// Lays out rich text.
/// </summary>
internal static class PdfRichTextLayoutFactory
{
    // Of the font size (XFA 3.3, chapter 27).
    private const float ScriptSize = 0.66f;
    private const float SubscriptRise = -0.15f;
    private const float SuperscriptRise = 0.31f;

    /// <summary>
    /// Lays out <paramref name="richText"/>.
    /// </summary>
    /// <param name="richText">The text.</param>
    /// <param name="defaultStyle">The font and size of text that has none.</param>
    /// <param name="paint">The paint of text that has no color; text with one is drawn the same way in that color.</param>
    /// <param name="fontProvider">The provider of the fonts the text names.</param>
    /// <param name="options">The options of the layout. Their alignment is for paragraphs that have none, and for cells.</param>
    public static PdfTextLayout Create(
        PdfRichText richText,
        PdfTextStyle defaultStyle,
        PdfPaint paint,
        FontProvider fontProvider,
        PdfTextLayoutOptions options)
    {
        List<PdfTextSpan> spans = CreateSpans(richText, defaultStyle, paint, fontProvider);
        List<PdfTextParagraph> paragraphs = [];

        foreach (PdfRichTextParagraph paragraph in richText.Paragraphs)
        {
            paragraphs.Add(new PdfTextParagraph(paragraph.TextLength, CreateParagraphStyle(paragraph.Style, options)));
        }

        return new PdfTextLayout(spans, paragraphs, options);
    }

    private static List<PdfTextSpan> CreateSpans(PdfRichText richText, PdfTextStyle defaultStyle, PdfPaint paint, FontProvider fontProvider)
    {
        List<PdfTextSpan> spans = [];
        Dictionary<PdfRichTextStyle, PdfTextStyle> textStyles = [];
        int start = 0;

        while (start < richText.Text.Length)
        {
            PdfRichTextStyle style = richText.Styles[start];
            int end = start + 1;

            while (end < richText.Text.Length && richText.Styles[end] == style)
            {
                end++;
            }

            if (!textStyles.TryGetValue(style, out PdfTextStyle? textStyle))
            {
                textStyle = CreateTextStyle(style, defaultStyle, paint, fontProvider);
                textStyles.Add(style, textStyle);
            }

            spans.Add(new PdfTextSpan(richText.Text.Substring(start, end - start), textStyle));
            start = end;
        }

        if (spans.Count == 0)
        {
            spans.Add(new PdfTextSpan(string.Empty, defaultStyle));
        }

        return spans;
    }

    private static PdfTextStyle CreateTextStyle(PdfRichTextStyle style, PdfTextStyle defaultStyle, PdfPaint paint, FontProvider fontProvider)
    {
        float fontSize = style.FontSize ?? defaultStyle.FontSize;
        float scriptSize = (style.Script == PdfRichTextScript.None) ? fontSize : fontSize * ScriptSize;
        float rise = style.Rise + (GetScriptRise(style.Script) * fontSize);
        PdfPaint? stylePaint = (style.Color == null)
            ? null
            : paint.WithSolidColor(PdfDeviceRgbColorSpaceConverter.Instance, style.Color.Value);

        return new PdfTextStyle(GetFont(style, defaultStyle, fontProvider), scriptSize, stylePaint, rise, style.Decoration);
    }

    private static PdfNamedFont GetFont(PdfRichTextStyle style, PdfTextStyle defaultStyle, FontProvider fontProvider)
    {
        PdfSubstitutionInfo font = (style.FontFamily == null)
            ? defaultStyle.Font.SubstitutionInfo
            : PdfFontNames.ParseFamilyName(style.FontFamily);
        float italicAngle = font.ItalicAngle;

        if (style.IsItalic != null && style.IsItalic != font.IsItalic)
        {
            italicAngle = (style.IsItalic.Value) ?PdfSubstitutionInfo.NominalItalicAngle : 0f;
        }

        return fontProvider.GetNamedFont(new PdfSubstitutionInfo(font.NormalizedStem, style.FontWeight ?? font.Weight, font.Width, italicAngle));
    }

    private static float GetScriptRise(PdfRichTextScript script)
    {
        return script switch
        {
            PdfRichTextScript.None => 0f,
            PdfRichTextScript.Subscript => SubscriptRise,
            PdfRichTextScript.Superscript => SuperscriptRise,
            _ => throw new ArgumentOutOfRangeException(nameof(script))
        };
    }

    private static PdfTextParagraphStyle CreateParagraphStyle(PdfRichTextParagraphStyle style, PdfTextLayoutOptions options)
    {
        PdfTextAlignment alignment = (options.CellWidth == null) ? style.Alignment ?? options.Alignment : options.Alignment;

        return new PdfTextParagraphStyle(
            alignment,
            style.Justification,
            style.LeftMargin,
            style.RightMargin,
            style.FirstLineIndent,
            style.SpaceBefore,
            style.SpaceAfter,
            style.TabInterval,
            style.TabStops,
            lineHeight: style.LineHeight);
    }
}

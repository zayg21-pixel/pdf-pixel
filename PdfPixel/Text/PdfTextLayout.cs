using PdfPixel.Color.Paint;
using PdfPixel.Commands;
using PdfPixel.Fonts;
using PdfPixel.Geometry;
using PdfPixel.Objects;
using System;
using System.Collections.Generic;

namespace PdfPixel.Text;

/// <summary>
/// Unicode text laid out in lines from its top-left corner.
/// </summary>
public sealed class PdfTextLayout
{
    private const uint SpaceCode = 0x20;

    private static readonly string[] LineBreaks = ["\r\n", "\r", "\n"];

    private const int FontSizeSearchSteps = 10;

    private readonly PdfValueList<ShapedGlyph> _glyphs = new();
    private readonly List<PdfTextLine> _lines = [];
    private float _characterSpacing;
    private float _wordSpacing;
    private float _horizontalScale;
    private float? _cellWidth;

    internal PdfTextLayout(string text, PdfTextShaper shaper, float fontSize, PdfTextLayoutOptions options)
    {
        Metrics = shaper.Metrics;

        PdfCharacterInfo[][] paragraphs = Array.ConvertAll(text.Split(LineBreaks, StringSplitOptions.None), shaper.Shape);

        BreakLines(paragraphs, FitFontSize(paragraphs, fontSize, options), options);

        float alignmentWidth = options.MaximumWidth ?? Width;

        foreach (PdfTextLine line in _lines)
        {
            line.Align(options.Alignment, alignmentWidth);
        }
    }

    /// <summary>
    /// Gets the size of the font.
    /// </summary>
    public float FontSize { get; private set; }

    /// <summary>
    /// Gets the metrics of the font, in em-relative units.
    /// </summary>
    public PdfFontMetrics Metrics { get; }

    /// <summary>
    /// Gets the distance between baselines.
    /// </summary>
    public float LineHeight { get; private set; }

    /// <summary>
    /// Gets the width of the widest line.
    /// </summary>
    public float Width { get; private set; }

    /// <summary>
    /// Gets the height from the ascent of the first line to the descent of the last one.
    /// </summary>
    public float Height => ((_lines.Count - 1) * LineHeight) + ((Metrics.Ascent - Metrics.Descent) * FontSize);

    /// <summary>
    /// Gets the distance from the top to the baseline of the first line.
    /// </summary>
    public float FirstBaseline => Metrics.Ascent * FontSize;

    internal IReadOnlyList<PdfTextLine> Lines => _lines;

    internal ReadOnlySpan<ShapedGlyph> GetGlyphs(PdfTextLine line) => _glyphs.Span.Slice(line.GlyphStart, line.GlyphCount);

    /// <summary>
    /// Draws the lines together, as one object.
    /// </summary>
    /// <param name="processor">The command processor to emit commands to.</param>
    /// <param name="matrix">The matrix from the space of the layout, y down from its top-left corner.</param>
    /// <param name="paint">The paint the text is drawn with.</param>
    internal void Draw(IPdfCommandProcessor processor, in PdfMatrix matrix, PdfPaint paint)
    {
        ShapedGlyph[] glyphs = _glyphs.Span.ToArray();
        float lineOffset = 0f;

        foreach (PdfTextLine line in _lines)
        {
            float lineLeft = line.Left / _horizontalScale;
            int lineEnd = line.GlyphStart + line.GlyphCount;

            for (int index = line.GlyphStart; index < lineEnd; index++)
            {
                ShapedGlyph glyph = glyphs[index];
                glyphs[index] = new ShapedGlyph(
                    glyph.CharacterInfo,
                    glyph.IsCharacterStart,
                    glyph.GlyphId,
                    glyph.Advance,
                    glyph.Scale,
                    lineLeft + glyph.X,
                    lineOffset);
            }

            lineOffset += LineHeight / FontSize;
        }

        PdfMatrix textMatrix = PdfMatrix.CreateScaleTranslation(_horizontalScale, FontSize, 0f, FirstBaseline);

        processor.Process(new DrawShapedTextCommand(PdfMatrix.Concat(matrix, textMatrix), glyphs, paint));
    }

    private float FitFontSize(PdfCharacterInfo[][] paragraphs, float fontSize, PdfTextLayoutOptions options)
    {
        float largestSize = GetLargestFontSize(paragraphs, options);

        switch (options.FontSizeFit)
        {
            case PdfTextFontSizeFit.None:
                return fontSize;

            case PdfTextFontSizeFit.Shrink:
            {
                largestSize = Math.Min(largestSize, fontSize);
                break;
            }
            case PdfTextFontSizeFit.Fill:
            {
                largestSize = (float.IsPositiveInfinity(largestSize)) ? fontSize : largestSize;
                break;
            }
            default:
                throw new NotSupportedException($"Font size fit {options.FontSizeFit} is not supported.");
        }

        if (options.WrapLines && options.MaximumWidth != null && options.MaximumHeight != null)
        {
            largestSize = FitWrappedFontSize(paragraphs, largestSize, options);
        }

        return Math.Max(largestSize, options.MinimumFontSize);
    }

    private float FitWrappedFontSize(PdfCharacterInfo[][] paragraphs, float largestSize, PdfTextLayoutOptions options)
    {
        if (largestSize <= options.MinimumFontSize)
        {
            return largestSize;
        }

        BreakLines(paragraphs, largestSize, options);

        if (Height <= options.MaximumHeight)
        {
            return largestSize;
        }

        float fittingSize = options.MinimumFontSize;
        float exceedingSize = largestSize;

        for (int step = 0; step < FontSizeSearchSteps; step++)
        {
            float middleSize = (fittingSize + exceedingSize) / 2f;
            BreakLines(paragraphs, middleSize, options);

            if (Height <= options.MaximumHeight)
            {
                fittingSize = middleSize;
            }
            else
            {
                exceedingSize = middleSize;
            }
        }

        return fittingSize;
    }

    /// <summary>
    /// Returns the largest size the paragraphs fit at when each takes one line, infinite when nothing limits it.
    /// </summary>
    private float GetLargestFontSize(PdfCharacterInfo[][] paragraphs, PdfTextLayoutOptions options)
    {
        float largestSize = float.PositiveInfinity;

        if (options.MaximumHeight != null)
        {
            int lineGapCount = paragraphs.Length - 1;
            float fixedHeight = lineGapCount * (options.LineHeight ?? 0f);
            float relativeHeight = Metrics.Ascent - Metrics.Descent;

            if (options.LineHeight == null)
            {
                relativeHeight += lineGapCount * Metrics.LineHeight;
            }

            largestSize = (options.MaximumHeight.Value - fixedHeight) / relativeHeight;
        }

        if (options.CellWidth != null || (options.MaximumWidth != null && !options.WrapLines))
        {
            foreach (PdfCharacterInfo[] paragraph in paragraphs)
            {
                largestSize = Math.Min(largestSize, GetLargestFontSizeByWidth(paragraph, options));
            }
        }

        return largestSize;
    }

    private static float GetLargestFontSizeByWidth(PdfCharacterInfo[] paragraph, PdfTextLayoutOptions options)
    {
        float relativeWidth = 0f;
        float widestCharacter = 0f;
        float spacing = 0f;

        foreach (PdfCharacterInfo character in paragraph)
        {
            relativeWidth += character.Advancement;
            widestCharacter = Math.Max(widestCharacter, character.Advancement);
            spacing += options.CharacterSpacing;

            if (character.CharacterCode.Value == SpaceCode)
            {
                spacing += options.WordSpacing;
            }
        }

        if (relativeWidth <= 0f)
        {
            return float.PositiveInfinity;
        }

        if (options.CellWidth != null)
        {
            return options.CellWidth.Value / (widestCharacter * options.HorizontalScaling);
        }

        return ((options.MaximumWidth / options.HorizontalScaling) - spacing) / relativeWidth ?? float.PositiveInfinity;
    }

    private void BreakLines(PdfCharacterInfo[][] paragraphs, float fontSize, PdfTextLayoutOptions options)
    {
        FontSize = fontSize;
        LineHeight = options.LineHeight ?? Metrics.LineHeight * fontSize;
        Width = 0f;
        _characterSpacing = options.CharacterSpacing / fontSize;
        _wordSpacing = options.WordSpacing / fontSize;
        _horizontalScale = fontSize * options.HorizontalScaling;
        _cellWidth = options.CellWidth / _horizontalScale;
        _glyphs.Clear();
        _lines.Clear();

        float? wrapWidth = (options.WrapLines) ?options.MaximumWidth : null;

        foreach (PdfCharacterInfo[] paragraph in paragraphs)
        {
            AddLines(paragraph, wrapWidth);
        }
    }

    private void AddLines(in ReadOnlySpan<PdfCharacterInfo> paragraph, float? maximumWidth)
    {
        if (maximumWidth == null)
        {
            AddLine(paragraph);
            return;
        }

        int wordEnd = FindWordEnd(paragraph, 0);
        int lineStart = AddBrokenWord(paragraph, 0, wordEnd, maximumWidth.Value);
        int lineEnd = wordEnd;

        while (lineEnd < paragraph.Length)
        {
            int wordStart = lineEnd + 1;
            wordEnd = FindWordEnd(paragraph, wordStart);

            if (Measure(paragraph.Slice(lineStart, wordEnd - lineStart)) > maximumWidth.Value)
            {
                AddLine(paragraph.Slice(lineStart, lineEnd - lineStart));
                lineStart = AddBrokenWord(paragraph, wordStart, wordEnd, maximumWidth.Value);
            }

            lineEnd = wordEnd;
        }

        AddLine(paragraph.Slice(lineStart, lineEnd - lineStart));
    }

    private int AddBrokenWord(in ReadOnlySpan<PdfCharacterInfo> paragraph, int wordStart, int wordEnd, float maximumWidth)
    {
        int partStart = wordStart;

        while (wordEnd - partStart > 1 && Measure(paragraph.Slice(partStart, wordEnd - partStart)) > maximumWidth)
        {
            int partLength = 1;

            while (Measure(paragraph.Slice(partStart, partLength + 1)) <= maximumWidth)
            {
                partLength++;
            }

            AddLine(paragraph.Slice(partStart, partLength));
            partStart += partLength;
        }

        return partStart;
    }

    private void AddLine(in ReadOnlySpan<PdfCharacterInfo> characters)
    {
        int glyphStart = _glyphs.Count;
        float x = 0f;

        foreach (PdfCharacterInfo character in characters)
        {
            float advance = GetAdvance(character);
            float glyphX = (_cellWidth == null) ? x : x + ((advance - character.Advancement) / 2f);

            _glyphs.Add(new ShapedGlyph(character, isCharacterStart: true, character.Gid[0], advance, character.XScale, glyphX, 0f));
            x += advance;
        }

        float width = x * _horizontalScale;

        _lines.Add(new PdfTextLine(glyphStart, characters.Length, width));
        Width = Math.Max(Width, width);
    }

    private float Measure(in ReadOnlySpan<PdfCharacterInfo> characters)
    {
        float width = 0f;

        foreach (PdfCharacterInfo character in characters)
        {
            width += GetAdvance(character);
        }

        return width * _horizontalScale;
    }

    private float GetAdvance(in PdfCharacterInfo character)
    {
        if (_cellWidth != null)
        {
            return _cellWidth.Value;
        }

        float advance = character.Advancement + _characterSpacing;

        return (character.CharacterCode.Value == SpaceCode) ? advance + _wordSpacing : advance;
    }

    private static int FindWordEnd(in ReadOnlySpan<PdfCharacterInfo> paragraph, int start)
    {
        int index = start;

        while (index < paragraph.Length && paragraph[index].CharacterCode.Value != SpaceCode)
        {
            index++;
        }

        return index;
    }
}

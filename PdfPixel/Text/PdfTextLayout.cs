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

    private const int FontSizeSearchSteps = 10;

    // Of the font size: text whose size was fitted can exceed its area by a rounding error.
    private const float FitTolerance = 0.001f;

    private readonly string _text;
    private readonly PdfValueList<ShapedGlyph> _glyphs = new();
    private readonly List<PdfTextLine> _lines = [];
    private float _characterSpacing;
    private float _wordSpacing;
    private float _horizontalScale;
    private float? _cellWidth;
    private int _textPosition;

    internal PdfTextLayout(string text, PdfTextShaper shaper, float fontSize, PdfTextLayoutOptions options)
    {
        _text = text;
        Metrics = shaper.Metrics;

        PdfCharacterInfo[][] paragraphs = Array.ConvertAll(PdfTextCharacters.SplitLines(text), shaper.Shape);

        BreakLines(paragraphs, FitFontSize(paragraphs, fontSize, options), options);

        float alignmentWidth = options.MaximumWidth ?? Width;

        foreach (PdfTextLine line in _lines)
        {
            line.Align(options.Alignment, alignmentWidth);
        }

        float tolerance = FitTolerance * FontSize;
        bool exceedsWidth = Width > options.MaximumWidth + tolerance;
        bool exceedsHeight = Height > options.MaximumHeight + tolerance;
        Fits = !exceedsWidth && !exceedsHeight;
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

    /// <summary>
    /// Gets whether the lines fit into the maximum width and height.
    /// </summary>
    public bool Fits { get; }

    /// <summary>
    /// Gets the lines from top to bottom, at least one.
    /// </summary>
    public IReadOnlyList<PdfTextLine> Lines => _lines;

    /// <summary>
    /// Returns the line a caret at <paramref name="textIndex"/> is in. Where a word is broken, that is the line its next
    /// part starts.
    /// </summary>
    /// <param name="textIndex">The index in the text; one outside of it counts as its start or end.</param>
    public PdfTextLine GetLine(int textIndex)
    {
        PdfTextLine caretLine = _lines[0];

        foreach (PdfTextLine line in _lines)
        {
            if (line.TextStart > textIndex)
            {
                break;
            }

            caretLine = line;
        }

        return caretLine;
    }

    /// <summary>
    /// Returns the place of a caret before the character at <paramref name="textIndex"/>: a rectangle without width, as high
    /// as the line. In cells, it is right after the character before it, or in the middle of the first cell without text.
    /// </summary>
    /// <param name="textIndex">The index in the text; one outside of it counts as its start or end.</param>
    public PdfRectangle GetCaretBounds(int textIndex)
    {
        PdfTextLine line = GetLine(textIndex);
        float x = GetX(line, textIndex, isCaret: true);

        return new PdfRectangle(x, line.Top, x, line.Top + line.Height);
    }

    /// <summary>
    /// Returns the index in the text of the caret place nearest to <paramref name="point"/>, in the line nearest to it.
    /// </summary>
    /// <param name="point">The point, from the top-left corner of the layout, y down; it can be outside of it.</param>
    public int GetTextIndex(in PdfPoint point)
    {
        PdfTextLine line = GetNearestLine(point.Y);
        float x = line.Left;
        int textIndex = line.TextStart;

        foreach (ShapedGlyph glyph in GetGlyphs(line))
        {
            float advance = glyph.Advance * _horizontalScale;

            if (point.X < x + (advance / 2f))
            {
                break;
            }

            x += advance;
            textIndex += PdfTextCharacters.GetLength(glyph.CharacterInfo.CharacterCode.Value);
        }

        // The end of a line that breaks a word is the start of the next line.
        if (textIndex > line.TextStart && GetLine(textIndex) != line)
        {
            return PdfTextCharacters.GetPreviousIndex(_text, textIndex);
        }

        return textIndex;
    }

    /// <summary>
    /// Returns the areas of a part of the text, one for each line it has characters in.
    /// </summary>
    /// <param name="textStart">The index in the text the part starts at.</param>
    /// <param name="textLength">The length of the part.</param>
    public IReadOnlyList<PdfRectangle> GetBounds(int textStart, int textLength)
    {
        List<PdfRectangle> bounds = [];
        int textEnd = textStart + textLength;

        foreach (PdfTextLine line in _lines)
        {
            int start = Math.Max(textStart, line.TextStart);
            int end = Math.Min(textEnd, line.TextStart + line.TextLength);

            if (start < end)
            {
                bounds.Add(new PdfRectangle(GetX(line, start, isCaret: false), line.Top, GetX(line, end, isCaret: false), line.Top + line.Height));
            }
        }

        return bounds;
    }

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

        foreach (PdfTextLine line in _lines)
        {
            float lineLeft = line.Left / _horizontalScale;
            float lineOffset = line.Top / FontSize;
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
        _textPosition = 0;

        float? wrapWidth = (options.WrapLines) ?options.MaximumWidth : null;

        foreach (PdfCharacterInfo[] paragraph in paragraphs)
        {
            AddLines(paragraph, wrapWidth);

            _textPosition = PdfTextCharacters.GetNextIndex(_text, _textPosition);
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
                _textPosition++;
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
        int textStart = _textPosition;
        float x = 0f;

        foreach (PdfCharacterInfo character in characters)
        {
            float advance = GetAdvance(character);
            float glyphX = x + GetCellOffset(character.Advancement);

            _glyphs.Add(new ShapedGlyph(character, isCharacterStart: true, character.Gid[0], advance, character.XScale, glyphX, 0f));
            x += advance;
            _textPosition += PdfTextCharacters.GetLength(character.CharacterCode.Value);
        }

        float top = _lines.Count * LineHeight;
        float width = x * _horizontalScale;
        float height = (Metrics.Ascent - Metrics.Descent) * FontSize;

        _lines.Add(new PdfTextLine(textStart, _textPosition - textStart, glyphStart, characters.Length, top, width, height));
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

    private PdfTextLine GetNearestLine(float y)
    {
        for (int index = 0; index < _lines.Count - 1; index++)
        {
            float lineBottom = _lines[index].Top + _lines[index].Height;

            if (y < (lineBottom + _lines[index + 1].Top) / 2f)
            {
                return _lines[index];
            }
        }

        return _lines[_lines.Count - 1];
    }

    /// <summary>
    /// Returns the place between the characters before and after <paramref name="textIndex"/>: the edge of the cell, or for a
    /// caret, next to the character.
    /// </summary>
    private float GetX(PdfTextLine line, int textIndex, bool isCaret)
    {
        ReadOnlySpan<ShapedGlyph> glyphs = GetGlyphs(line);
        float x = line.Left;
        float caretOffset = GetCellOffset((glyphs.Length > 0) ? glyphs[0].CharacterInfo.Advancement : 0f);
        int characterEnd = line.TextStart;

        foreach (ShapedGlyph glyph in glyphs)
        {
            characterEnd += PdfTextCharacters.GetLength(glyph.CharacterInfo.CharacterCode.Value);

            if (characterEnd > textIndex)
            {
                break;
            }

            x += glyph.Advance * _horizontalScale;
            caretOffset = -GetCellOffset(glyph.CharacterInfo.Advancement);
        }

        return isCaret ? x + (caretOffset * _horizontalScale) : x;
    }

    /// <summary>
    /// Returns the distance from the edges of a cell to a character centered in it, which is 0 without cells.
    /// </summary>
    private float GetCellOffset(float characterWidth) => (_cellWidth == null) ? 0f : (_cellWidth.Value - characterWidth) / 2f;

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

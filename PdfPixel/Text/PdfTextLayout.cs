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

        PdfCharacterInfo[][] paragraphs = Array.ConvertAll(text.Split(LineBreaks, StringSplitOptions.None), shaper.Shape);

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
    /// as the line.
    /// </summary>
    /// <param name="textIndex">The index in the text; one outside of it counts as its start or end.</param>
    public PdfRectangle GetCaretBounds(int textIndex)
    {
        PdfTextLine line = GetLine(textIndex);
        float x = GetX(line, textIndex);

        return new PdfRectangle(x, line.Top, x, line.Top + line.Height);
    }

    /// <summary>
    /// Returns the index in the text of the caret place nearest to <paramref name="point"/>.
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
            textIndex += GetTextLength(glyph.CharacterInfo);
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
                bounds.Add(new PdfRectangle(GetX(line, start), line.Top, GetX(line, end), line.Top + line.Height));
            }
        }

        return bounds;
    }

    /// <summary>
    /// Returns the index after the character or the line break at <paramref name="textIndex"/>, or the end of the text.
    /// </summary>
    /// <param name="textIndex">The index in the text.</param>
    public int GetNextIndex(int textIndex)
    {
        int index = Math.Max(textIndex, 0);

        if (index >= _text.Length)
        {
            return _text.Length;
        }

        return index + GetStepLength(index);
    }

    /// <summary>
    /// Returns the index of the character or the line break before <paramref name="textIndex"/>, or the start of the text.
    /// </summary>
    /// <param name="textIndex">The index in the text.</param>
    public int GetPreviousIndex(int textIndex)
    {
        int index = Math.Min(textIndex, _text.Length);

        if (index <= 1)
        {
            return 0;
        }

        return (GetStepLength(index - 2) == 2) ? index - 2 : index - 1;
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

            if (_textPosition < _text.Length)
            {
                _textPosition += GetStepLength(_textPosition);
            }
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
            float glyphX = (_cellWidth == null) ? x : x + ((advance - character.Advancement) / 2f);

            _glyphs.Add(new ShapedGlyph(character, isCharacterStart: true, character.Gid[0], advance, character.XScale, glyphX, 0f));
            x += advance;
            _textPosition += GetTextLength(character);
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

    private float GetX(PdfTextLine line, int textIndex)
    {
        float x = line.Left;
        int characterEnd = line.TextStart;

        foreach (ShapedGlyph glyph in GetGlyphs(line))
        {
            characterEnd += GetTextLength(glyph.CharacterInfo);

            if (characterEnd > textIndex)
            {
                break;
            }

            x += glyph.Advance * _horizontalScale;
        }

        return x;
    }

    /// <summary>
    /// Returns the length of the code point or the line break at <paramref name="textIndex"/>.
    /// </summary>
    private int GetStepLength(int textIndex)
    {
        if (_text[textIndex] == '\r' && textIndex + 1 < _text.Length && _text[textIndex + 1] == '\n')
        {
            return 2;
        }

        _ = _text.GetCodePoint(textIndex, out int length);

        return length;
    }

    private static int GetTextLength(in PdfCharacterInfo character) => (character.CharacterCode.Value > char.MaxValue) ? 2 : 1;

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

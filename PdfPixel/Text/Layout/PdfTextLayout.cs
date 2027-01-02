using PdfPixel.Color.Paint;
using PdfPixel.Commands;
using PdfPixel.Fonts;
using PdfPixel.Geometry;
using PdfPixel.Objects;
using System;
using System.Collections.Generic;
using System.Linq;

namespace PdfPixel.Text.Layout;

/// <summary>
/// Unicode text laid out in lines from its top-left corner.
/// </summary>
public sealed class PdfTextLayout
{
    private const uint SpaceCode = 0x20;
    private const uint TabCode = 0x09;

    private const int FontSizeSearchSteps = 10;

    // Of the font size: text whose size was fitted can exceed its area by a rounding error.
    private const float FitTolerance = 0.001f;

    private readonly string _text;
    private readonly float _largestStyleSize;
    private readonly List<PdfTextStyle> _styles = [];
    private readonly PdfValueList<ShapedGlyph> _glyphs = new();
    private readonly PdfValueList<PdfTextRun> _runs = new();
    private readonly List<PdfTextLine> _lines = [];
    private readonly PdfTextLayoutOptions _options;
    private float _nextLineTop;
    private float _lineIndent;
    private float _lineSpaceBefore;
    private int _textPosition;

    internal PdfTextLayout(string text, PdfTextStyle style, PdfTextLayoutOptions options)
        : this(
            [new PdfTextSpan(text, style)],
            [new PdfTextParagraph(text.Length, new PdfTextParagraphStyle(options.Alignment))],
            options)
    {
    }

    /// <summary>
    /// Lays out the text of <paramref name="spans"/>, split into <paramref name="paragraphs"/>. There is at least one of each.
    /// Fitting the font size keeps the proportions of the sizes of the spans. The paragraphs have their own alignment, used
    /// in place of <see cref="PdfTextLayoutOptions.Alignment"/>.
    /// </summary>
    internal PdfTextLayout(IReadOnlyList<PdfTextSpan> spans, IReadOnlyList<PdfTextParagraph> paragraphs, PdfTextLayoutOptions options)
    {
        _options = options;
        _text = string.Concat(spans.Select(span => span.Text));
        _largestStyleSize = spans.Max(span => span.Style.FontSize);

        foreach (PdfTextSpan span in spans)
        {
            if (!_styles.Contains(span.Style))
            {
                _styles.Add(span.Style);
            }
        }

        List<PdfTextSegment> segments = CreateSegments(spans, paragraphs);

        BreakLines(segments, FitFontSize(segments));

        float alignmentWidth = options.MaximumWidth ?? Width;

        foreach (PdfTextLine line in _lines)
        {
            line.Align(alignmentWidth);
        }

        float tolerance = FitTolerance * FontSize;
        bool exceedsWidth = Width > options.MaximumWidth + tolerance;
        bool exceedsHeight = Height > options.MaximumHeight + tolerance;
        Fits = !exceedsWidth && !exceedsHeight;
    }

    /// <summary>
    /// Gets the size of the font, the largest one when there are several.
    /// </summary>
    public float FontSize { get; private set; }

    /// <summary>
    /// Gets the width of the widest line, with the margins of its paragraph.
    /// </summary>
    public float Width { get; private set; }

    /// <summary>
    /// Gets the height from the ascent of the first line to the descent of the last one, with the space before and after them.
    /// </summary>
    public float Height
    {
        get
        {
            PdfTextLine lastLine = _lines[_lines.Count - 1];

            return lastLine.Top + lastLine.Height + lastLine.ParagraphStyle.SpaceAfter;
        }
    }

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
        var isFound = false;

        foreach (PdfTextRun run in GetRuns(line))
        {
            foreach (ShapedGlyph glyph in GetGlyphs(run))
            {
                float advance = glyph.Advance * run.HorizontalScale;

                if (point.X < x + (advance / 2f))
                {
                    isFound = true;
                    break;
                }

                x += advance;
                textIndex += PdfTextCharacters.GetLength(glyph.CharacterInfo.CharacterCode.Value);
            }

            if (isFound)
            {
                break;
            }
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

    internal ReadOnlySpan<PdfTextRun> GetRuns(PdfTextLine line) => _runs.Span.Slice(line.RunStart, line.RunCount);

    internal ReadOnlySpan<ShapedGlyph> GetGlyphs(in PdfTextRun run) => _glyphs.Span.Slice(run.GlyphStart, run.GlyphCount);

    /// <summary>
    /// Draws the lines together, as one object for each style, then the lines under and through them.
    /// </summary>
    /// <param name="processor">The command processor to emit commands to.</param>
    /// <param name="matrix">The matrix from the space of the layout, y down from its top-left corner.</param>
    /// <param name="paint">The paint the text is drawn with, except in styles that have their own.</param>
    internal void Draw(IPdfCommandProcessor processor, in PdfMatrix matrix, PdfPaint paint)
    {
        foreach (PdfTextStyle style in _styles)
        {
            float fontSize = GetFontSize(style, FontSize);
            PdfMatrix textMatrix = PdfMatrix.CreateScale(fontSize * _options.HorizontalScaling, fontSize);

            processor.Process(new DrawShapedTextCommand(PdfMatrix.Concat(matrix, textMatrix), PlaceGlyphs(style), style.Paint ?? paint));
        }

        foreach (PdfTextLine line in _lines)
        {
            foreach (PdfTextRun run in GetRuns(line))
            {
                PdfMatrix runMatrix = PdfMatrix.CreateScaleTranslation(1f, -1f, line.Left + run.Left, line.Baseline - run.Rise);
                PdfPath? decorationPath = PdfTextDecorationGeometry.CreatePath(run, GetGlyphs(run), PdfMatrix.Concat(matrix, runMatrix));

                if (decorationPath != null)
                {
                    processor.Process(new DrawPathCommand(decorationPath, run.Style.Paint ?? paint));
                }
            }
        }
    }

    private ShapedGlyph[] PlaceGlyphs(PdfTextStyle style)
    {
        PdfValueList<ShapedGlyph> glyphs = new();

        foreach (PdfTextLine line in _lines)
        {
            foreach (PdfTextRun run in GetRuns(line))
            {
                if (run.Style != style)
                {
                    continue;
                }

                float left = (line.Left + run.Left) / run.HorizontalScale;
                float baseline = (line.Baseline - run.Rise) / run.FontSize;

                foreach (ShapedGlyph glyph in GetGlyphs(run))
                {
                    glyphs.Add(new ShapedGlyph(
                        glyph.CharacterInfo,
                        glyph.IsCharacterStart,
                        glyph.GlyphId,
                        glyph.Advance,
                        glyph.Scale,
                        left + glyph.X,
                        baseline));
                }
            }
        }

        return glyphs.Span.ToArray();
    }

    private List<PdfTextSegment> CreateSegments(IReadOnlyList<PdfTextSpan> spans, IReadOnlyList<PdfTextParagraph> paragraphs)
    {
        List<PdfTextSegment> segments = [];
        string[] segmentTexts = PdfTextCharacters.SplitLines(_text);
        int spanIndex = 0;
        int spanEnd = spans[0].Text.Length;
        int paragraphIndex = 0;
        int paragraphStart = 0;
        int paragraphEnd = paragraphs[0].TextLength;
        int position = 0;

        for (int segmentIndex = 0; segmentIndex < segmentTexts.Length; segmentIndex++)
        {
            int segmentEnd = position + segmentTexts[segmentIndex].Length;
            PdfValueList<PdfTextLayoutCharacter> characters = new();

            while (spanEnd <= position && spanIndex < spans.Count - 1)
            {
                spanIndex++;
                spanEnd += spans[spanIndex].Text.Length;
            }

            while (paragraphEnd <= position && paragraphIndex < paragraphs.Count - 1)
            {
                paragraphIndex++;
                paragraphStart = paragraphEnd;
                paragraphEnd += paragraphs[paragraphIndex].TextLength;
            }

            PdfTextStyle segmentStyle = spans[spanIndex].Style;
            bool isParagraphStart = position == paragraphStart;

            while (position < segmentEnd)
            {
                while (spanEnd <= position)
                {
                    spanIndex++;
                    spanEnd += spans[spanIndex].Text.Length;
                }

                PdfTextStyle style = spans[spanIndex].Style;
                int partEnd = Math.Min(spanEnd, segmentEnd);

                foreach (PdfCharacterInfo character in style.Font.Shaper.Shape(_text.Substring(position, partEnd - position)))
                {
                    characters.Add(new PdfTextLayoutCharacter(character, style));
                }

                position = partEnd;
            }

            position = PdfTextCharacters.GetNextIndex(_text, position);

            bool isParagraphEnd = (paragraphIndex < paragraphs.Count - 1)
                ? position >= paragraphEnd
                : segmentIndex == segmentTexts.Length - 1;

            segments.Add(new PdfTextSegment(
                characters.Span.ToArray(),
                segmentStyle,
                paragraphs[paragraphIndex].Style,
                isParagraphStart,
                isParagraphEnd));
        }

        return segments;
    }

    /// <summary>
    /// Returns the size of <paramref name="style"/> when the largest one is <paramref name="largestSize"/>.
    /// </summary>
    private float GetFontSize(PdfTextStyle style, float largestSize) => style.FontSize / _largestStyleSize * largestSize;

    private float GetRise(PdfTextStyle style, float largestSize) => style.Rise / _largestStyleSize * largestSize;

    private float FitFontSize(List<PdfTextSegment> segments)
    {
        float largestSize = GetLargestFontSize(segments);

        switch (_options.FontSizeFit)
        {
            case PdfTextFontSizeFit.None:
                return _largestStyleSize;

            case PdfTextFontSizeFit.Shrink:
            {
                largestSize = Math.Min(largestSize, _largestStyleSize);
                break;
            }
            case PdfTextFontSizeFit.Fill:
            {
                largestSize = (float.IsPositiveInfinity(largestSize)) ? _largestStyleSize : largestSize;
                break;
            }
            default:
                throw new NotSupportedException($"Font size fit {_options.FontSizeFit} is not supported.");
        }

        // Neither the number of wrapped lines nor the width of tabs is proportional to the font size.
        bool isSearched = (_options.WrapLines) ? _options.MaximumHeight != null : segments.Any(HasTabs);

        if (_options.MaximumWidth != null && isSearched)
        {
            largestSize = SearchFontSize(segments, largestSize);
        }

        return Math.Max(largestSize, _options.MinimumFontSize);
    }

    private float SearchFontSize(List<PdfTextSegment> segments, float largestSize)
    {
        if (largestSize <= _options.MinimumFontSize)
        {
            return largestSize;
        }

        BreakLines(segments, largestSize);

        if (AreLinesFitting())
        {
            return largestSize;
        }

        float fittingSize = _options.MinimumFontSize;
        float exceedingSize = largestSize;

        for (int step = 0; step < FontSizeSearchSteps; step++)
        {
            float middleSize = (fittingSize + exceedingSize) / 2f;
            BreakLines(segments, middleSize);

            if (AreLinesFitting())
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

    private bool AreLinesFitting()
    {
        bool isHeightFitting = _options.MaximumHeight == null || Height <= _options.MaximumHeight;
        bool isWidthFitting = _options.WrapLines || Width <= _options.MaximumWidth;

        return isHeightFitting && isWidthFitting;
    }

    /// <summary>
    /// Returns the largest size the segments fit at when each takes one line and tabs take no width, infinite when nothing
    /// limits it.
    /// </summary>
    private float GetLargestFontSize(List<PdfTextSegment> segments)
    {
        float largestSize = float.PositiveInfinity;

        if (_options.MaximumHeight != null)
        {
            largestSize = GetLargestFontSizeByHeight(segments, _options.MaximumHeight.Value);
        }

        if (_options.CellWidth != null || (_options.MaximumWidth != null && !_options.WrapLines))
        {
            foreach (PdfTextSegment segment in segments)
            {
                largestSize = Math.Min(largestSize, GetLargestFontSizeByWidth(segment));
            }
        }

        return largestSize;
    }

    private float GetLargestFontSizeByHeight(List<PdfTextSegment> segments, float maximumHeight)
    {
        PdfTextLineMetrics metrics = GetLineMetrics(segments[0].Characters, segments[0].Style, largestSize: 1f);
        float fixedHeight = segments[0].ParagraphStyle.SpaceBefore + segments[segments.Count - 1].ParagraphStyle.SpaceAfter;
        float relativeHeight = metrics.Ascent;

        for (int index = 1; index < segments.Count; index++)
        {
            PdfTextLineMetrics nextMetrics = GetLineMetrics(segments[index].Characters, segments[index].Style, largestSize: 1f);

            if (segments[index].IsParagraphStart)
            {
                fixedHeight += GetSpaceBetween(segments[index - 1].ParagraphStyle, segments[index].ParagraphStyle);
            }

            float? lineHeight = GetLineHeight(segments[index].ParagraphStyle);

            if (lineHeight == null)
            {
                relativeHeight += metrics.Descent + metrics.Gap + nextMetrics.Ascent;
            }
            else
            {
                fixedHeight += lineHeight.Value;
            }

            metrics = nextMetrics;
        }

        return (maximumHeight - fixedHeight) / (relativeHeight + metrics.Descent);
    }

    private float GetLargestFontSizeByWidth(PdfTextSegment segment)
    {
        float relativeWidth = 0f;
        float widestCharacter = 0f;
        float spacing = 0f;

        foreach (PdfTextLayoutCharacter character in segment.Characters)
        {
            if (IsTab(character, segment.ParagraphStyle))
            {
                continue;
            }

            float characterWidth = character.Info.Advancement * GetFontSize(character.Style, largestSize: 1f);

            relativeWidth += characterWidth;
            widestCharacter = Math.Max(widestCharacter, characterWidth);
            spacing += _options.CharacterSpacing;

            if (IsSpace(character))
            {
                spacing += _options.WordSpacing;
            }
        }

        if (relativeWidth <= 0f)
        {
            return float.PositiveInfinity;
        }

        if (_options.CellWidth != null)
        {
            return _options.CellWidth.Value / (widestCharacter * _options.HorizontalScaling);
        }

        float? availableWidth = GetAvailableWidth(segment.ParagraphStyle, segment.Indent);

        return ((availableWidth / _options.HorizontalScaling) - spacing) / relativeWidth ?? float.PositiveInfinity;
    }

    /// <summary>
    /// Returns the width between the margins for a line with <paramref name="indent"/>, <see langword="null"/> when
    /// unlimited.
    /// </summary>
    private float? GetAvailableWidth(PdfTextParagraphStyle paragraphStyle, float indent)
        => _options.MaximumWidth - paragraphStyle.LeftMargin - paragraphStyle.RightMargin - indent;

    private float? GetLineHeight(PdfTextParagraphStyle paragraphStyle) => paragraphStyle.LineHeight ?? _options.LineHeight;

    private static float GetSpaceBetween(PdfTextParagraphStyle paragraphStyle, PdfTextParagraphStyle nextParagraphStyle)
        => Math.Max(paragraphStyle.SpaceAfter, nextParagraphStyle.SpaceBefore);

    private void BreakLines(List<PdfTextSegment> segments, float fontSize)
    {
        FontSize = fontSize;
        Width = 0f;
        _glyphs.Clear();
        _runs.Clear();
        _lines.Clear();
        _nextLineTop = 0f;
        _textPosition = 0;

        foreach (PdfTextSegment segment in segments)
        {
            StartSegment(segment);
            AddLines(segment);

            _textPosition = PdfTextCharacters.GetNextIndex(_text, _textPosition);
        }
    }

    private void StartSegment(PdfTextSegment segment)
    {
        _lineIndent = segment.Indent;
        _lineSpaceBefore = 0f;

        if (segment.IsParagraphStart)
        {
            _lineSpaceBefore = (_lines.Count == 0)
                ? segment.ParagraphStyle.SpaceBefore
                : GetSpaceBetween(_lines[_lines.Count - 1].ParagraphStyle, segment.ParagraphStyle);
        }
    }

    private void AddLines(PdfTextSegment segment)
    {
        ReadOnlySpan<PdfTextLayoutCharacter> characters = segment.Characters;

        if (!_options.WrapLines || _options.MaximumWidth == null)
        {
            AddLine(characters, segment, isLastLine: segment.IsParagraphEnd);
            return;
        }

        int wordEnd = FindWordEnd(characters, segment.ParagraphStyle, 0);
        int lineStart = AddBrokenWord(segment, 0, wordEnd);
        int lineEnd = wordEnd;

        while (lineEnd < characters.Length)
        {
            int wordStart = lineEnd + 1;
            wordEnd = FindWordEnd(characters, segment.ParagraphStyle, wordStart);

            if (ExceedsLine(characters.Slice(lineStart, wordEnd - lineStart), segment.ParagraphStyle))
            {
                AddLine(characters.Slice(lineStart, lineEnd - lineStart), segment, isLastLine: false);
                _textPosition++;
                lineStart = AddBrokenWord(segment, wordStart, wordEnd);
            }

            lineEnd = wordEnd;
        }

        AddLine(characters.Slice(lineStart, lineEnd - lineStart), segment, isLastLine: segment.IsParagraphEnd);
    }

    private int AddBrokenWord(PdfTextSegment segment, int wordStart, int wordEnd)
    {
        ReadOnlySpan<PdfTextLayoutCharacter> characters = segment.Characters;
        int partStart = wordStart;

        while (wordEnd - partStart > 1 && ExceedsLine(characters.Slice(partStart, wordEnd - partStart), segment.ParagraphStyle))
        {
            int partLength = 1;

            while (!ExceedsLine(characters.Slice(partStart, partLength + 1), segment.ParagraphStyle))
            {
                partLength++;
            }

            AddLine(characters.Slice(partStart, partLength), segment, isLastLine: false);
            partStart += partLength;
        }

        return partStart;
    }

    private bool ExceedsLine(in ReadOnlySpan<PdfTextLayoutCharacter> characters, PdfTextParagraphStyle paragraphStyle)
        => Measure(characters, paragraphStyle) > GetAvailableWidth(paragraphStyle, _lineIndent);

    private void AddLine(in ReadOnlySpan<PdfTextLayoutCharacter> characters, PdfTextSegment segment, bool isLastLine)
    {
        PdfTextParagraphStyle paragraphStyle = segment.ParagraphStyle;
        PdfTextLineMetrics metrics = GetLineMetrics(characters, segment.Style, FontSize);
        PdfTextLineStretch? stretch = (IsJustified(paragraphStyle, isLastLine)) ? GetStretch(characters, paragraphStyle) : null;
        int runStart = _runs.Count;
        int textStart = _textPosition;
        int characterIndex = 0;
        float width = 0f;

        while (characterIndex < characters.Length)
        {
            int runLength = GetRunLength(characters.Slice(characterIndex));

            width += AddRun(characters, characterIndex, runLength, width, paragraphStyle, stretch);
            characterIndex += runLength;
        }

        float baseline = _nextLineTop + _lineSpaceBefore + metrics.Ascent;

        float? lineHeight = GetLineHeight(paragraphStyle);

        if (lineHeight != null && _lines.Count > 0)
        {
            baseline = _lines[_lines.Count - 1].Baseline + lineHeight.Value + _lineSpaceBefore;
        }

        _lines.Add(new PdfTextLine(
            textStart,
            _textPosition - textStart,
            runStart,
            _runs.Count - runStart,
            characters.Length,
            baseline,
            width,
            _lineIndent,
            metrics,
            paragraphStyle));
        _nextLineTop = baseline + metrics.Descent + metrics.Gap;
        Width = Math.Max(Width, paragraphStyle.LeftMargin + _lineIndent + width + paragraphStyle.RightMargin);
        _lineIndent = 0f;
        _lineSpaceBefore = 0f;
    }

    private float AddRun(
        in ReadOnlySpan<PdfTextLayoutCharacter> characters,
        int start,
        int length,
        float left,
        PdfTextParagraphStyle paragraphStyle,
        PdfTextLineStretch? stretch)
    {
        PdfTextStyle style = characters[start].Style;
        float fontSize = GetFontSize(style, FontSize);
        float horizontalScale = fontSize * _options.HorizontalScaling;
        float x = 0f;

        _runs.Add(new PdfTextRun(style, fontSize, horizontalScale, GetRise(style, FontSize), left, _glyphs.Count, length));

        for (int index = start; index < start + length; index++)
        {
            PdfCharacterInfo info = characters[index].Info;
            ushort? glyphId = (IsTab(characters[index], paragraphStyle)) ? null : info.Gid[0];
            float advance = GetAdvance(characters, index, left + (x * horizontalScale), fontSize, paragraphStyle);
            float glyphX = x + (GetCellOffset(info.Advancement * horizontalScale) / horizontalScale);

            if (index >= stretch?.End)
            {
                advance = 0f;
            }
            else if (index >= stretch?.Start && info.CharacterCode.Value == SpaceCode)
            {
                advance += stretch.Value.SpaceWidth / horizontalScale;
            }

            _glyphs.Add(new ShapedGlyph(info, isCharacterStart: true, glyphId, advance, info.XScale, glyphX, 0f));
            x += advance;
            _textPosition += PdfTextCharacters.GetLength(info.CharacterCode.Value);
        }

        return x * horizontalScale;
    }

    private bool IsJustified(PdfTextParagraphStyle paragraphStyle, bool isLastLine)
    {
        return paragraphStyle.Justification switch
        {
            PdfTextJustification.None => false,
            PdfTextJustification.AllButLastLine => !isLastLine && _options.CellWidth == null,
            PdfTextJustification.AllLines => _options.CellWidth == null,
            _ => throw new NotSupportedException($"Justification {paragraphStyle.Justification} is not supported.")
        };
    }

    /// <summary>
    /// Returns how a line is stretched to the width between the margins, or <see langword="null"/> when it has no space to
    /// widen, or ends in text a tab stop places by its right edge, center or decimal separator. Spaces before the last tab
    /// keep their width.
    /// </summary>
    private PdfTextLineStretch? GetStretch(in ReadOnlySpan<PdfTextLayoutCharacter> characters, PdfTextParagraphStyle paragraphStyle)
    {
        int end = characters.Length;
        int start = 0;
        int spaceCount = 0;

        while (end > 0 && IsSpace(characters[end - 1]))
        {
            end--;
        }

        for (int index = 0; index < end; index++)
        {
            if (IsTab(characters[index], paragraphStyle))
            {
                start = index + 1;
                spaceCount = 0;
            }
            else if (IsSpace(characters[index]))
            {
                spaceCount++;
            }
        }

        if (start > 0)
        {
            float tabPosition = Measure(characters.Slice(0, start - 1), paragraphStyle);

            if (FindTabStop(tabPosition, paragraphStyle)?.Alignment != PdfTextTabAlignment.Left)
            {
                return null;
            }
        }

        float? freeWidth = GetAvailableWidth(paragraphStyle, _lineIndent) - Measure(characters.Slice(0, end), paragraphStyle);

        if (spaceCount == 0 || freeWidth == null || freeWidth <= 0f)
        {
            return null;
        }

        return new PdfTextLineStretch(start, end, freeWidth.Value / spaceCount);
    }

    private PdfTextLineMetrics GetLineMetrics(in ReadOnlySpan<PdfTextLayoutCharacter> characters, PdfTextStyle emptyStyle, float largestSize)
    {
        PdfTextStyle style = (characters.Length > 0) ? characters[0].Style : emptyStyle;
        PdfTextLineMetrics metrics = GetStyleMetrics(style, largestSize);

        foreach (PdfTextLayoutCharacter character in characters)
        {
            if (character.Style != style)
            {
                style = character.Style;
                metrics = PdfTextLineMetrics.Max(metrics, GetStyleMetrics(style, largestSize));
            }
        }

        return metrics;
    }

    private PdfTextLineMetrics GetStyleMetrics(PdfTextStyle style, float largestSize)
    {
        PdfFontMetrics metrics = style.Metrics;
        float fontSize = GetFontSize(style, largestSize);
        float rise = GetRise(style, largestSize);

        return new PdfTextLineMetrics(
            (metrics.Ascent * fontSize) + rise,
            (-metrics.Descent * fontSize) - rise,
            (metrics.LineHeight - metrics.Ascent + metrics.Descent) * fontSize);
    }

    /// <summary>
    /// Returns the width of <paramref name="characters"/> at the start of the current line.
    /// </summary>
    private float Measure(in ReadOnlySpan<PdfTextLayoutCharacter> characters, PdfTextParagraphStyle paragraphStyle)
    {
        int characterIndex = 0;
        float width = 0f;

        while (characterIndex < characters.Length)
        {
            int runLength = GetRunLength(characters.Slice(characterIndex));
            float fontSize = GetFontSize(characters[characterIndex].Style, FontSize);
            float horizontalScale = fontSize * _options.HorizontalScaling;
            int runEnd = characterIndex + runLength;
            float runWidth = 0f;

            while (characterIndex < runEnd)
            {
                runWidth += GetAdvance(characters, characterIndex, width + (runWidth * horizontalScale), fontSize, paragraphStyle);
                characterIndex++;
            }

            width += runWidth * horizontalScale;
        }

        return width;
    }

    /// <summary>
    /// Returns the advance of the character at <paramref name="index"/>, <paramref name="position"/> after the start of the
    /// line, in units of <paramref name="fontSize"/>.
    /// </summary>
    private float GetAdvance(
        in ReadOnlySpan<PdfTextLayoutCharacter> characters,
        int index,
        float position,
        float fontSize,
        PdfTextParagraphStyle paragraphStyle)
    {
        PdfTextLayoutCharacter character = characters[index];

        if (_options.CellWidth != null)
        {
            return _options.CellWidth.Value / (fontSize * _options.HorizontalScaling);
        }

        if (IsTab(character, paragraphStyle))
        {
            PdfTextTabStop? tabStop = FindTabStop(position, paragraphStyle);

            if (tabStop != null)
            {
                float distance = tabStop.Value.Position - _lineIndent - position;
                float textOffset = GetTabOffset(characters.Slice(index + 1), tabStop.Value.Alignment, paragraphStyle);

                return Math.Max(distance - textOffset, 0f) / (fontSize * _options.HorizontalScaling);
            }
        }

        float advance = character.Info.Advancement + (_options.CharacterSpacing / fontSize);

        return (IsSpace(character)) ? advance + (_options.WordSpacing / fontSize) : advance;
    }

    private PdfTextTabStop? FindTabStop(float position, PdfTextParagraphStyle paragraphStyle)
        => paragraphStyle.FindTabStop(_lineIndent + position + (FitTolerance * FontSize));

    /// <summary>
    /// Returns the distance from the start of the text after a tab to the place in it that is put at the tab stop.
    /// </summary>
    private float GetTabOffset(
        in ReadOnlySpan<PdfTextLayoutCharacter> characters,
        PdfTextTabAlignment alignment,
        PdfTextParagraphStyle paragraphStyle)
    {
        int length = 0;
        int? separatorIndex = null;

        while (length < characters.Length && !IsTab(characters[length], paragraphStyle))
        {
            if (separatorIndex == null && characters[length].Info.CharacterCode.Value == paragraphStyle.DecimalSeparator)
            {
                separatorIndex = length;
            }

            length++;
        }

        return alignment switch
        {
            PdfTextTabAlignment.Left => 0f,
            PdfTextTabAlignment.Centered => Measure(characters.Slice(0, length), paragraphStyle) / 2f,
            PdfTextTabAlignment.Right => Measure(characters.Slice(0, length), paragraphStyle),
            PdfTextTabAlignment.Decimal => Measure(characters.Slice(0, separatorIndex ?? length), paragraphStyle),
            _ => throw new NotSupportedException($"Tab alignment {alignment} is not supported.")
        };
    }

    private bool HasTabs(PdfTextSegment segment)
    {
        foreach (PdfTextLayoutCharacter character in segment.Characters)
        {
            if (IsTab(character, segment.ParagraphStyle))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Returns whether <paramref name="character"/> advances to a tab stop. Without tab stops, a tab is a character as any
    /// other.
    /// </summary>
    private bool IsTab(in PdfTextLayoutCharacter character, PdfTextParagraphStyle paragraphStyle)
        => character.Info.CharacterCode.Value == TabCode && paragraphStyle.HasTabStops && _options.CellWidth == null;

    private static bool IsSpace(in PdfTextLayoutCharacter character) => character.Info.CharacterCode.Value == SpaceCode;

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
        ReadOnlySpan<PdfTextRun> runs = GetRuns(line);
        float x = line.Left;
        float firstWidth = (runs.Length > 0) ? GetGlyphs(runs[0])[0].CharacterInfo.Advancement * runs[0].HorizontalScale : 0f;
        float caretOffset = GetCellOffset(firstWidth);
        int characterEnd = line.TextStart;

        foreach (PdfTextRun run in runs)
        {
            foreach (ShapedGlyph glyph in GetGlyphs(run))
            {
                characterEnd += PdfTextCharacters.GetLength(glyph.CharacterInfo.CharacterCode.Value);

                if (characterEnd > textIndex)
                {
                    break;
                }

                x += glyph.Advance * run.HorizontalScale;
                caretOffset = -GetCellOffset(glyph.CharacterInfo.Advancement * run.HorizontalScale);
            }
        }

        return isCaret ? x + caretOffset : x;
    }

    /// <summary>
    /// Returns the distance from the edges of a cell to a character centered in it, which is 0 without cells.
    /// </summary>
    private float GetCellOffset(float characterWidth) => (_options.CellWidth == null) ? 0f : (_options.CellWidth.Value - characterWidth) / 2f;

    private static int GetRunLength(in ReadOnlySpan<PdfTextLayoutCharacter> characters)
    {
        int length = 1;

        while (length < characters.Length && characters[length].Style == characters[0].Style)
        {
            length++;
        }

        return length;
    }

    private int FindWordEnd(in ReadOnlySpan<PdfTextLayoutCharacter> characters, PdfTextParagraphStyle paragraphStyle, int start)
    {
        int index = start;

        while (index < characters.Length && !IsSpace(characters[index]) && !IsTab(characters[index], paragraphStyle))
        {
            index++;
        }

        return index;
    }
}

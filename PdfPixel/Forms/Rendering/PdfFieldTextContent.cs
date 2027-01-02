using PdfPixel.Commands;
using PdfPixel.Geometry;
using PdfPixel.Text;
using PdfPixel.Text.Layout;
using PdfPixel.Text.RichText;
using System;
using System.Collections.Generic;
using System.Linq;

namespace PdfPixel.Forms.Rendering;

/// <summary>
/// The text of a field laid out in an area whose y axis points up: in one line, in several, or in cells. The text can
/// reach out of the area.
/// </summary>
public sealed class PdfFieldTextContent
{
    private const float MinimumMultilineFontSize = 4f;
    private const char PasswordCharacter = '\u2022';

    private readonly PdfFieldTextStyle _style;
    private readonly PdfRectangle _area;
    private readonly PdfRectangle _textBox;
    private readonly bool _isMultiline;
    private readonly bool _isPassword;
    private readonly int? _cellCount;
    private string _text = string.Empty;
    private PdfRichText? _richText;
    private PdfTextLayout _layout;
    private PdfPoint _origin;

    /// <summary>
    /// Initializes empty content of one line.
    /// </summary>
    /// <param name="style">The style of the text.</param>
    /// <param name="area">The area inside the border.</param>
    public PdfFieldTextContent(PdfFieldTextStyle style, in PdfRectangle area)
        : this(style, area, isMultiline: false, isPassword: false, cellCount: null)
    {
    }

    /// <summary>
    /// Initializes empty content laid out the way <paramref name="field"/> is.
    /// </summary>
    /// <param name="style">The style of the text.</param>
    /// <param name="area">The area inside the border.</param>
    /// <param name="field">The field. Its value is not read.</param>
    public PdfFieldTextContent(PdfFieldTextStyle style, in PdfRectangle area, PdfTextFormField field)
        : this(
            style,
            area,
            ((field ?? throw new ArgumentNullException(nameof(field))).Flags & PdfFormFieldFlags.Multiline) != 0,
            (field.Flags & PdfFormFieldFlags.Password) != 0,
            field.CellCount)
    {
    }

    private PdfFieldTextContent(PdfFieldTextStyle style, in PdfRectangle area, bool isMultiline, bool isPassword, int? cellCount)
    {
        _style = style ?? throw new ArgumentNullException(nameof(style));
        _area = area;
        _textBox = PdfFieldTextRenderer.GetTextBox(area);
        _isMultiline = isMultiline;
        _isPassword = isPassword;
        _cellCount = cellCount;
        _layout = CreateLayout();
        _origin = GetOrigin();
    }

    /// <summary>
    /// Gets or sets the text. Where it is laid out in one line, it has a space in place of each line break. Setting it
    /// replaces a text set by <see cref="SetRichText"/>.
    /// </summary>
    public string Text
    {
        get => _text;

        set
        {
            if (value == null)
            {
                throw new ArgumentNullException(nameof(value));
            }

            _text = (_isMultiline || _isPassword) ? value : PdfTextCharacters.JoinLines(value);
            _richText = null;
            _layout = CreateLayout();
            _origin = GetOrigin();
        }
    }

    /// <summary>
    /// Gets whether the text fits into the area.
    /// </summary>
    public bool Fits => _layout.Fits;

    /// <summary>
    /// Gets the part of the area the text has room in: the cells, or the area inside the padding.
    /// </summary>
    public PdfRectangle TextArea => (_cellCount != null) ? _area : _textBox;

    /// <summary>
    /// Gets the bounds of the lines.
    /// </summary>
    public PdfRectangle TextBounds
    {
        get
        {
            float left = float.PositiveInfinity;
            float right = float.NegativeInfinity;

            foreach (PdfTextLine line in _layout.Lines)
            {
                left = Math.Min(left, line.Left);
                right = Math.Max(right, line.Left + line.Width);
            }

            return MapToArea(new PdfRectangle(left, 0f, right, _layout.Height));
        }
    }

    /// <summary>
    /// Sets the text with its styles. A password has none.
    /// </summary>
    /// <param name="richText">The text, in the style of the field where it has none.</param>
    public void SetRichText(PdfRichText richText)
    {
        if (richText == null)
        {
            throw new ArgumentNullException(nameof(richText));
        }

        if (_isPassword)
        {
            Text = richText.Text;
            return;
        }

        _richText = _isMultiline ? richText : richText.JoinLines();
        _text = _richText.Text;
        _layout = CreateLayout();
        _origin = GetOrigin();
    }

    /// <summary>
    /// Returns the index in the text the line of a caret at <paramref name="textIndex"/> starts at.
    /// </summary>
    /// <param name="textIndex">The index in the text.</param>
    public int GetLineStart(int textIndex) => _layout.GetLine(textIndex).TextStart;

    /// <summary>
    /// Returns the index in the text of the last caret place in the line of a caret at <paramref name="textIndex"/>: before
    /// the space or the line break that follows, or before the last character when the line breaks a word.
    /// </summary>
    /// <param name="textIndex">The index in the text.</param>
    public int GetLineEnd(int textIndex)
    {
        PdfTextLine line = _layout.GetLine(textIndex);

        int lineEnd = line.TextStart + line.TextLength;

        return (_layout.GetLine(lineEnd) == line) ? lineEnd : PdfTextCharacters.GetPreviousIndex(_text, lineEnd);
    }

    /// <summary>
    /// Returns the index in the text of the caret place nearest to <paramref name="x"/> in another line.
    /// </summary>
    /// <param name="textIndex">The index in the text whose line to start from.</param>
    /// <param name="lineStep">The number of lines to go down, or up when negative.</param>
    /// <param name="x">The horizontal place in the area.</param>
    /// <returns><paramref name="textIndex"/> when there is no such line.</returns>
    public int GetTextIndexInLine(int textIndex, int lineStep, float x)
    {
        PdfTextLine line = _layout.GetLine(textIndex);
        int lineIndex = 0;

        while (_layout.Lines[lineIndex] != line)
        {
            lineIndex++;
        }

        lineIndex += lineStep;

        if (lineIndex < 0 || lineIndex >= _layout.Lines.Count)
        {
            return textIndex;
        }

        PdfTextLine nextLine = _layout.Lines[lineIndex];

        return GetTextIndex(new PdfPoint(x, _origin.Y - nextLine.Top - (nextLine.Height / 2f)));
    }

    /// <summary>
    /// Returns the place of a caret before the character at <paramref name="textIndex"/>: a rectangle without width, as high
    /// as the line. In cells, it is right after the character before it, or in the middle of the first cell without text.
    /// </summary>
    /// <param name="textIndex">The index in the text.</param>
    public PdfRectangle GetCaretBounds(int textIndex) => MapToArea(_layout.GetCaretBounds(textIndex));

    /// <summary>
    /// Returns the index in the text of the caret place nearest to <paramref name="point"/>.
    /// </summary>
    /// <param name="point">The point, which can be outside of the area.</param>
    public int GetTextIndex(in PdfPoint point)
    {
        int textIndex = _layout.GetTextIndex(new PdfPoint(point.X - _origin.X, _origin.Y - point.Y));

        // A password shows a dot for each place in the text, so a character can have two.
        return (PdfTextCharacters.IsInside(_text, textIndex)) ? textIndex + 1 : textIndex;
    }

    /// <summary>
    /// Returns the areas of a part of the text, one for each line it has characters in.
    /// </summary>
    /// <param name="textStart">The index in the text the part starts at.</param>
    /// <param name="textLength">The length of the part.</param>
    public IReadOnlyList<PdfRectangle> GetBounds(int textStart, int textLength)
    {
        List<PdfRectangle> bounds = [];

        foreach (PdfRectangle lineBounds in _layout.GetBounds(textStart, textLength))
        {
            bounds.Add(MapToArea(lineBounds));
        }

        return bounds;
    }

    /// <summary>
    /// Draws the text, not clipped to the area.
    /// </summary>
    /// <param name="processor">The command processor to emit commands to.</param>
    public void Draw(IPdfCommandProcessor processor)
    {
        if (processor == null)
        {
            throw new ArgumentNullException(nameof(processor));
        }

        if (_text.Length == 0)
        {
            return;
        }

        processor.Process(SaveStateCommand.Instance);
        _style.Apply(processor);
        _style.DrawLayout(processor, _layout, _origin);
        processor.Process(RestoreStateCommand.Instance);
    }

    private PdfTextLayout CreateLayout()
    {
        if (_richText != null)
        {
            PdfTextLayoutOptions options = CreateLayoutOptions();

            // Auto size is for text without a size of its own.
            if (_richText.Styles.Any(style => style.FontSize != null))
            {
                options.FontSizeFit = PdfTextFontSizeFit.None;
            }

            return _style.CreateLayout(_richText, options);
        }

        string shownText = _isPassword ? new string(PasswordCharacter, _text.Length) : _text;

        return _style.CreateLayout(shownText, CreateLayoutOptions());
    }

    private PdfTextLayoutOptions CreateLayoutOptions()
    {
        if (_cellCount != null)
        {
            PdfTextLayoutOptions cellOptions = PdfFieldTextRenderer.CreateSingleLineOptions(_style, _textBox, PdfTextAlignment.Left);
            cellOptions.MaximumWidth = _area.Width;
            cellOptions.CellWidth = _area.Width / _cellCount.Value;

            return cellOptions;
        }

        if (!_isMultiline)
        {
            return PdfFieldTextRenderer.CreateSingleLineOptions(_style, _textBox, _style.Alignment);
        }

        PdfTextLayoutOptions options = _style.CreateLayoutOptions(_style.Alignment);
        options.MaximumWidth = _textBox.Width;
        options.MaximumHeight = _textBox.Height;

        if (_style.State.TextState.FontSize == 0f)
        {
            options.FontSizeFit = PdfTextFontSizeFit.Shrink;
            options.MinimumFontSize = MinimumMultilineFontSize;
        }

        return options;
    }

    /// <summary>
    /// Returns where the top-left corner of the layout is in the area.
    /// </summary>
    private PdfPoint GetOrigin()
    {
        if (_cellCount != null)
        {
            // Without text, the origin is the cell the first character will be in.
            int usedCellCount = Math.Max(_layout.Lines[0].GlyphCount, 1);
            int emptyCellCount = Math.Max(_cellCount.Value - usedCellCount, 0);
            int firstCell = _style.Alignment switch
            {
                PdfTextAlignment.Centered => emptyCellCount / 2,
                PdfTextAlignment.Right => emptyCellCount,
                _ => 0
            };

            return new PdfPoint(
                _area.Left + (firstCell * _area.Width / _cellCount.Value),
                PdfFieldTextRenderer.GetCenteredTop(_textBox, _layout));
        }

        if (_isMultiline)
        {
            return new PdfPoint(_textBox.Left, _textBox.Bottom);
        }

        return new PdfPoint(
            PdfFieldTextRenderer.GetLineLeft(_textBox.Left, _layout),
            PdfFieldTextRenderer.GetCenteredTop(_textBox, _layout));
    }

    private PdfRectangle MapToArea(in PdfRectangle bounds)
        => new(_origin.X + bounds.Left, _origin.Y - bounds.Bottom, _origin.X + bounds.Right, _origin.Y - bounds.Top);
}

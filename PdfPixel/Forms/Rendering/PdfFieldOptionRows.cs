using PdfPixel.Annotations.Rendering;
using PdfPixel.Color;
using PdfPixel.Color.Paint;
using PdfPixel.Commands;
using PdfPixel.Geometry;
using PdfPixel.Text;
using System;
using System.Collections.Generic;
using System.Linq;

namespace PdfPixel.Forms.Rendering;

/// <summary>
/// The options of a choice field as rows of a list, one below the other in an area whose y axis points up.
/// </summary>
public sealed class PdfFieldOptionRows
{
    // A row of which less is visible above the padding is not drawn.
    private const float MinimumVisibleHeight = 0.1f;

    private static readonly PdfPaint SelectionPaint = PdfAnnotationPaintFactory
        .CreatePaint(new PdfColor([26f / 255f, 115f / 255f, 232f / 255f]))
        .WithAlpha(0.25f);

    private readonly PdfFieldTextStyle _style;
    private readonly IReadOnlyList<PdfChoiceFormFieldOption> _options;
    private readonly PdfRectangle _area;
    private readonly PdfRectangle _textBox;

    /// <summary>
    /// Initializes the rows of <paramref name="options"/>.
    /// </summary>
    /// <param name="style">The style of the text.</param>
    /// <param name="options">The options, in order.</param>
    /// <param name="area">The area the rows are in, across its whole width.</param>
    public PdfFieldOptionRows(PdfFieldTextStyle style, IReadOnlyList<PdfChoiceFormFieldOption> options, in PdfRectangle area)
    {
        _style = style ?? throw new ArgumentNullException(nameof(style));
        _options = options ?? throw new ArgumentNullException(nameof(options));
        _area = area;
        _textBox = PdfFieldTextRenderer.GetTextBox(area);
        RowHeight = GetRowHeight(style);
    }

    /// <summary>
    /// Gets the height of a row.
    /// </summary>
    public float RowHeight { get; }

    /// <summary>
    /// Gets the number of rows that fit into the area as a whole, at least one.
    /// </summary>
    public int WholeRowCount => (RowHeight > 0f) ? Math.Max((int)((_textBox.Bottom - _area.Top) / RowHeight), 1) : Math.Max(_options.Count, 1);

    /// <summary>
    /// Gets the index of the first visible option when the rows are scrolled to their end; 0 when all options fit.
    /// </summary>
    public int MaximumTopIndex => Math.Max(_options.Count - WholeRowCount, 0);

    /// <summary>
    /// Returns the height of an area that fits <paramref name="rowCount"/> rows.
    /// </summary>
    /// <param name="style">The style of the text.</param>
    /// <param name="rowCount">The number of rows.</param>
    public static float GetAreaHeight(PdfFieldTextStyle style, int rowCount)
    {
        if (style == null)
        {
            throw new ArgumentNullException(nameof(style));
        }

        return (GetRowHeight(style) * rowCount) + (PdfFieldTextRenderer.MaximumPadding * 2f);
    }

    /// <summary>
    /// Returns the index of the option whose row is at <paramref name="point"/>, or <see langword="null"/> when there is
    /// none.
    /// </summary>
    /// <param name="point">The point, in the space of the area.</param>
    /// <param name="topIndex">The index of the first visible option.</param>
    public int? GetOptionAt(in PdfPoint point, int topIndex)
    {
        if (RowHeight <= 0f || !_area.Contains(point))
        {
            return null;
        }

        int rowIndex = Math.Max((int)((_textBox.Bottom - point.Y) / RowHeight), 0);
        int index = Math.Max(topIndex, 0) + rowIndex;

        return (index < _options.Count) ? index : null;
    }

    /// <summary>
    /// Returns the row of the option at <paramref name="index"/>, across the whole width of the area and maybe out of it.
    /// </summary>
    /// <param name="index">The index of the option.</param>
    /// <param name="topIndex">The index of the first visible option.</param>
    public PdfRectangle GetRow(int index, int topIndex)
    {
        float rowTop = _textBox.Bottom - ((index - Math.Max(topIndex, 0)) * RowHeight);

        return new PdfRectangle(_area.Left, rowTop - RowHeight, _area.Right, rowTop);
    }

    /// <summary>
    /// Draws the rows from the option at <paramref name="topIndex"/> on, as far as they reach into the area inside its
    /// padding. The last one may reach out of it.
    /// </summary>
    /// <param name="processor">The command processor to emit commands to.</param>
    /// <param name="selectedIndices">The indices of the options drawn as selected.</param>
    /// <param name="topIndex">The index of the first visible option.</param>
    public void Draw(IPdfCommandProcessor processor, IReadOnlyList<int> selectedIndices, int topIndex)
    {
        if (processor == null)
        {
            throw new ArgumentNullException(nameof(processor));
        }

        if (selectedIndices == null)
        {
            throw new ArgumentNullException(nameof(selectedIndices));
        }

        PdfTextLayoutOptions layoutOptions = _style.CreateLayoutOptions(_style.Alignment);
        layoutOptions.MaximumWidth = _textBox.Width;
        layoutOptions.WrapLines = false;

        processor.Process(SaveStateCommand.Instance);
        _style.Apply(processor);

        for (int index = Math.Max(topIndex, 0); index < _options.Count; index++)
        {
            PdfRectangle row = GetRow(index, topIndex);

            if (row.Bottom <= _textBox.Top + MinimumVisibleHeight)
            {
                break;
            }

            if (selectedIndices.Contains(index))
            {
                processor.Process(new DrawPathCommand(PdfAnnotationGeometry.CreateRectanglePath(row, borderStyle: null), SelectionPaint));
            }

            PdfTextLayout layout = _style.CreateLayout(PdfFieldTextRenderer.GetOptionText(_options[index]), layoutOptions);
            PdfFieldTextRenderer.DrawLine(processor, _style, layout, new PdfPoint(_textBox.Left, PdfFieldTextRenderer.GetCenteredTop(row, layout)));
        }

        processor.Process(RestoreStateCommand.Instance);
    }

    private static float GetRowHeight(PdfFieldTextStyle style)
        => style.CreateLayout(string.Empty, style.CreateLayoutOptions(style.Alignment)).LineHeight;
}

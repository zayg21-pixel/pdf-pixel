using PdfPixel.Annotations;
using PdfPixel.Commands;
using PdfPixel.Forms;
using PdfPixel.Forms.Rendering;
using PdfPixel.Geometry;
using PdfPixel.PdfPanel.Input;
using System;
using System.Collections.Generic;
using System.Linq;

namespace PdfPixel.PdfPanel.Forms;

/// <summary>
/// An interactive list of options in a box, with a selection and a scroll position of its own. Positions and sizes are in
/// the space of the box, whose y axis points up.
/// </summary>
internal sealed class PdfPanelListBox
{
    private readonly PdfFieldBox _box;
    private readonly PdfFieldOptionRows _rows;
    private readonly int _optionCount;
    private readonly bool _allowsSeveralOptions;
    private int? _anchorIndex;
    private int? _currentIndex;
    private float _remainingDistance;

    /// <summary>
    /// Initializes a list of <paramref name="options"/>.
    /// </summary>
    /// <param name="box">The box around the list.</param>
    /// <param name="style">The style of the text.</param>
    /// <param name="options">The options, in order.</param>
    /// <param name="allowsSeveralOptions">Whether several options can be selected at once.</param>
    /// <param name="selectedIndices">The indices of the options selected at first, in ascending order.</param>
    /// <param name="topIndex">The index of the option visible first.</param>
    public PdfPanelListBox(
        PdfFieldBox box,
        PdfFieldTextStyle style,
        IReadOnlyList<PdfChoiceFormFieldOption> options,
        bool allowsSeveralOptions,
        IReadOnlyList<int> selectedIndices,
        int topIndex)
    {
        _box = box;
        _rows = new PdfFieldOptionRows(style, options, box.ContentBox);
        _optionCount = options.Count;
        _allowsSeveralOptions = allowsSeveralOptions;
        SelectedIndices = selectedIndices;
        TopIndex = topIndex;

        if (selectedIndices.Count > 0)
        {
            _currentIndex = selectedIndices[selectedIndices.Count - 1];
            _anchorIndex = _currentIndex;
        }
    }

    /// <summary>
    /// Indices of the selected options, in ascending order.
    /// </summary>
    public IReadOnlyList<int> SelectedIndices { get; private set; }

    /// <summary>
    /// Index of the first visible option.
    /// </summary>
    public int TopIndex { get; private set; }

    /// <summary>
    /// Whether the options take more room than the box has.
    /// </summary>
    public bool CanScroll => _rows.MaximumTopIndex > 0;

    /// <summary>
    /// Returns the index of the option at <paramref name="point"/>, or <see langword="null"/> when there is none.
    /// </summary>
    public int? GetOptionAt(in PdfPoint point) => _rows.GetOptionAt(point, TopIndex);

    /// <summary>
    /// Selects the option at <paramref name="point"/> as a click with <paramref name="modifiers"/> held does: Shift
    /// selects up to it, and Control adds or removes it.
    /// </summary>
    public void Click(in PdfPoint point, PdfPanelKeyModifiers modifiers)
    {
        int? index = GetOptionAt(point);

        if (index == null)
        {
            return;
        }

        if (_allowsSeveralOptions && (modifiers & PdfPanelKeyModifiers.Shift) != 0)
        {
            SelectTo(index.Value);
        }
        else if (_allowsSeveralOptions && (modifiers & PdfPanelKeyModifiers.Control) != 0)
        {
            Toggle(index.Value);
        }
        else
        {
            Select(index.Value);
        }
    }

    /// <summary>
    /// Selects the option at <paramref name="point"/> alone, and returns whether there is one.
    /// </summary>
    public bool SelectAt(in PdfPoint point)
    {
        int? index = GetOptionAt(point);

        if (index == null)
        {
            return false;
        }

        Select(index.Value);

        return true;
    }

    /// <summary>
    /// Selects the option <paramref name="step"/> after the current one, before it when negative, and scrolls it into
    /// view. With <paramref name="extendsSelection"/>, a list that allows several options selects up to it.
    /// </summary>
    public void Move(int step, bool extendsSelection)
    {
        int lastIndex = _optionCount - 1;

        if (lastIndex < 0)
        {
            return;
        }

        int index = (step > 0) ? 0 : lastIndex;

        if (_currentIndex != null)
        {
            index = Math.Max(0, Math.Min(_currentIndex.Value + step, lastIndex));
        }

        if (extendsSelection && _allowsSeveralOptions)
        {
            SelectTo(index);
        }
        else
        {
            Select(index);
        }

        ScrollIntoView(index);
    }

    /// <summary>
    /// Scrolls by <paramref name="distance"/>, positive towards the end. The list moves by whole rows, and the rest of the
    /// distance counts for the next call.
    /// </summary>
    public void ScrollBy(float distance)
    {
        if (_remainingDistance * distance < 0f)
        {
            _remainingDistance = 0f;
        }

        _remainingDistance += distance;
        var rowCount = (int)(_remainingDistance / _rows.RowHeight);

        if (rowCount == 0)
        {
            return;
        }

        TopIndex = Math.Max(0, Math.Min(TopIndex + rowCount, _rows.MaximumTopIndex));
        bool isAtEnd = TopIndex == 0 || TopIndex == _rows.MaximumTopIndex;
        _remainingDistance = isAtEnd ? 0f : _remainingDistance - (rowCount * _rows.RowHeight);
    }

    /// <summary>
    /// Draws the box with the list and, when it can scroll, a scroll bar.
    /// </summary>
    /// <param name="processor">The command processor to emit commands to.</param>
    /// <param name="pressedIndex">The index of the option that looks pressed, or <see langword="null"/> for none.</param>
    /// <param name="unit">One point at a zoom of 100%.</param>
    public void Draw(IPdfCommandProcessor processor, int? pressedIndex, float unit)
    {
        _box.Draw(processor, PdfAnnotationVisualStateKind.Normal);

        processor.Process(SaveStateCommand.Instance);
        _box.ClipContent(processor);

        if (pressedIndex != null)
        {
            _box.DrawPressedArea(processor, _rows.GetRow(pressedIndex.Value, TopIndex));
        }

        _rows.Draw(processor, SelectedIndices, TopIndex);

        if (CanScroll)
        {
            float position = Math.Max(0f, Math.Min((float)TopIndex / _rows.MaximumTopIndex, 1f));
            float visibleFraction = (float)_rows.WholeRowCount / _optionCount;

            PdfPanelScrollBar.Draw(processor, _box.ContentBox, position, visibleFraction, unit);
        }

        processor.Process(RestoreStateCommand.Instance);
    }

    private void Select(int index)
    {
        SelectedIndices = new int[] { index };
        _anchorIndex = index;
        _currentIndex = index;
    }

    private void SelectTo(int index)
    {
        int anchorIndex = _anchorIndex ?? index;

        SelectedIndices = Enumerable.Range(Math.Min(anchorIndex, index), Math.Abs(anchorIndex - index) + 1).ToArray();
        _anchorIndex = anchorIndex;
        _currentIndex = index;
    }

    private void Toggle(int index)
    {
        SelectedIndices = (SelectedIndices.Contains(index))
            ? SelectedIndices.Where(selectedIndex => selectedIndex != index).ToArray()
            : SelectedIndices.Concat([index]).OrderBy(selectedIndex => selectedIndex).ToArray();

        _anchorIndex = index;
        _currentIndex = index;
    }

    private void ScrollIntoView(int index)
    {
        if (index < TopIndex)
        {
            TopIndex = index;
        }
        else if (index >= TopIndex + _rows.WholeRowCount)
        {
            TopIndex = index - _rows.WholeRowCount + 1;
        }
    }
}

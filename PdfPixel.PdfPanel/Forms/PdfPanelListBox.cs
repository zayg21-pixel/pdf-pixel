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
    private readonly PdfPanelScrollBar _scrollBar;
    private readonly int _optionCount;
    private readonly bool _allowsSeveralOptions;
    private int? _anchorIndex;
    private int? _currentIndex;
    private float _remainingDistance;

    /// <summary>
    /// Initializes a list of <paramref name="options"/>.
    /// </summary>
    /// <param name="space">The space of the field the list belongs to.</param>
    /// <param name="box">The box around the list.</param>
    /// <param name="style">The style of the text.</param>
    /// <param name="options">The options, in order.</param>
    /// <param name="allowsSeveralOptions">Whether several options can be selected at once.</param>
    /// <param name="selectedIndices">The indices of the options selected at first, in ascending order.</param>
    /// <param name="topIndex">The index of the option visible first.</param>
    public PdfPanelListBox(
        PdfPanelFieldSpace space,
        PdfFieldBox box,
        PdfFieldTextStyle style,
        IReadOnlyList<PdfChoiceFormFieldOption> options,
        bool allowsSeveralOptions,
        IReadOnlyList<int> selectedIndices,
        int topIndex)
    {
        _box = box;
        _rows = new PdfFieldOptionRows(style, options, box.ContentBox);
        _scrollBar = new PdfPanelScrollBar(space, box.ContentBox);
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
    /// Returns the index of the option at <paramref name="point"/>, or <see langword="null"/> when there is none or the
    /// scroll bar is over it.
    /// </summary>
    public int? GetOptionAt(in PdfPoint point)
    {
        if (IsOverScrollBar(point))
        {
            return null;
        }

        return _rows.GetOptionAt(point, TopIndex);
    }

    /// <summary>
    /// Selects the option at <paramref name="point"/> as a click with <paramref name="modifiers"/> held does: Shift
    /// selects up to it, and Control adds or removes it.
    /// </summary>
    /// <param name="point">The point.</param>
    /// <param name="modifiers">The modifiers held.</param>
    /// <returns><see langword="false"/> when there is no option at the point.</returns>
    public bool Click(in PdfPoint point, PdfPanelKeyModifiers modifiers)
    {
        int? index = GetOptionAt(point);

        if (index == null)
        {
            return false;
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

        return true;
    }

    /// <summary>
    /// Selects the option a drag reached at <paramref name="point"/>, or the options up to it when the list allows several.
    /// Above and below the box, it is the next option out of view, which scrolls into it.
    /// </summary>
    public void DragTo(in PdfPoint point)
    {
        PdfRectangle area = _box.ContentBox;
        int lastIndex = _optionCount - 1;
        int index;

        if (point.Y > area.Bottom)
        {
            index = Math.Max(TopIndex - 1, 0);
        }
        else if (point.Y < area.Top)
        {
            index = Math.Min(TopIndex + _rows.WholeRowCount, lastIndex);
        }
        else
        {
            index = _rows.GetOptionAt(new PdfPoint(area.MidX, point.Y), TopIndex) ?? lastIndex;
        }

        if (_allowsSeveralOptions)
        {
            SelectTo(index);
        }
        else
        {
            Select(index);
        }

        if (point.Y > area.Bottom || point.Y < area.Top)
        {
            ScrollIntoView(index);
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
    /// Returns whether <paramref name="point"/> is over the scroll bar.
    /// </summary>
    public bool IsOverScrollBar(in PdfPoint point) => CanScroll && _scrollBar.Contains(point);

    /// <summary>
    /// Takes hold of the scroll bar at <paramref name="point"/>, and returns whether it is there. Next to its thumb, the list
    /// scrolls to the point.
    /// </summary>
    public bool GrabScrollBar(in PdfPoint point)
    {
        if (!IsOverScrollBar(point))
        {
            return false;
        }

        _scrollBar.Grab(point, GetScrollPosition(), GetVisibleFraction());
        DragScrollBar(point);

        return true;
    }

    /// <summary>
    /// Scrolls to where the scroll bar is dragged to with <paramref name="point"/>, by whole rows.
    /// </summary>
    public void DragScrollBar(in PdfPoint point)
    {
        TopIndex = (int)Math.Round(_scrollBar.GetPosition(point, GetVisibleFraction()) * _rows.MaximumTopIndex);
        _remainingDistance = 0f;
    }

    /// <summary>
    /// Draws the box with the list and, when it can scroll, a scroll bar.
    /// </summary>
    /// <param name="processor">The command processor to emit commands to.</param>
    /// <param name="pressedIndex">The index of the option that looks pressed, or <see langword="null"/> for none.</param>
    public void Draw(IPdfCommandProcessor processor, int? pressedIndex)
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
            _scrollBar.Draw(processor, GetScrollPosition(), GetVisibleFraction());
        }

        processor.Process(RestoreStateCommand.Instance);
    }

    private float GetScrollPosition() => Math.Max(0f, Math.Min((float)TopIndex / _rows.MaximumTopIndex, 1f));

    private float GetVisibleFraction() => (float)_rows.WholeRowCount / _optionCount;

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

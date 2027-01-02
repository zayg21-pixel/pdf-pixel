using PdfPixel.Commands;
using PdfPixel.Forms;
using PdfPixel.Forms.Rendering;
using PdfPixel.Geometry;
using PdfPixel.PdfPanel.Annotations;
using PdfPixel.PdfPanel.Input;
using System.Collections.Generic;
using System.Linq;

namespace PdfPixel.PdfPanel.Forms;

/// <summary>
/// Edits the selection and the scroll position of a list box.
/// </summary>
internal sealed class PdfPanelListBoxEditor : PdfPanelFieldEditor
{
    private readonly PdfChoiceFormField _field;
    private readonly PdfPanelListBox _listBox;
    private IReadOnlyList<int> _originalSelectedIndices;
    private int _originalTopIndex;
    private int? _pressedIndex;
    private bool _isSelectingByDrag;
    private bool _isDraggingScrollBar;
    private PdfPoint? _dragPoint;

    /// <summary>
    /// Initializes the editor of <paramref name="field"/>.
    /// </summary>
    public PdfPanelListBoxEditor(
        PdfPanelContext context,
        PdfAnnotationPopup widget,
        PdfChoiceFormField field,
        PdfFieldBox box,
        PdfFieldTextStyle style)
        : base(context, widget)
    {
        _field = field;
        _listBox = new PdfPanelListBox(Space, box, style, field.Options, field.AllowsSeveralOptions, field.SelectedIndices, field.TopIndex);
        _originalSelectedIndices = field.SelectedIndices;
        _originalTopIndex = field.TopIndex;
    }

    /// <inheritdoc />
    public override bool IsFieldChanged => _field.SelectedIndices != _originalSelectedIndices || _field.TopIndex != _originalTopIndex;

    /// <inheritdoc />
    protected override bool HasChanges => IsSelectionChanged() || _listBox.TopIndex != _originalTopIndex;

    /// <inheritdoc />
    public override void Synchronize()
    {
        PdfPoint? pressedPoint = GetPressedPoint();
        int? pressedIndex = (pressedPoint != null) ? _listBox.GetOptionAt(pressedPoint.Value) : null;

        IsChanged |= pressedIndex != _pressedIndex;
        _pressedIndex = pressedIndex;
    }

    /// <inheritdoc />
    public override void Draw(IPdfCommandProcessor processor) => _listBox.Draw(processor, _pressedIndex);

    /// <inheritdoc />
    public override bool PressKey(PdfPanelKey key, PdfPanelKeyModifiers modifiers)
    {
        if (key is not (PdfPanelKey.Up or PdfPanelKey.Down) || modifiers is not (PdfPanelKeyModifiers.None or PdfPanelKeyModifiers.Shift))
        {
            return false;
        }

        _listBox.Move((key == PdfPanelKey.Down) ? 1 : -1, extendsSelection: modifiers == PdfPanelKeyModifiers.Shift);
        IsChanged = true;

        return true;
    }

    /// <inheritdoc />
    public override void Click(in PdfPoint point, PdfPanelKeyModifiers modifiers, int clickCount)
    {
        if (_listBox.GrabScrollBar(point))
        {
            IsChanged = true;
        }
        else
        {
            SelectAt(point, modifiers);
        }
    }

    /// <inheritdoc />
    public override void StartDrag(in PdfPoint point, PdfPanelKeyModifiers modifiers, int clickCount)
    {
        _isDraggingScrollBar = _listBox.GrabScrollBar(point);
        bool isSelected = !_isDraggingScrollBar && SelectAt(point, modifiers);

        // With Control, the drag only adds or removes the option it starts on, and keeps the others.
        _isSelectingByDrag = isSelected && (modifiers & PdfPanelKeyModifiers.Control) == 0;
        _dragPoint = null;
    }

    /// <inheritdoc />
    public override void Drag(in PdfPoint point)
    {
        if (_isDraggingScrollBar)
        {
            _listBox.DragScrollBar(point);
            IsChanged = true;
            return;
        }

        // The end of a drag reports its last point again, which must not scroll further.
        if (_isSelectingByDrag && _dragPoint != point)
        {
            _dragPoint = point;
            _listBox.DragTo(point);
            IsChanged = true;
        }
    }

    /// <inheritdoc />
    public override bool IsOverScrollBar(in PdfPoint point) => _listBox.IsOverScrollBar(point);

    /// <inheritdoc />
    public override bool CanScrollAt(in PdfPoint point) => _listBox.CanScroll;

    /// <inheritdoc />
    public override void Scroll(float distance, PdfPoint? pointerPoint)
    {
        _listBox.ScrollBy(distance);
        IsChanged = true;
    }

    /// <inheritdoc />
    protected override void Write()
    {
        if (IsSelectionChanged())
        {
            _field.Select(_listBox.SelectedIndices);
        }

        if (_listBox.TopIndex != _originalTopIndex)
        {
            _field.ScrollTo(_listBox.TopIndex);
        }

        _originalSelectedIndices = _field.SelectedIndices;
        _originalTopIndex = _field.TopIndex;
    }

    /// <summary>
    /// Selects the option at <paramref name="point"/> as a click does, and returns whether there is one.
    /// </summary>
    private bool SelectAt(in PdfPoint point, PdfPanelKeyModifiers modifiers)
    {
        if (!_listBox.Click(point, modifiers))
        {
            return false;
        }

        IsChanged = true;

        return true;
    }

    private bool IsSelectionChanged() => !_listBox.SelectedIndices.SequenceEqual(_originalSelectedIndices);
}

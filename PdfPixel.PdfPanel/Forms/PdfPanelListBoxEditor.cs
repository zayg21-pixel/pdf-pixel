using PdfPixel.Annotations;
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
    private bool _showsRows;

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
        _listBox = new PdfPanelListBox(box, style, field.Options, field.AllowsSeveralOptions, field.SelectedIndices, field.TopIndex);
        _originalSelectedIndices = field.SelectedIndices;
        _originalTopIndex = field.TopIndex;
        _showsRows = widget.PageAnnotation.Content is PdfWidgetAnnotation { UsesAppearanceStream: false };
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
        _showsRows = true;
    }

    /// <inheritdoc />
    public override void Draw(IPdfCommandProcessor processor, float unit) => _listBox.Draw(processor, _pressedIndex, unit);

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
    public override void Click(in PdfPanelPointerPosition position, PdfPanelKeyModifiers modifiers)
    {
        PdfPoint? point = GetUprightPoint(position);

        // The rows of an appearance stream are not known, so the first click only replaces it with the list box.
        if (_showsRows && point != null)
        {
            _listBox.Click(point.Value, modifiers);
            IsChanged = true;
        }
    }

    /// <inheritdoc />
    public override bool CanScrollAt(in PdfPanelPointerPosition position) => _listBox.CanScroll && Contains(position);

    /// <inheritdoc />
    public override void Scroll(float distance, PdfPanelPointerPosition? pointerPosition)
    {
        _listBox.ScrollBy(GetUprightDistance(distance));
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

    private bool IsSelectionChanged() => !_listBox.SelectedIndices.SequenceEqual(_originalSelectedIndices);
}

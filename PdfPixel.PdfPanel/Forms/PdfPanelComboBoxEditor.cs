using PdfPixel.Annotations;
using PdfPixel.Commands;
using PdfPixel.Forms;
using PdfPixel.Forms.Rendering;
using PdfPixel.Geometry;
using PdfPixel.PdfPanel.Annotations;
using PdfPixel.PdfPanel.Input;
using System;
using System.Collections.Generic;
using System.Linq;

namespace PdfPixel.PdfPanel.Forms;

/// <summary>
/// Edits the value of a combo box, which the user chooses in a list that opens next to it.
/// </summary>
internal sealed class PdfPanelComboBoxEditor : PdfPanelFieldEditor
{
    private readonly PdfChoiceFormField _field;
    private readonly PdfFieldBox _box;
    private readonly PdfFieldTextStyle _style;
    private readonly PdfFieldComboBoxContent _content;
    private readonly PdfPanelDropDown _dropDown;
    private IReadOnlyList<int>? _chosenIndices;
    private PdfAnnotationVisualStateKind _visualState;
    private int? _pressedIndex;
    private bool _isDraggingScrollBar;

    /// <summary>
    /// Initializes the editor of <paramref name="field"/>, which opens <paramref name="dropDown"/>.
    /// </summary>
    public PdfPanelComboBoxEditor(
        PdfPanelContext context,
        PdfAnnotationPopup widget,
        PdfChoiceFormField field,
        PdfFieldBox box,
        PdfFieldTextStyle style,
        PdfPanelDropDown dropDown)
        : base(context, widget)
    {
        _field = field;
        _box = box;
        _style = style;
        _content = new PdfFieldComboBoxContent(style, box.ContentBox);
        _dropDown = dropDown;
        _dropDown.OptionClicked += OnOptionClicked;
    }

    /// <inheritdoc />
    public override PdfRectangle? OuterBounds => _dropDown.Bounds;

    /// <inheritdoc />
    protected override bool HasChanges => _chosenIndices?.Count > 0 && !_chosenIndices.SequenceEqual(_field.SelectedIndices);

    /// <inheritdoc />
    public override void Close()
    {
        _dropDown.OptionClicked -= OnOptionClicked;
        _dropDown.Close();
    }

    /// <inheritdoc />
    public override void Synchronize()
    {
        _dropDown.Synchronize();

        PdfPoint? pressedPoint = GetPressedPoint();
        int? pressedIndex = (pressedPoint != null) ? _dropDown.ListBox?.GetOptionAt(pressedPoint.Value) : null;
        PdfAnnotationVisualStateKind visualState = (Widget.PanelAnnotation.PointerState == PdfPanelPointerState.Pressed)
            ? PdfAnnotationVisualStateKind.Down
            : PdfAnnotationVisualStateKind.Normal;

        IsChanged |= _dropDown.IsChanged || pressedIndex != _pressedIndex || visualState != _visualState;
        _dropDown.IsChanged = false;
        _pressedIndex = pressedIndex;
        _visualState = visualState;
    }

    /// <inheritdoc />
    public override void Draw(IPdfCommandProcessor processor)
    {
        _box.Draw(processor, _visualState);

        processor.Process(SaveStateCommand.Instance);
        _box.ClipContent(processor);
        _content.DrawArrow(processor, isOpen: _dropDown.ListBox != null);
        _content.DrawValue(processor, _field);
        processor.Process(RestoreStateCommand.Instance);

        _dropDown.Draw(processor, _pressedIndex);
    }

    /// <inheritdoc />
    public override bool PressKey(PdfPanelKey key, PdfPanelKeyModifiers modifiers)
    {
        switch (key)
        {
            case PdfPanelKey.Up or PdfPanelKey.Down when modifiers is PdfPanelKeyModifiers.None or PdfPanelKeyModifiers.Shift:
            {
                return Move((key == PdfPanelKey.Down) ? 1 : -1);
            }
            case PdfPanelKey.Space when modifiers == PdfPanelKeyModifiers.None:
            {
                return ChooseOption() || Open();
            }
            case PdfPanelKey.Enter when modifiers == PdfPanelKeyModifiers.None:
            {
                return ChooseOption();
            }
            case PdfPanelKey.Escape when modifiers == PdfPanelKeyModifiers.None && _dropDown.ListBox != null:
            {
                _dropDown.Close();
                return true;
            }
            default:
            {
                return false;
            }
        }
    }

    /// <inheritdoc />
    public override void Click(in PdfPoint point, PdfPanelKeyModifiers modifiers, int clickCount)
    {
        if (_dropDown.ListBox != null)
        {
            _dropDown.Close();
        }
        else
        {
            Open();
        }
    }

    /// <inheritdoc />
    public override void StartDrag(in PdfPoint point, PdfPanelKeyModifiers modifiers, int clickCount)
        => _isDraggingScrollBar = _dropDown.ListBox?.GrabScrollBar(point) == true;

    /// <inheritdoc />
    public override void Drag(in PdfPoint point)
    {
        if (_isDraggingScrollBar)
        {
            _dropDown.ListBox?.DragScrollBar(point);
            IsChanged = true;
        }
    }

    /// <inheritdoc />
    public override bool CanScrollAt(in PdfPoint point) => _dropDown.ListBox?.CanScroll == true && _dropDown.Contains(point);

    /// <inheritdoc />
    public override void Scroll(float distance, PdfPoint? pointerPoint)
    {
        _dropDown.ListBox?.ScrollBy(distance);
        IsChanged = true;

        if (pointerPoint != null)
        {
            _dropDown.SelectAt(pointerPoint.Value);
        }
    }

    /// <inheritdoc />
    protected override void Write()
    {
        if (_chosenIndices != null)
        {
            _field.Select(_chosenIndices);
            _chosenIndices = null;
        }
    }

    private bool Open() => _dropDown.Open(Space, _field, _style);

    /// <summary>
    /// Selects the next or previous option of the open list, or opens it, and returns whether it did either.
    /// </summary>
    private bool Move(int step)
    {
        if (_dropDown.ListBox == null)
        {
            return Open();
        }

        _dropDown.ListBox.Move(step, extendsSelection: false);
        IsChanged = true;

        return true;
    }

    /// <summary>
    /// Writes the option selected in the list to the field, closes the list and returns whether it was open.
    /// </summary>
    private bool ChooseOption()
    {
        if (_dropDown.ListBox == null)
        {
            return false;
        }

        _chosenIndices = _dropDown.ListBox.SelectedIndices;
        _dropDown.Close();
        Commit();
        _chosenIndices = null;

        return true;
    }

    private void OnOptionClicked(object? sender, EventArgs args) => ChooseOption();
}

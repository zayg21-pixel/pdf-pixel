using PdfPixel.Annotations;
using PdfPixel.Commands;
using PdfPixel.Forms;
using PdfPixel.Forms.Rendering;
using PdfPixel.Geometry;
using PdfPixel.Objects;
using PdfPixel.PdfPanel.Annotations;
using PdfPixel.PdfPanel.Input;
using PdfPixel.Text;
using System;
using System.Collections.Generic;

namespace PdfPixel.PdfPanel.Forms;

/// <summary>
/// Edits the value of a combo box, which the user chooses in a list that opens next to it, or types when the field takes any
/// text.
/// </summary>
internal sealed class PdfPanelComboBoxEditor : PdfPanelFieldEditor
{
    private readonly PdfChoiceFormField _field;
    private readonly PdfFieldBox _box;
    private readonly PdfFieldTextStyle _style;
    private readonly PdfFieldComboBoxContent _content;
    private readonly PdfPanelDropDown _dropDown;
    private readonly PdfPanelTextControl? _textControl;
    private PdfString? _originalValue;
    private int? _chosenIndex;
    private PdfAnnotationVisualStateKind _visualState;
    private bool _isDraggingScrollBar;
    private bool _isDraggingText;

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
        _originalValue = GetValue();

        if (field.AllowsText)
        {
            PdfPanelTextBox textBox = new(Space, box, _content.ValueBox, style, PdfFieldComboBoxContent.GetValueText(field));
            _textControl = new PdfPanelTextControl(context, Space, textBox);
        }
    }

    /// <inheritdoc />
    public override PdfRectangle? OuterBounds => _dropDown.Bounds;

    /// <inheritdoc />
    public override PdfPanelTextControl? TextControl => _textControl;

    /// <inheritdoc />
    public override bool IsFieldChanged => _textControl != null && GetValue() != _originalValue;

    /// <inheritdoc />
    public override PdfPanelCursor DragCursor => _isDraggingText ? PdfPanelCursor.IBeam : PdfPanelCursor.Arrow;

    /// <inheritdoc />
    protected override bool HasChanges => _textControl?.IsTextChanged == true || (_chosenIndex != null && _chosenIndex != GetSelectedIndex());

    /// <inheritdoc />
    public override void Close()
    {
        _dropDown.OptionClicked -= OnOptionClicked;
        _dropDown.Close();
    }

    /// <inheritdoc />
    public override void Synchronize()
    {
        // The user went on in the text instead of choosing in the list.
        if (_textControl?.IsChanged == true)
        {
            _dropDown.Close();
        }

        base.Synchronize();
        _dropDown.Synchronize(GetPressedPoint());

        PdfAnnotationVisualStateKind visualState = (Widget.PanelAnnotation.PointerState == PdfPanelPointerState.Pressed)
            ? PdfAnnotationVisualStateKind.Down
            : PdfAnnotationVisualStateKind.Normal;

        IsChanged |= _dropDown.IsChanged || visualState != _visualState;
        _dropDown.IsChanged = false;
        _visualState = visualState;
    }

    /// <inheritdoc />
    public override void Draw(IPdfCommandProcessor processor)
    {
        if (_textControl != null)
        {
            _textControl.Draw(processor);
        }
        else
        {
            _box.Draw(processor, _visualState);
        }

        processor.Process(SaveStateCommand.Instance);
        _box.ClipContent(processor);
        _content.DrawArrow(processor, isOpen: _dropDown.ListBox != null);

        if (_textControl == null)
        {
            _content.DrawValue(processor, _field);
        }

        processor.Process(RestoreStateCommand.Instance);

        _dropDown.Draw(processor);
    }

    /// <inheritdoc />
    public override bool PressKey(PdfPanelKey key, PdfPanelKeyModifiers modifiers)
    {
        switch (key)
        {
            case PdfPanelKey.Up or PdfPanelKey.Down when modifiers is PdfPanelKeyModifiers.None or PdfPanelKeyModifiers.Shift:
            {
                return _dropDown.Move((key == PdfPanelKey.Down) ? 1 : -1) || Open();
            }
            case PdfPanelKey.Space when modifiers == PdfPanelKeyModifiers.None && _textControl == null:
            {
                return ChooseOption() || Open();
            }
            case PdfPanelKey.Enter when modifiers == PdfPanelKeyModifiers.None && _dropDown.ListBox != null:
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
                return base.PressKey(key, modifiers);
            }
        }
    }

    /// <inheritdoc />
    public override void Click(in PdfPoint point, PdfPanelKeyModifiers modifiers, int clickCount)
    {
        bool isOpen = _dropDown.ListBox != null;
        _dropDown.Close();

        if (_textControl != null && IsOverText(point))
        {
            _textControl.Click(point, modifiers, clickCount);
        }
        else if (!isOpen)
        {
            Open();
        }
    }

    /// <inheritdoc />
    public override void StartDrag(in PdfPoint point, PdfPanelKeyModifiers modifiers, int clickCount)
    {
        _isDraggingScrollBar = _dropDown.ListBox?.GrabScrollBar(point) == true;
        _isDraggingText = IsOverText(point);

        if (_isDraggingText)
        {
            _dropDown.Close();
            _textControl?.StartDrag(point, modifiers, clickCount);
        }
    }

    /// <inheritdoc />
    public override void Drag(in PdfPoint point)
    {
        if (_isDraggingText)
        {
            _textControl?.Drag(point);
        }
        else if (_isDraggingScrollBar)
        {
            _dropDown.ListBox?.DragScrollBar(point);
            IsChanged = true;
        }
    }

    /// <inheritdoc />
    public override bool HasArrowCursor(in PdfPoint point) => _textControl != null && !IsOverText(point);

    /// <inheritdoc />
    public override bool CanScrollAt(in PdfPoint point) => _dropDown.CanScrollAt(point);

    /// <inheritdoc />
    public override void Scroll(float distance, PdfPoint? pointerPoint) => _dropDown.Scroll(distance, pointerPoint);

    /// <inheritdoc />
    protected override void Write()
    {
        int? index = (_textControl != null) ? FindOption(_textControl.Text) : _chosenIndex;

        if (index != null)
        {
            _field.Select([index.Value]);
        }
        else if (_textControl != null)
        {
            _field.SetText(_textControl.Text.EncodePdfString());
        }

        _chosenIndex = null;
        _textControl?.AcceptText();
        _originalValue = GetValue();
    }

    private bool Open()
        => _dropDown.Open(Space, _field, _style, selectedIndex: (_textControl != null) ? FindOption(_textControl.Text) : GetSelectedIndex());

    private PdfString? GetValue() => (_field.Value.Count > 0) ? _field.Value[0] : null;

    private int? GetSelectedIndex() => (_field.SelectedIndices.Count > 0) ? _field.SelectedIndices[0] : null;

    private string GetOptionText(int index) => PdfTextCharacters.JoinLines(_field.Options[index].DisplayText.DecodePdfString());

    /// <summary>
    /// Returns whether <paramref name="point"/> is over the part of the field the user types into.
    /// </summary>
    private bool IsOverText(in PdfPoint point) => _textControl != null && point.X < _content.ArrowBox.Left && !_dropDown.Contains(point);

    /// <summary>
    /// Returns the index of the option that shows <paramref name="text"/>, or <see langword="null"/> when there is none. Of
    /// several ones, it is the one the user chose, or the one selected before.
    /// </summary>
    private int? FindOption(string text)
    {
        int? preferredIndex = _chosenIndex ?? GetSelectedIndex();

        if (preferredIndex != null && GetOptionText(preferredIndex.Value) == text)
        {
            return preferredIndex;
        }

        for (int index = 0; index < _field.Options.Count; index++)
        {
            if (GetOptionText(index) == text)
            {
                return index;
            }
        }

        return null;
    }

    /// <summary>
    /// Takes the option selected in the list, closes the list and returns whether it was open. The option is written to the
    /// field at once, unless the user can edit its text further.
    /// </summary>
    private bool ChooseOption()
    {
        if (_dropDown.ListBox == null)
        {
            return false;
        }

        IReadOnlyList<int> selectedIndices = _dropDown.ListBox.SelectedIndices;
        _chosenIndex = (selectedIndices.Count > 0) ? selectedIndices[0] : null;
        _dropDown.Close();

        if (_textControl != null && _chosenIndex != null)
        {
            _textControl.ReplaceText(GetOptionText(_chosenIndex.Value));
        }

        if (_textControl == null || (_field.Flags & PdfFormFieldFlags.CommitOnSelChange) != 0)
        {
            Commit();
            _chosenIndex = null;
        }

        return true;
    }

    private void OnOptionClicked(object? sender, EventArgs args) => ChooseOption();
}

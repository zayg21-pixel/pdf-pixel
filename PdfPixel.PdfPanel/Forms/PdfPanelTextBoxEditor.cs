using PdfPixel.Commands;
using PdfPixel.Forms;
using PdfPixel.Forms.Rendering;
using PdfPixel.Geometry;
using PdfPixel.Objects;
using PdfPixel.PdfPanel.Annotations;
using PdfPixel.PdfPanel.Input;

namespace PdfPixel.PdfPanel.Forms;

/// <summary>
/// Edits the text of a text field.
/// </summary>
internal sealed class PdfPanelTextBoxEditor : PdfPanelFieldEditor
{
    private readonly PdfTextFormField _field;
    private readonly PdfPanelTextControl _textControl;
    private PdfString? _originalValue;

    /// <summary>
    /// Initializes the editor of <paramref name="field"/>.
    /// </summary>
    public PdfPanelTextBoxEditor(
        PdfPanelContext context,
        PdfAnnotationPopup widget,
        PdfTextFormField field,
        PdfFieldBox box,
        PdfFieldTextStyle style)
        : base(context, widget)
    {
        _field = field;
        _originalValue = field.Value;

        PdfPanelTextBox textBox = new(Space, box, style, field, field.Value?.DecodePdfString() ?? string.Empty);
        _textControl = new PdfPanelTextControl(context, Space, textBox);
    }

    /// <inheritdoc />
    public override PdfPanelTextControl TextControl => _textControl;

    /// <inheritdoc />
    public override bool IsFieldChanged => _field.Value != _originalValue;

    /// <inheritdoc />
    public override PdfPanelCursor DragCursor => _textControl.DragCursor;

    /// <inheritdoc />
    protected override bool HasChanges => _textControl.IsTextChanged;

    /// <inheritdoc />
    public override void Draw(IPdfCommandProcessor processor) => _textControl.Draw(processor);

    /// <inheritdoc />
    public override void Click(in PdfPoint point, PdfPanelKeyModifiers modifiers, int clickCount)
        => _textControl.Click(point, modifiers, clickCount);

    /// <inheritdoc />
    public override void StartDrag(in PdfPoint point, PdfPanelKeyModifiers modifiers, int clickCount)
        => _textControl.StartDrag(point, modifiers, clickCount);

    /// <inheritdoc />
    public override void Drag(in PdfPoint point) => _textControl.Drag(point);

    /// <inheritdoc />
    public override bool HasArrowCursor(in PdfPoint point) => _textControl.IsOverScrollBar(point);

    /// <inheritdoc />
    public override bool CanScrollAt(in PdfPoint point) => _textControl.CanScroll;

    /// <inheritdoc />
    public override void Scroll(float distance, PdfPoint? pointerPoint) => _textControl.Scroll(distance);

    /// <inheritdoc />
    protected override void Write()
    {
        _field.SetText(_textControl.Text.EncodePdfString());
        _textControl.AcceptText();
        _originalValue = _field.Value;
    }
}

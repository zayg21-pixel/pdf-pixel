using PdfPixel.Annotations;
using PdfPixel.Commands;
using PdfPixel.Forms;
using PdfPixel.Forms.Rendering;

namespace PdfPixel.PdfPanel.Forms;

/// <summary>
/// A combo box while it is edited: its box, the value of its field and the arrow that shows whether the options are open.
/// </summary>
internal sealed class PdfPanelComboBox
{
    private readonly PdfFieldBox _box;
    private readonly PdfFieldComboBoxContent _content;

    /// <summary>
    /// Initializes the combo box of <paramref name="field"/> in <paramref name="box"/>.
    /// </summary>
    public PdfPanelComboBox(PdfFieldBox box, PdfFieldTextStyle style, PdfChoiceFormField field)
    {
        _box = box;
        _content = new PdfFieldComboBoxContent(style, box.ContentBox);
        Style = style;
        Field = field;
    }

    /// <summary>
    /// Style of the text.
    /// </summary>
    public PdfFieldTextStyle Style { get; }

    /// <summary>
    /// Field whose value is shown.
    /// </summary>
    public PdfChoiceFormField Field { get; }

    /// <summary>
    /// Draws the combo box, its box in <paramref name="visualState"/> and the arrow up when <paramref name="isOpen"/> is set.
    /// </summary>
    public void Draw(IPdfCommandProcessor processor, PdfAnnotationVisualStateKind visualState, bool isOpen)
    {
        _box.Draw(processor, visualState);

        processor.Process(SaveStateCommand.Instance);
        _box.ClipContent(processor);
        _content.DrawArrow(processor, isOpen);
        _content.DrawValue(processor, Field);
        processor.Process(RestoreStateCommand.Instance);
    }
}

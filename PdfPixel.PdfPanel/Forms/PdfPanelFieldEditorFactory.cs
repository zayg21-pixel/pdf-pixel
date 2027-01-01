using PdfPixel.Annotations;
using PdfPixel.Forms;
using PdfPixel.Forms.Rendering;
using PdfPixel.PdfPanel.Annotations;

namespace PdfPixel.PdfPanel.Forms;

/// <summary>
/// Creates the editors of form fields.
/// </summary>
internal sealed class PdfPanelFieldEditorFactory
{
    private static readonly PdfRenderingParameters RenderingParameters = new();

    private readonly PdfPanelContext _context;
    private readonly PdfPanelDropDown _dropDown;

    /// <summary>
    /// Initializes a new instance whose combo boxes open <paramref name="dropDown"/>.
    /// </summary>
    public PdfPanelFieldEditorFactory(PdfPanelContext context, PdfPanelDropDown dropDown)
    {
        _context = context;
        _dropDown = dropDown;
    }

    /// <summary>
    /// Creates the editor of the field of <paramref name="widget"/>, or returns <see langword="null"/> when it has none.
    /// </summary>
    public PdfPanelFieldEditor? Create(PdfAnnotationPopup widget)
    {
        if (widget.PageAnnotation.Content is not PdfWidgetAnnotation { Field: PdfTextFormField or PdfChoiceFormField } annotation)
        {
            return null;
        }

        PdfFieldBox box = new(annotation, annotation.UprightRectangle);

        if (!box.ContentBox.HasArea)
        {
            return null;
        }

        // The text is laid out with the fonts of the document.
        lock (_context.Document.DocumentLocker)
        {
            switch (annotation.Field)
            {
                case PdfTextFormField field when annotation.IsEditableTextWidget():
                {
                    return new PdfPanelTextBoxEditor(_context, widget, field, box, new PdfFieldTextStyle(annotation, RenderingParameters));
                }
                case PdfChoiceFormField { IsListBox: true } field:
                {
                    return new PdfPanelListBoxEditor(_context, widget, field, box, new PdfFieldTextStyle(annotation, RenderingParameters));
                }
                case PdfChoiceFormField field:
                {
                    return new PdfPanelComboBoxEditor(_context, widget, field, box, new PdfFieldTextStyle(annotation, RenderingParameters), _dropDown);
                }
                default:
                {
                    return null;
                }
            }
        }
    }
}

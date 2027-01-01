namespace PdfPixel.PdfPanel.Actions;

/// <summary>
/// What triggered an action performed by <see cref="PdfPanelActions"/>.
/// </summary>
public enum PdfPanelActionSource
{
    /// <summary>
    /// The document was opened.
    /// </summary>
    DocumentOpen,

    /// <summary>
    /// The page became the current page.
    /// </summary>
    PageOpen,

    /// <summary>
    /// The page stopped being the current page.
    /// </summary>
    PageClose,

    /// <summary>
    /// A link annotation activated by the pointer.
    /// </summary>
    LinkAnnotationClick,

    /// <summary>
    /// A file attachment annotation activated by the pointer.
    /// </summary>
    FileAttachmentAnnotationClick,

    /// <summary>
    /// A form widget activated by the pointer or the keyboard.
    /// </summary>
    WidgetAnnotationActivation,

    /// <summary>
    /// An outline item (bookmark) activated by the user.
    /// </summary>
    Outline
}

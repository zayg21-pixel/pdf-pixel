namespace PdfPixel.PdfPanel.Annotations;

/// <summary>
/// How the panel draws an annotation.
/// </summary>
internal enum PdfPanelAnnotationKind
{
    /// <summary>
    /// Drawn into the tiles of the page, always the same.
    /// </summary>
    Static,

    /// <summary>
    /// Drawn over the tiles of the page, as it changes with the pointer or with the value of its field.
    /// </summary>
    Dynamic,

    /// <summary>
    /// Not drawn: an editor is shown in its place.
    /// </summary>
    Editing
}

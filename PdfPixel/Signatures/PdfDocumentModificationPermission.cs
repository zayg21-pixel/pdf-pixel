namespace PdfPixel.Signatures;

/// <summary>
/// Changes to a signed document that keep its signature valid.
/// </summary>
public enum PdfDocumentModificationPermission
{
    /// <summary>
    /// Unknown permission.
    /// </summary>
    Unknown = 0,

    /// <summary>
    /// No changes.
    /// </summary>
    None = 1,

    /// <summary>
    /// Filling in forms, instantiating page templates and signing.
    /// </summary>
    Forms = 2,

    /// <summary>
    /// The changes of <see cref="Forms"/>, and creating, deleting and modifying annotations.
    /// </summary>
    FormsAndAnnotations = 3
}

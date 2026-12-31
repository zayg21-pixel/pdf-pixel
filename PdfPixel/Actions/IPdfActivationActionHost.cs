namespace PdfPixel.Actions;

/// <summary>
/// An object that performs an action when the user activates it, e.g. by clicking on it.
/// </summary>
public interface IPdfActivationActionHost
{
    /// <summary>
    /// Action performed when the object is activated, or <see langword="null"/> when absent.
    /// </summary>
    PdfAction? Action { get; }
}

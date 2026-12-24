namespace PdfPixel.PostScript.Tokenization;

/// <summary>
/// Tells how far a program is read.
/// </summary>
internal enum PostScriptTokenizationStatus
{
    /// <summary>
    /// The next token is read.
    /// </summary>
    Reading,

    /// <summary>
    /// The whole program is read.
    /// </summary>
    Completed,

    /// <summary>
    /// An error ended the reading.
    /// </summary>
    Error
}

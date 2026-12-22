namespace PdfPixel.Jpx;

/// <summary>
/// Registration values of a COM marker segment; a value read from a file may be none of these.
/// </summary>
public enum JpxCommentRegistration : ushort
{
    /// <summary>
    /// Binary data.
    /// </summary>
    Binary = 0,

    /// <summary>
    /// Latin-1 text.
    /// </summary>
    Latin1Text = 1
}

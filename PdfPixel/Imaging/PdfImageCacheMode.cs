namespace PdfPixel.Imaging;

/// <summary>
/// When the decoded data of a document's images is dropped.
/// </summary>
public enum PdfImageCacheMode
{
    /// <summary>
    /// After each draw or decode, the data of the images released longest ago is dropped until the rest fits the
    /// capacity.
    /// </summary>
    Automatic,

    /// <summary>
    /// The data is kept until <see cref="IPdfDocument.TrimImageCache"/> is called.
    /// </summary>
    Manual
}

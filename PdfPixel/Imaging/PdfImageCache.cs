namespace PdfPixel.Imaging;

/// <summary>
/// Decoded image data kept for reuse: the decoded image tiles and the images decoded whole.
/// </summary>
public class PdfImageCache
{
    /// <summary>
    /// Initializes an empty cache.
    /// </summary>
    public PdfImageCache()
    {
        Tiles = new PdfDecodedImageCache();
        WholeImages = new PdfDecodedImageCache();
    }

    /// <summary>
    /// Gets the decoded tiles of images decoded in tiles.
    /// </summary>
    public PdfDecodedImageCache Tiles { get; }

    /// <summary>
    /// Gets the images decoded whole.
    /// </summary>
    public PdfDecodedImageCache WholeImages { get; }

    /// <summary>
    /// Drops everything the cache keeps, returning the decoded data to its memory pool.
    /// </summary>
    public virtual void Clear()
    {
        Tiles.Clear();
        WholeImages.Clear();
    }
}

using System.Collections.Generic;

namespace PdfPixel.Imaging;

/// <summary>
/// Image cache of a document, which also keeps the inline images read from its content streams. An inline image that
/// repeats, in the same content stream or in another one such as a form or the glyph procedure of a Type3 font, is read
/// once and shared.
/// </summary>
internal sealed class PdfDocumentImageCache : PdfImageCache
{
    private readonly Dictionary<InlineImageKey, PdfStreamImage> _inlineImages = [];

    /// <summary>
    /// Returns the inline image kept under <paramref name="key"/>, or null when none is.
    /// </summary>
    public PdfStreamImage? GetInlineImage(in InlineImageKey key)
    {
        _inlineImages.TryGetValue(key, out PdfStreamImage? image);

        return image;
    }

    /// <summary>
    /// Keeps <paramref name="image"/> as the inline image under <paramref name="key"/>; the cache owns it from now on.
    /// </summary>
    public void AddInlineImage(in InlineImageKey key, PdfStreamImage image) => _inlineImages[key] = image;

    /// <summary>
    /// Drops everything the cache keeps, returning the decoded data to its memory pool, and disposes the inline images:
    /// recordings made before no longer draw them.
    /// </summary>
    public override void Clear()
    {
        base.Clear();

        foreach (PdfStreamImage image in _inlineImages.Values)
        {
            image.Dispose();
        }

        _inlineImages.Clear();
    }
}

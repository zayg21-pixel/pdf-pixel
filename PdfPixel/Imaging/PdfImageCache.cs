using PdfPixel.Memory;
using System;
using System.Collections.Generic;

namespace PdfPixel.Imaging;

/// <summary>
/// Images a document keeps for reuse: the decoded image tiles, the images decoded whole, and the inline images read
/// from its content streams. An inline image that repeats, in the same content stream or in another one such as a form
/// or the glyph procedure of a Type3 font, is read once and shared.
/// </summary>
public sealed class PdfImageCache
{
    private readonly Dictionary<InlineImageKey, PdfImage> _inlineImages = [];

    internal PdfImageCache(PdfMemoryPool memoryPool)
    {
        Tiles = new PdfDecodedImageCache(memoryPool, PdfMemoryCategory.ImageTiles);
        WholeImages = new PdfDecodedImageCache(memoryPool, PdfMemoryCategory.WholeImages);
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
    /// Returns the inline image kept under <paramref name="key"/>, or null when none is.
    /// </summary>
    internal PdfImage? GetInlineImage(in InlineImageKey key)
    {
        _inlineImages.TryGetValue(key, out PdfImage? image);

        return image;
    }

    /// <summary>
    /// Keeps <paramref name="image"/> as the inline image under <paramref name="key"/>.
    /// </summary>
    internal void AddInlineImage(in InlineImageKey key, PdfImage image)
        => _inlineImages[key] = image ?? throw new ArgumentNullException(nameof(image));

    /// <summary>
    /// Drops every kept image and decoded data.
    /// </summary>
    internal void Clear()
    {
        _inlineImages.Clear();
        Tiles.Clear();
        WholeImages.Clear();
    }
}

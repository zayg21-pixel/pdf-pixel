using PdfPixel.PdfPanel.Caching;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace PdfPixel.PdfPanel.Scheduling;

/// <summary>
/// Work item that clears the given types of cached content of pages under the document lock, then invokes a callback
/// when one is given.
/// </summary>
internal sealed class PdfPageClearCacheWorkItem : IWorkItem
{
    private readonly PdfPanelDocument _panelDocument;
    private readonly IReadOnlyList<PdfPanelPage> _pages;
    private readonly CachedContentType _contentTypes;
    private readonly long _wholeImageCacheCapacity;
    private readonly Action<CachedContentType>? _onCleared;

    /// <summary>
    /// Initializes the work item for the given pages of <paramref name="panelDocument"/> and content types;
    /// <see cref="CachedContentType.WholeImages"/> trims the document's images decoded whole to
    /// <paramref name="wholeImageCacheCapacity"/> bytes after the pages are cleared.
    /// </summary>
    public PdfPageClearCacheWorkItem(
        PdfPanelDocument panelDocument,
        IReadOnlyList<PdfPanelPage> pages,
        CachedContentType contentTypes,
        long wholeImageCacheCapacity,
        Action<CachedContentType>? onCleared)
    {
        _panelDocument = panelDocument ?? throw new ArgumentNullException(nameof(panelDocument));
        _pages = pages ?? throw new ArgumentNullException(nameof(pages));
        _contentTypes = contentTypes;
        _wholeImageCacheCapacity = wholeImageCacheCapacity;
        _onCleared = onCleared;
    }

    /// <inheritdoc />
    public bool IsSkippable => false;

    /// <inheritdoc />
    public ValueTask ProcessAsync()
    {
        lock (_panelDocument.DocumentLocker)
        {
            foreach (PdfPanelPage page in _pages)
            {
                page.CacheEntry.Clear(_contentTypes);
            }

            if ((_contentTypes & CachedContentType.WholeImages) != 0)
            {
                _panelDocument.Document.ImageCache.WholeImages.Trim(_wholeImageCacheCapacity);
            }
        }

        _onCleared?.Invoke(_contentTypes);

        return default;
    }
}

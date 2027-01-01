using PdfPixel.Annotations;
using PdfPixel.Commands;
using PdfPixel.PdfPanel.Annotations;
using System;
using System.Collections.Generic;

namespace PdfPixel.PdfPanel.Caching;

/// <summary>
/// Lightweight container for cached page rendering artifacts.
/// </summary>
internal sealed class PdfPageCacheEntry : IDisposable
{
    private readonly object _renderingLocker = new();
    private bool _disposed;

    /// <summary>
    /// Initializes a cache entry for the given page number.
    /// </summary>
    public PdfPageCacheEntry(int pageNumber)
    {
        if (pageNumber < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(pageNumber));
        }

        Content = new PdfPageCacheEntryItem(pageNumber);
        AnnotationContent = new PdfPageCacheEntryItem(pageNumber);
    }

    /// <summary>
    /// Main page content.
    /// </summary>
    public PdfPageCacheEntryItem Content { get; }

    /// <summary>
    /// Page annotation content.
    /// </summary>
    public PdfPageCacheEntryItem AnnotationContent { get; }

    /// <summary>
    /// Gets the page's annotations, or <see langword="null"/> until a work item loads them.
    /// </summary>
    public IReadOnlyList<PdfPanelAnnotation>? Annotations { get; private set; }

    /// <summary>
    /// Gets whether the page has annotations that are not drawn into its tiles; <see langword="false"/> until a work item
    /// loads them.
    /// </summary>
    public bool HasDynamicAnnotations { get; private set; }

    /// <summary>
    /// Gets the page's annotation popups, or <see langword="null"/> until a work item loads them.
    /// </summary>
    public PdfAnnotationPopup[]? Popups { get; private set; }

    /// <summary>
    /// Loads the annotations of <paramref name="page"/> and their popups once; returns whether this call loaded them.
    /// Called under the document locker.
    /// </summary>
    public bool LoadAnnotations(PdfPanelPage page)
    {
        ThrowIfDisposed();

        if (Popups != null)
        {
            return false;
        }

        List<PdfPanelAnnotation> annotations = [];

        foreach (PdfPageAnnotation pageAnnotation in page.PdfPage.GetAnnotations())
        {
            annotations.Add(new PdfPanelAnnotation(pageAnnotation));
        }

        HasDynamicAnnotations = annotations.Exists(annotation => annotation.Kind != PdfPanelAnnotationKind.Static);
        Annotations = annotations;
        Popups = page.PanelDocument.CreateAnnotationPopups(annotations);

        return true;
    }

    /// <summary>
    /// Observer used during page and annotation command recording. Held here so the provider can cancel it.
    /// </summary>
    public IPdfCancellableExecutionObserver? ParseObserver { get; private set; }

    /// <summary>
    /// Observer used during text and content item extraction. Held here so the provider can cancel it.
    /// </summary>
    public IPdfCancellableExecutionObserver? ContentObserver { get; private set; }

    /// <summary>
    /// Prepares the entry for a new decode pass.
    /// Keeps the parse observer if one already exists, creating it only when missing;
    /// always cancels and replaces the content observer.
    /// </summary>
    public void InitializeForRendering(IPdfExecutionObserverFactory observerFactory, int pageNumber)
    {
        if (observerFactory == null)
        {
            throw new ArgumentNullException(nameof(observerFactory));
        }

        ThrowIfDisposed();

        lock (_renderingLocker)
        {
            if (ParseObserver == null)
            {
                ParseObserver = observerFactory.CreateParseObserver(pageNumber);
            }

            ContentObserver?.Cancel();
            ContentObserver?.Dispose();
            ContentObserver = observerFactory.CreateContentObserver(pageNumber);
        }
    }


    /// <summary>
    /// Cancels any in-progress work and clears the observers. Safe to call from any thread.
    /// </summary>
    public void Cancel()
    {
        ThrowIfDisposed();

        lock (_renderingLocker)
        {
            ParseObserver?.Cancel();
            ParseObserver?.Dispose();
            ParseObserver = null;

            ContentObserver?.Cancel();
            ContentObserver?.Dispose();
            ContentObserver = null;
        }
    }

    /// <summary>
    /// Clears the given types of cached content. Must be called from a work item.
    /// </summary>
    public void Clear(CachedContentType contentTypes)
    {
        ThrowIfDisposed();

        if ((contentTypes & CachedContentType.Content) != 0)
        {
            Content.ClearContent();
            AnnotationContent.ClearContent();
        }

        if ((contentTypes & CachedContentType.Words) != 0)
        {
            Content.Text.SetContent(null);
        }
    }

    private void ThrowIfDisposed()
    {
        if (_disposed)
        {
            throw new ObjectDisposedException(nameof(PdfPageCacheEntry));
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        Cancel();
        Clear(CachedContentType.All);
        _disposed = true;
    }
}

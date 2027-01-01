using PdfPixel.Commands;
using PdfPixel.Geometry;
using System;
using System.Collections.Generic;

namespace PdfPixel.PdfPanel.Rendering;

/// <summary>
/// Graphics of the panel and of the application drawn over page content.
/// </summary>
public sealed class PdfPanelGraphics
{
    private readonly PdfPanelContext _context;
    private readonly Dictionary<int, PdfPanelPageGraphics> _pages = [];
    private readonly Dictionary<int, PdfRectangle[]?> _updatedAreas = [];

    internal PdfPanelGraphics(PdfPanelContext context) => _context = context ?? throw new ArgumentNullException(nameof(context));

    /// <summary>
    /// Gets or sets the provider of the application's page graphics, drawn under the annotation bubbles.
    /// <see cref="PdfPanelContext.Render"/> calls it for each visible page.
    /// </summary>
    public PdfPanelPageGraphicsProvider? OnPageRendering { get; set; }

    /// <summary>
    /// Replaces the recording of <paramref name="layer"/> on the given page. A <see langword="null"/> recording empties
    /// the layer.
    /// </summary>
    /// <param name="pageNumber">The 1-based page number.</param>
    /// <param name="layer">The layer to replace the recording of.</param>
    /// <param name="recording">The new recording, or <see langword="null"/> for none.</param>
    /// <param name="area">The area the recording draws inside, in page space, or <see langword="null"/> when it can draw
    /// anywhere on the page. Only the tiles the previous and the new area reach are drawn again.</param>
    internal void SetRecording(int pageNumber, PdfPanelGraphicsLayer layer, PdfCommandRecorder? recording, PdfRectangle? area = null)
    {
        if (!_pages.TryGetValue(pageNumber, out PdfPanelPageGraphics? page))
        {
            if (recording == null)
            {
                return;
            }

            page = new PdfPanelPageGraphics();
            _pages[pageNumber] = page;
        }

        page.SetRecording(layer, recording, area);
    }

    /// <summary>
    /// Replaces the application's recordings with those <see cref="OnPageRendering"/> returns for the pages of the
    /// panel's frame, none for every other page, and composes the graphics.
    /// </summary>
    internal void Update()
    {
        PdfPanelFrame? frame = _context.Frame;

        if (frame == null)
        {
            return;
        }

        HashSet<int> visiblePageNumbers = [];

        foreach (PdfPanelFramePage page in frame.Pages)
        {
            visiblePageNumbers.Add(page.Page.PageNumber);
            SetRecording(page.Page.PageNumber, PdfPanelGraphicsLayer.Application, OnPageRendering?.Invoke(page));
        }

        foreach (KeyValuePair<int, PdfPanelPageGraphics> page in _pages)
        {
            if (!visiblePageNumbers.Contains(page.Key))
            {
                page.Value.SetRecording(PdfPanelGraphicsLayer.Application, recording: null, area: null);
            }
        }

        Compose();
    }

    /// <summary>
    /// Composes the recording of every page with an updated layer.
    /// </summary>
    internal void Compose()
    {
        _updatedAreas.Clear();

        foreach (KeyValuePair<int, PdfPanelPageGraphics> page in _pages)
        {
            if (!page.Value.IsUpdated)
            {
                continue;
            }

            page.Value.Compose();
            _updatedAreas.Add(page.Key, page.Value.UpdatedAreas);
        }

        foreach (int pageNumber in _updatedAreas.Keys)
        {
            if (_pages[pageNumber].IsEmpty)
            {
                _pages.Remove(pageNumber);
            }
        }
    }

    /// <summary>
    /// Returns whether the last <see cref="Compose"/> changed the recording of the given page.
    /// </summary>
    internal bool IsUpdated(int pageNumber) => _updatedAreas.ContainsKey(pageNumber);

    /// <summary>
    /// Returns the areas of the given page the last <see cref="Compose"/> changed, in page space, or
    /// <see langword="null"/> for the whole page. The page must be updated.
    /// </summary>
    internal PdfRectangle[]? GetUpdatedAreas(int pageNumber) => _updatedAreas[pageNumber];

    /// <summary>
    /// Returns the composed recording of the given page, or <see langword="null"/> if the page has no graphics.
    /// </summary>
    internal PdfCommandRecorder? GetRecording(int pageNumber)
        => (_pages.TryGetValue(pageNumber, out PdfPanelPageGraphics? page)) ? page.Recording : null;
}

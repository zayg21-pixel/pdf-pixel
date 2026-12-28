using PdfPixel.Commands;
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
    private readonly HashSet<int> _updatedPageNumbers = [];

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
    internal void SetRecording(int pageNumber, PdfPanelGraphicsLayer layer, PdfCommandRecorder? recording)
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

        page.SetRecording(layer, recording);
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
                page.Value.SetRecording(PdfPanelGraphicsLayer.Application, recording: null);
            }
        }

        Compose();
    }

    /// <summary>
    /// Composes the recording of every page with an updated layer.
    /// </summary>
    internal void Compose()
    {
        _updatedPageNumbers.Clear();

        foreach (KeyValuePair<int, PdfPanelPageGraphics> page in _pages)
        {
            if (!page.Value.IsUpdated)
            {
                continue;
            }

            page.Value.Compose();
            _updatedPageNumbers.Add(page.Key);
        }

        foreach (int pageNumber in _updatedPageNumbers)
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
    internal bool IsUpdated(int pageNumber) => _updatedPageNumbers.Contains(pageNumber);

    /// <summary>
    /// Returns the composed recording of the given page, or <see langword="null"/> if the page has no graphics.
    /// </summary>
    internal PdfCommandRecorder? GetRecording(int pageNumber)
        => (_pages.TryGetValue(pageNumber, out PdfPanelPageGraphics? page)) ? page.Recording : null;
}

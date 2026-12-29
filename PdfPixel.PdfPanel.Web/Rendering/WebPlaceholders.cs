using PdfPixel.PdfPanel.Rendering;
using PdfPixel.PdfPanel.Thumbnails;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.Versioning;

namespace PdfPixel.PdfPanel.Web.Rendering;

/// <summary>
/// The placeholder thumbnails of the visible pages of a panel: one request per visible page while placeholders are
/// drawn, disposed when the page leaves.
/// </summary>
[SupportedOSPlatform("browser")]
internal sealed class WebPlaceholders
{
    private readonly Dictionary<int, PdfPanelThumbnailRequest> _requests = [];
    private readonly IPdfPanelRasterTargetFactory _targetFactory;
    private readonly EventHandler _ready;

    /// <summary>
    /// Initializes the placeholders, drawn on targets of <paramref name="targetFactory"/>, calling
    /// <paramref name="ready"/> when one is drawn.
    /// </summary>
    public WebPlaceholders(IPdfPanelRasterTargetFactory targetFactory, EventHandler ready)
    {
        _targetFactory = targetFactory;
        _ready = ready;
    }

    /// <summary>
    /// Requests the thumbnails of the visible pages of <paramref name="context"/> that are not requested whole, unless
    /// <paramref name="placeholderMode"/> is <see cref="PdfPanelThumbnailPlaceholderMode.None"/>, and disposes the
    /// requests of the pages that left.
    /// </summary>
    public void Update(PdfPanelContext context, PdfPanelThumbnailPlaceholderMode placeholderMode)
    {
        HashSet<int> visiblePageNumbers = [];

        if (context.Frame != null && placeholderMode != PdfPanelThumbnailPlaceholderMode.None)
        {
            foreach (PdfPanelFramePage page in context.Frame.Pages)
            {
                int visiblePageNumber = page.Page.PageNumber;
                visiblePageNumbers.Add(visiblePageNumber);

                if (!page.IsRequestedWhole && !_requests.ContainsKey(visiblePageNumber))
                {
                    PdfPanelThumbnailRequest request = context.Thumbnails.Request(visiblePageNumber, _targetFactory);
                    request.Ready += _ready;
                    _requests.Add(visiblePageNumber, request);
                }
            }
        }

        foreach (int pageNumber in _requests.Keys.Where(pageNumber => !visiblePageNumbers.Contains(pageNumber)).ToList())
        {
            Release(pageNumber);
        }
    }

    /// <summary>
    /// Returns the request of the placeholder of the page of <paramref name="pageNumber"/>, or <see langword="null"/>
    /// when it has none.
    /// </summary>
    public PdfPanelThumbnailRequest? Find(int pageNumber)
    {
        if (_requests.TryGetValue(pageNumber, out PdfPanelThumbnailRequest? request))
        {
            return request;
        }

        return null;
    }

    /// <summary>
    /// Disposes every request.
    /// </summary>
    public void Clear()
    {
        foreach (int pageNumber in _requests.Keys.ToList())
        {
            Release(pageNumber);
        }
    }

    private void Release(int pageNumber)
    {
        PdfPanelThumbnailRequest request = _requests[pageNumber];
        _requests.Remove(pageNumber);
        request.Ready -= _ready;
        request.Dispose();
    }
}

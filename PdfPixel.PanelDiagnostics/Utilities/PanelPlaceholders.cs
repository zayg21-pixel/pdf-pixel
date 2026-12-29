using PdfPixel.PdfPanel;
using PdfPixel.PdfPanel.Rendering;
using PdfPixel.PdfPanel.Thumbnails;
using System.Diagnostics;

namespace PdfPixel.PanelDiagnostics.Utilities;

/// <summary>
/// The placeholder thumbnails of the visible pages, held as a host drawing them holds them: one request per visible
/// page, disposed when the page leaves; logs each thumbnail drawn.
/// </summary>
internal sealed class PanelPlaceholders
{
    private readonly Stopwatch _clock;
    private readonly IPdfPanelRasterTargetFactory _targetFactory;
    private readonly Dictionary<int, PdfPanelThumbnailRequest> _requests = [];

    /// <summary>
    /// Initializes the placeholders, drawn on targets of <paramref name="targetFactory"/>, with the clock their log is
    /// timed by.
    /// </summary>
    public PanelPlaceholders(Stopwatch clock, IPdfPanelRasterTargetFactory targetFactory)
    {
        _clock = clock;
        _targetFactory = targetFactory;
    }

    /// <summary>
    /// Requests the thumbnails of the visible pages of <paramref name="context"/> that are not requested whole and
    /// disposes the requests of the pages that left.
    /// </summary>
    public void Update(PdfPanelContext context)
    {
        HashSet<int> visiblePageNumbers = [];

        if (context.Frame != null)
        {
            foreach (PdfPanelFramePage framePage in context.Frame.Pages)
            {
                int visiblePageNumber = framePage.Page.PageNumber;
                visiblePageNumbers.Add(visiblePageNumber);

                if (!framePage.IsRequestedWhole && !_requests.ContainsKey(visiblePageNumber))
                {
                    PdfPanelThumbnailRequest request = context.Thumbnails.Request(visiblePageNumber, _targetFactory);
                    request.Ready += OnReady;
                    _requests.Add(visiblePageNumber, request);
                }
            }
        }

        foreach (int pageNumber in _requests.Keys.ToList())
        {
            if (!visiblePageNumbers.Contains(pageNumber))
            {
                PdfPanelThumbnailRequest request = _requests[pageNumber];
                _requests.Remove(pageNumber);
                request.Ready -= OnReady;
                request.Dispose();
            }
        }
    }

    /// <summary>
    /// Disposes every request, as a host closing the document does.
    /// </summary>
    public void Clear()
    {
        foreach (PdfPanelThumbnailRequest request in _requests.Values)
        {
            request.Ready -= OnReady;
            request.Dispose();
        }

        _requests.Clear();
    }

    private void OnReady(object? sender, EventArgs args)
    {
        if (sender is PdfPanelThumbnailRequest request)
        {
            Console.WriteLine($"{_clock.Elapsed.TotalMilliseconds,10:F1} ms  thumbnail page {request.PageNumber}");
        }
    }
}

using Microsoft.Extensions.Logging;
using PdfPixel.PdfPanel;
using System.Diagnostics;

namespace PdfPixel.PanelDiagnostics.Utilities;

/// <summary>
/// A document open in a panel, as a host holds it: the document, its panel document, the panel context and the
/// placeholder thumbnails when they are requested; disposing it closes the document.
/// </summary>
internal sealed class PanelOpenDocument : IDisposable
{
    private readonly IPdfDocument _document;
    private readonly object _documentLocker;
    private readonly PdfPanelDocument _panelDocument;
    private readonly PanelPlaceholders? _placeholders;

    /// <summary>
    /// Reads the PDF at <paramref name="path"/> with <paramref name="reader"/> and opens it in a new panel context whose
    /// notifications are posted to <paramref name="synchronizationContext"/>; <paramref name="documentLocker"/>
    /// synchronizes access to the document and the reader's memory pool. With <paramref name="placeholders"/>, the
    /// thumbnails of the visible pages are requested after every render, saved as PNG files into
    /// <paramref name="thumbnailDirectory"/> when it is given.
    /// </summary>
    public PanelOpenDocument(
        string path,
        PdfDocumentReader reader,
        object documentLocker,
        ILoggerFactory loggerFactory,
        Stopwatch clock,
        SynchronizationContext synchronizationContext,
        bool placeholders,
        DirectoryInfo? thumbnailDirectory)
    {
        _documentLocker = documentLocker;
        MemoryStream stream = new(File.ReadAllBytes(path));

        lock (_documentLocker)
        {
            _document = reader.Read(stream);
        }

        _panelDocument = PdfPanelDocument.FromDocument(_document, _documentLocker, loggerFactory, synchronizationContext);

        PanelTileLog tileLog = new(clock);
        Context = new PdfPanelContext(_panelDocument, tileLog);
        Context.Tiles.TilesChanged += tileLog.OnTilesChanged;

        // TODO: temporary tile size override for the retained-memory investigation, remove when done.
        string? tileSize = Environment.GetEnvironmentVariable("PDFPIXEL_TILE_SIZE");

        if (tileSize != null)
        {
            Context.Renderer.TileSize = int.Parse(tileSize, System.Globalization.CultureInfo.InvariantCulture);
        }

        if (placeholders)
        {
            _placeholders = new PanelPlaceholders(clock, new PanelThumbnailTargetFactory(thumbnailDirectory?.FullName));
        }
    }

    /// <summary>
    /// The panel context the document is open in.
    /// </summary>
    public PdfPanelContext Context { get; }

    /// <summary>
    /// Synchronizes and renders the panel, then updates the placeholder thumbnails.
    /// </summary>
    public void Render()
    {
        Context.Synchronize();
        Context.Render();
        _placeholders?.Update(Context);
    }

    /// <inheritdoc />
    public void Dispose()
    {
        _placeholders?.Clear();
        Context.Dispose();
        _panelDocument.Dispose();

        lock (_documentLocker)
        {
            _document.Dispose();
        }
    }
}

using System;
using System.Threading;
using System.Threading.Tasks;

namespace PdfPixel.PdfPanel.Scheduling;

/// <summary>
/// Work item that waits for an idle delay, then trims the document's memory pool under the document lock.
/// </summary>
internal sealed class PdfMemoryPoolTrimWorkItem : IWorkItem
{
    private readonly PdfPanelDocument _panelDocument;
    private readonly TimeSpan _idleDelay;
    private readonly CancellationToken _cancellationToken;

    /// <summary>
    /// Initializes the work item that trims the memory pool of <paramref name="panelDocument"/> after
    /// <paramref name="idleDelay"/>, unless <paramref name="cancellationToken"/> is cancelled first.
    /// </summary>
    public PdfMemoryPoolTrimWorkItem(PdfPanelDocument panelDocument, ref readonly TimeSpan idleDelay, ref readonly CancellationToken cancellationToken)
    {
        _panelDocument = panelDocument ?? throw new ArgumentNullException(nameof(panelDocument));
        _idleDelay = idleDelay;
        _cancellationToken = cancellationToken;
    }

    /// <inheritdoc />
    public bool IsSkippable => _cancellationToken.IsCancellationRequested;

    /// <inheritdoc />
    public async ValueTask ProcessAsync()
    {
        await Task.Delay(_idleDelay, _cancellationToken).ConfigureAwait(false);

        lock (_panelDocument.DocumentLocker)
        {
            _panelDocument.Document.MemoryPool.Trim();
        }
    }
}

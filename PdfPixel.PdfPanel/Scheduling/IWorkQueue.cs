using System;

namespace PdfPixel.PdfPanel.Scheduling;

/// <summary>
/// Queues <see cref="IWorkItem"/> instances for processing.
/// Implementations decide when, and on which thread, each item runs.
/// </summary>
public interface IWorkQueue : IDisposable
{
    /// <summary>
    /// Gets whether items run on threads other than the one that enqueues them.
    /// </summary>
    bool IsConcurrent { get; }

    /// <summary>
    /// Adds <paramref name="item"/> to the processing queue.
    /// </summary>
    void Enqueue(IWorkItem item);
}

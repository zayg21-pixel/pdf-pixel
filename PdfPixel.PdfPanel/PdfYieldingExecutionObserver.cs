using System;
using System.Threading.Tasks;

namespace PdfPixel.PdfPanel;

/// <summary>
/// <see cref="PdfCancellationSourceExecutionObserver"/> that yields the thread on its first yield request, then once the yield interval
/// has passed since the last yield.
/// </summary>
public sealed class PdfYieldingExecutionObserver : PdfCancellationSourceExecutionObserver
{
    private readonly int _yieldIntervalMilliseconds;
    private int? _lastYieldTicks;

    /// <summary>
    /// Initializes the observer with the minimum time between two yields.
    /// </summary>
#pragma warning disable RCS1231 // Make parameter ref read-only
    public PdfYieldingExecutionObserver(TimeSpan yieldInterval) => _yieldIntervalMilliseconds = (int)Math.Min(Math.Ceiling(yieldInterval.TotalMilliseconds), int.MaxValue);
#pragma warning restore RCS1231 // Make parameter ref read-only

    /// <inheritdoc/>
    public override ValueTask YieldAsync()
    {
        if (_lastYieldTicks != null && Environment.TickCount - _lastYieldTicks.Value < _yieldIntervalMilliseconds)
        {
            return default;
        }

        return YieldThreadAsync();
    }

    private async ValueTask YieldThreadAsync()
    {
        await Task.Yield();
        _lastYieldTicks = Environment.TickCount;
    }
}

using System;

namespace PdfPixel.Memory;

/// <summary>
/// Calls <see cref="PdfMemoryPool.TrimAfterFullCollection"/> after every full garbage collection while the pool is alive
/// and not disposed.
/// </summary>
internal sealed class PdfMemoryPoolCollectionCallback
{
    private readonly WeakReference<PdfMemoryPool> _pool;

    private PdfMemoryPoolCollectionCallback(PdfMemoryPool pool) => _pool = new WeakReference<PdfMemoryPool>(pool);

    /// <summary>
    /// Starts the callbacks for <paramref name="pool"/>.
    /// </summary>
    public static void Register(PdfMemoryPool pool) => _ = new PdfMemoryPoolCollectionCallback(pool);

    ~PdfMemoryPoolCollectionCallback()
    {
        if (!_pool.TryGetTarget(out PdfMemoryPool? pool))
        {
            return;
        }

        if (GC.GetGeneration(this) < GC.MaxGeneration || pool.TrimAfterFullCollection())
        {
            GC.ReRegisterForFinalize(this);
        }
    }
}

using System;
using System.Collections.Generic;

namespace PdfPixel.PdfPanel.Caching;

/// <summary>
/// Resources kept for reuse by a key, such as their size: of the resources returned, the pool keeps at most
/// <see cref="SpareCount"/> free, and leaves the others to their owner's garbage collection. Safe to use from several
/// threads.
/// </summary>
/// <typeparam name="TKey">What a resource can be reused for, such as its size.</typeparam>
/// <typeparam name="TResource">The resources kept.</typeparam>
public sealed class PdfPanelResourcePool<TKey, TResource>
    where TKey : notnull
    where TResource : class
{
    /// <summary>
    /// Default of <see cref="SpareCount"/>: one row of 512-pixel tiles across a panel up to 2048 pixels wide.
    /// </summary>
    public const int DefaultSpareCount = 5;

    private readonly object _locker = new();
    private readonly Dictionary<TKey, Stack<TResource>> _freeResources = [];
    private int _freeCount;

    /// <summary>
    /// Initializes an empty pool.
    /// </summary>
    /// <param name="spareCount">Most free resources the pool keeps.</param>
    public PdfPanelResourcePool(int spareCount = DefaultSpareCount)
    {
        if (spareCount < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(spareCount));
        }

        SpareCount = spareCount;
    }

    /// <summary>
    /// Gets the most free resources the pool keeps.
    /// </summary>
    public int SpareCount { get; }

    /// <summary>
    /// Returns a free resource of <paramref name="key"/>, or <see langword="null"/> when the pool keeps none, in which
    /// case the caller creates the resource. Either way the resource is to be returned with <see cref="Release"/>.
    /// </summary>
    public TResource? Rent(TKey key)
    {
        lock (_locker)
        {
            if (_freeResources.TryGetValue(key, out Stack<TResource>? free) && free.Count > 0)
            {
                _freeCount--;

                return free.Pop();
            }

            return null;
        }
    }

    /// <summary>
    /// Takes back <paramref name="resource"/> of <paramref name="key"/>, rented with <see cref="Rent"/>, keeping it while
    /// the pool keeps fewer than <see cref="SpareCount"/> free resources.
    /// </summary>
    public void Release(TKey key, TResource resource)
    {
        if (resource == null)
        {
            throw new ArgumentNullException(nameof(resource));
        }

        lock (_locker)
        {
            if (_freeCount < SpareCount)
            {
                if (!_freeResources.TryGetValue(key, out Stack<TResource>? free))
                {
                    free = new Stack<TResource>();
                    _freeResources.Add(key, free);
                }

                free.Push(resource);
                _freeCount++;
            }
        }
    }
}

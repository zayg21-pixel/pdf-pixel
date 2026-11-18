using System;
using System.Collections.Generic;

namespace PdfPixel.PdfPanel.Caching;

/// <summary>
/// Resources kept for reuse by a key, such as their size. Every <see cref="WindowRentCount"/> rents the pool keeps only
/// as many resources as were rented at once during them, plus <see cref="SpareCount"/>; until the first such window
/// ends it keeps every resource returned. A resource the pool does not keep is left to its owner's garbage collection.
/// Safe to use from several threads.
/// </summary>
/// <typeparam name="TKey">What a resource can be reused for, such as its size.</typeparam>
/// <typeparam name="TResource">The resources kept.</typeparam>
public sealed class PdfPanelResourcePool<TKey, TResource>
    where TKey : notnull
    where TResource : class
{
    /// <summary>
    /// Default of <see cref="WindowRentCount"/>.
    /// </summary>
    public const int DefaultWindowRentCount = 64;

    /// <summary>
    /// Default of <see cref="SpareCount"/>.
    /// </summary>
    public const int DefaultSpareCount = 4;

    private readonly object _locker = new();
    private readonly Dictionary<TKey, Stack<TResource>> _freeResources = [];
    private int _freeCount;
    private int _rentedCount;
    private int _windowRentCount;
    private int _windowPeakCount;
    private int? _keptCount;

    /// <summary>
    /// Initializes an empty pool.
    /// </summary>
    /// <param name="windowRentCount">
    /// Number of rents after which the resources the pool keeps are brought to the most rented at once during them.
    /// </param>
    /// <param name="spareCount">Number of resources kept beyond the most rented at once during the last window.</param>
    public PdfPanelResourcePool(int windowRentCount = DefaultWindowRentCount, int spareCount = DefaultSpareCount)
    {
        if (windowRentCount <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(windowRentCount));
        }

        if (spareCount < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(spareCount));
        }

        WindowRentCount = windowRentCount;
        SpareCount = spareCount;
    }

    /// <summary>
    /// Gets the number of rents after which the resources the pool keeps are brought to the most rented at once during
    /// them.
    /// </summary>
    public int WindowRentCount { get; }

    /// <summary>
    /// Gets the number of resources kept beyond the most rented at once during the last window.
    /// </summary>
    public int SpareCount { get; }

    /// <summary>
    /// Counts a rent and returns a free resource of <paramref name="key"/>, or <see langword="null"/> when the pool
    /// keeps none, in which case the caller creates the resource. Either way the resource is to be returned with
    /// <see cref="Release"/>.
    /// </summary>
    public TResource? Rent(TKey key)
    {
        lock (_locker)
        {
            TResource? resource = null;

            if (_freeResources.TryGetValue(key, out Stack<TResource>? free) && free.Count > 0)
            {
                resource = free.Pop();
                _freeCount--;
            }

            _rentedCount++;
            _windowPeakCount = Math.Max(_windowPeakCount, _rentedCount);
            _windowRentCount++;

            if (_windowRentCount == WindowRentCount)
            {
                EndWindow();
            }

            return resource;
        }
    }

    /// <summary>
    /// Takes back <paramref name="resource"/> of <paramref name="key"/>, rented with <see cref="Rent"/>, keeping it while
    /// the rented and free resources together stay within the count the last window kept.
    /// </summary>
    public void Release(TKey key, TResource resource)
    {
        if (resource == null)
        {
            throw new ArgumentNullException(nameof(resource));
        }

        lock (_locker)
        {
            _rentedCount--;

            if (_keptCount == null || _rentedCount + _freeCount < _keptCount.Value)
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

    /// <summary>
    /// Keeps from now on the most resources rented at once during the window that ended plus
    /// <see cref="SpareCount"/>, dropping the free resources beyond it, and starts the next window at the resources
    /// rented now.
    /// </summary>
    private void EndWindow()
    {
        int keptCount = _windowPeakCount + SpareCount;
        _keptCount = keptCount;
        _windowRentCount = 0;
        _windowPeakCount = _rentedCount;

        foreach (Stack<TResource> free in _freeResources.Values)
        {
            while (free.Count > 0 && _rentedCount + _freeCount > keptCount)
            {
                free.Pop();
                _freeCount--;
            }
        }
    }
}

using System;
using System.Collections.Generic;
using System.Threading;

namespace PdfPixel.Memory;

/// <summary>
/// Trimming of the pool: from a rent on, a step every trim delay. A step taken when no block was rented since the last
/// one drops arrays no block is rented from, the largest first, down to the most bytes rented at once since the last
/// step, the trim step ratio of the last step's capacity or the minimum trim capacity, whichever is largest. Steps stop
/// once the pool holds no more than its rented bytes or the minimum trim capacity, or every array left is in use.
/// </summary>
public sealed partial class PdfMemoryPool
{
    /// <summary>
    /// Default of the bytes a trim step keeps at least, 32 megabytes.
    /// </summary>
    public const long DefaultMinimumTrimCapacity = 32 * 1024 * 1024;

    /// <summary>
    /// Default of the share of the last trim step's capacity the next step keeps at least, one half.
    /// </summary>
    public const float DefaultTrimStepRatio = 0.5f;

    /// <summary>
    /// Default of the time between trim steps, 200 milliseconds.
    /// </summary>
    public static readonly TimeSpan DefaultTrimDelay = TimeSpan.FromMilliseconds(200);

    private readonly long _minimumTrimCapacity;
    private readonly float _trimStepRatio;
    private readonly TimeSpan _trimDelay;
    private readonly Timer _trimTimer;
    private long _peakRentedBytes;
    private bool _rentedSinceTrimStep;
    private bool _isTrimScheduled;
    private long? _lastTrimCapacity;

    /// <summary>
    /// Drops arrays no block is rented from, the largest first, until the pool holds at most
    /// <paramref name="capacity"/> bytes or no such array is left; rented blocks are kept.
    /// </summary>
    /// <param name="capacity">The most bytes the pool keeps.</param>
    public void Trim(long capacity)
    {
        if (capacity < 0)
        {
            throw new ArgumentOutOfRangeException(nameof(capacity));
        }

        lock (_locker)
        {
            DropUnusedArrays(capacity);
            _lastTrimCapacity = null;
            _peakRentedBytes = _rentedBytes;
        }
    }

    /// <summary>
    /// Records a rent for the next trim step and schedules one when none is.
    /// </summary>
    private void RecordRent()
    {
        _peakRentedBytes = Math.Max(_peakRentedBytes, _rentedBytes);
        _rentedSinceTrimStep = true;

        if (!_isTrimScheduled)
        {
            _isTrimScheduled = true;
            _trimTimer.Change(_trimDelay, Timeout.InfiniteTimeSpan);
        }
    }

    /// <summary>
    /// Takes a trim step, unless a block was rented since the last one, and schedules the next while one may drop more.
    /// </summary>
    private void OnTrimDue(object? state)
    {
        lock (_locker)
        {
            if (_isDisposed)
            {
                return;
            }

            if (_rentedSinceTrimStep)
            {
                _rentedSinceTrimStep = false;
                _trimTimer.Change(_trimDelay, Timeout.InfiniteTimeSpan);

                return;
            }

            long lastCapacity = _heldBytes;

            if (_lastTrimCapacity != null)
            {
                lastCapacity = _lastTrimCapacity.Value;
            }

            long capacity = Math.Max(_peakRentedBytes, Math.Max((long)(lastCapacity * _trimStepRatio), _minimumTrimCapacity));
            DropUnusedArrays(capacity);
            _lastTrimCapacity = capacity;
            _peakRentedBytes = _rentedBytes;

            if (HasUnusedArray() && _heldBytes > Math.Max(_rentedBytes, _minimumTrimCapacity))
            {
                _trimTimer.Change(_trimDelay, Timeout.InfiniteTimeSpan);
            }
            else
            {
                _isTrimScheduled = false;
            }
        }
    }

    /// <summary>
    /// Drops arrays no block is rented from, the largest first, until the pool holds at most
    /// <paramref name="capacity"/> bytes or no such array is left.
    /// </summary>
    private void DropUnusedArrays(long capacity)
    {
        if (_heldBytes <= capacity)
        {
            return;
        }

        List<PdfMemoryArray> unusedArrays = [];

        foreach (PdfMemoryArray array in _arrays)
        {
            if (array.IsUnused)
            {
                unusedArrays.Add(array);
            }
        }

        unusedArrays.Sort(CompareByLengthDescending);

        foreach (PdfMemoryArray array in unusedArrays)
        {
            if (_heldBytes <= capacity)
            {
                break;
            }

            ForgetFreeSegments(array);
            _arrays.Remove(array);
            _heldBytes -= array.Bytes.Length;
        }
    }

    private bool HasUnusedArray()
    {
        foreach (PdfMemoryArray array in _arrays)
        {
            if (array.IsUnused)
            {
                return true;
            }
        }

        return false;
    }

    private static int CompareByLengthDescending(PdfMemoryArray first, PdfMemoryArray second) => second.Bytes.Length.CompareTo(first.Bytes.Length);
}

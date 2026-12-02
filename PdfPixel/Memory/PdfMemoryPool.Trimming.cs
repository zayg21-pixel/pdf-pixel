using System;
using System.Collections.Generic;
using System.Threading;

namespace PdfPixel.Memory;

/// <summary>
/// Trimming of the pool: a trim step drops arrays no block is rented from, the largest first, down to the most bytes
/// rented at once since the last step, the trim step ratio of the last step's capacity or the minimum trim capacity,
/// whichever is largest.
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
    /// Default of the period of the trim checks, 500 milliseconds: a check takes a trim step when no block was rented or
    /// returned since the previous check.
    /// </summary>
    public static readonly TimeSpan DefaultTrimDelay = TimeSpan.FromMilliseconds(500);

    private readonly long _minimumTrimCapacity;
    private readonly float _trimStepRatio;
    private readonly Timer _trimTimer;
    private int _usedSinceCheck;
    private long _peakRentedBytes;
    private long? _lastTrimCapacity;
    private long _droppedBytes;
    private int _trimSteps;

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
    /// Clears the used flag; takes a trim step when no block was rented or returned since the previous check.
    /// </summary>
    private void CheckTrim(object? state)
    {
        if (Interlocked.Exchange(ref _usedSinceCheck, 0) != 0)
        {
            return;
        }

        lock (_locker)
        {
            if (!_isDisposed)
            {
                TakeTrimStep();
            }
        }
    }

    private void TakeTrimStep()
    {
        long lastCapacity = _heldBytes;

        if (_lastTrimCapacity != null)
        {
            lastCapacity = _lastTrimCapacity.Value;
        }

        long capacity = Math.Max(_peakRentedBytes, Math.Max((long)(lastCapacity * _trimStepRatio), _minimumTrimCapacity));
        DropUnusedArrays(capacity);
        _lastTrimCapacity = capacity;
        _peakRentedBytes = _rentedBytes;
        _trimSteps++;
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
            _droppedBytes += array.Bytes.Length;
        }
    }

    private static int CompareByLengthDescending(PdfMemoryArray first, PdfMemoryArray second) => second.Bytes.Length.CompareTo(first.Bytes.Length);
}

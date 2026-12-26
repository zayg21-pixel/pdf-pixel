using System;
using System.Collections.Generic;

namespace PdfPixel.Memory;

/// <summary>
/// Trimming of the pool: a trim drops arrays no block is rented from, the largest first, down to a capacity. The pool
/// trims only when its owner calls <see cref="Trim()"/>.
/// </summary>
public sealed partial class PdfMemoryPool
{
    /// <summary>
    /// Default of the initial capacity, 32 megabytes.
    /// </summary>
    public const long DefaultInitialCapacity = 32 * 1024 * 1024;

    private long _peakRentedBytes;
    private long _droppedBytes;
    private int _trimCount;

    /// <summary>
    /// Gets the most bytes <see cref="Trim()"/> keeps.
    /// </summary>
    public long InitialCapacity { get; }

    /// <summary>
    /// Drops arrays no block is rented from, the largest first, until the pool holds at most its initial capacity or no
    /// such array is left; rented blocks are kept.
    /// </summary>
    public void Trim() => Trim(InitialCapacity);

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

        var lockTaken = false;

        try
        {
            EnterLock(ref lockTaken);
            DropUnusedArrays(capacity);
            _peakRentedBytes = _rentedBytes;
            _trimCount++;
        }
        finally
        {
            ExitLock(lockTaken);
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
            _droppedBytes += array.Bytes.Length;
        }
    }

    private static int CompareByLengthDescending(PdfMemoryArray first, PdfMemoryArray second) => second.Bytes.Length.CompareTo(first.Bytes.Length);
}

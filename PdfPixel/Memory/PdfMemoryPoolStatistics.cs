using System;

namespace PdfPixel.Memory;

/// <summary>
/// What a <see cref="PdfMemoryPool"/> held and had rented at one moment, and what it allocated and trimmed since it was
/// created.
/// </summary>
public sealed class PdfMemoryPoolStatistics
{
    private readonly long[] _categorySizes;

    internal PdfMemoryPoolStatistics(
        long heldBytes,
        long rentedBytes,
        long peakRentedBytes,
        int arrayCount,
        long allocatedBytes,
        long droppedBytes,
        int trimSteps,
        long[] categorySizes)
    {
        HeldBytes = heldBytes;
        RentedBytes = rentedBytes;
        PeakRentedBytes = peakRentedBytes;
        ArrayCount = arrayCount;
        AllocatedBytes = allocatedBytes;
        DroppedBytes = droppedBytes;
        TrimSteps = trimSteps;
        _categorySizes = categorySizes;
    }

    /// <summary>
    /// Gets the bytes of the arrays the pool holds.
    /// </summary>
    public long HeldBytes { get; }

    /// <summary>
    /// Gets the bytes of the blocks rented.
    /// </summary>
    public long RentedBytes { get; }

    /// <summary>
    /// Gets the most bytes rented at once since the last trim step.
    /// </summary>
    public long PeakRentedBytes { get; }

    /// <summary>
    /// Gets the number of arrays the pool holds.
    /// </summary>
    public int ArrayCount { get; }

    /// <summary>
    /// Gets the bytes of every array the pool allocated since it was created.
    /// </summary>
    public long AllocatedBytes { get; }

    /// <summary>
    /// Gets the bytes of every array trimming dropped since the pool was created.
    /// </summary>
    public long DroppedBytes { get; }

    /// <summary>
    /// Gets the number of trim steps the pool took since it was created.
    /// </summary>
    public int TrimSteps { get; }

    /// <summary>
    /// Gets the bytes rented by each category, indexed by category.
    /// </summary>
    public ReadOnlySpan<long> CategorySizes => _categorySizes;
}

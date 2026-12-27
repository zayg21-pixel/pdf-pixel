using System;

namespace PdfPixel.Png;

/// <summary>
/// <see cref="IPngMemoryAllocator"/> that gives a new array for each rent, left to the garbage collector.
/// </summary>
public sealed class PngArrayAllocator : IPngMemoryAllocator
{
    private PngArrayAllocator()
    {
    }

    /// <summary>
    /// Gets the allocator.
    /// </summary>
    public static PngArrayAllocator Instance { get; } = new();

    /// <inheritdoc />
    public IPngMemory Rent(int length) => new ArrayMemory(new byte[length]);

    private sealed class ArrayMemory : IPngMemory
    {
        public ArrayMemory(byte[] array) => Segment = new ArraySegment<byte>(array);

        /// <inheritdoc />
        public ArraySegment<byte> Segment { get; }

        /// <inheritdoc />
        public int Length => Segment.Count;

        /// <inheritdoc />
        public Span<byte> Span => Segment.AsSpan();

        public void Dispose()
        {
        }
    }
}

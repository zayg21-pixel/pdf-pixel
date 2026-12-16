using System;

namespace PdfPixel.Jbig2;

/// <summary>
/// <see cref="IJbig2MemoryAllocator"/> that gives a new array for each rent, left to the garbage collector.
/// </summary>
public sealed class Jbig2ArrayAllocator : IJbig2MemoryAllocator
{
    private Jbig2ArrayAllocator()
    {
    }

    /// <summary>
    /// Gets the allocator.
    /// </summary>
    public static Jbig2ArrayAllocator Instance { get; } = new();

    /// <inheritdoc />
    public IJbig2Memory Rent(int length) => new ArrayMemory(new byte[length]);

    private sealed class ArrayMemory : IJbig2Memory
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

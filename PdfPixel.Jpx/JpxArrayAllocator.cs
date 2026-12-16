using System;

namespace PdfPixel.Jpx;

/// <summary>
/// <see cref="IJpxMemoryAllocator"/> that gives a new array for each rent, left to the garbage collector.
/// </summary>
public sealed class JpxArrayAllocator : IJpxMemoryAllocator
{
    private JpxArrayAllocator()
    {
    }

    /// <summary>
    /// Gets the allocator.
    /// </summary>
    public static JpxArrayAllocator Instance { get; } = new();

    /// <inheritdoc />
    public IJpxMemory Rent(int length) => new ArrayMemory(new byte[length]);

    private sealed class ArrayMemory : IJpxMemory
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

using System;

namespace PdfPixel.Jpx;

/// <summary>
/// Memory rented from an <see cref="IJpxMemoryAllocator"/>, given back when disposed.
/// </summary>
public interface IJpxMemory : IDisposable
{
    /// <summary>
    /// Gets the rented bytes in the array they are part of.
    /// </summary>
    ArraySegment<byte> Segment { get; }

    /// <summary>
    /// Gets the number of rented bytes.
    /// </summary>
    int Length { get; }

    /// <summary>
    /// Gets the rented bytes as a span.
    /// </summary>
    Span<byte> Span { get; }
}

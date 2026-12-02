using System;

namespace PdfPixel.Jpx;

/// <summary>
/// Memory rented from an <see cref="IJpxMemoryAllocator"/>, given back when disposed.
/// </summary>
public interface IJpxMemory : IDisposable
{
    /// <summary>
    /// Gets the rented bytes.
    /// </summary>
    Memory<byte> Memory { get; }
}

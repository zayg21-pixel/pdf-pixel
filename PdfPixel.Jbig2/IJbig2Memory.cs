using System;

namespace PdfPixel.Jbig2;

/// <summary>
/// Memory rented from an <see cref="IJbig2MemoryAllocator"/>, given back when disposed.
/// </summary>
public interface IJbig2Memory : IDisposable
{
    /// <summary>
    /// Gets the rented bytes.
    /// </summary>
    Memory<byte> Memory { get; }
}

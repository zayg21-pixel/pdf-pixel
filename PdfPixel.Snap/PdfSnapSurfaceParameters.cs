using PdfPixel.Color.ColorSpace;
using PdfPixel.Memory;
using System;

namespace PdfPixel.Snap;

/// <summary>
/// What a <see cref="PdfSnapSurface"/> is created with and keeps for its lifetime, chosen by its owner.
/// </summary>
public sealed class PdfSnapSurfaceParameters
{
    /// <summary>
    /// Initializes parameters for surfaces whose root composites in <paramref name="rootColorSpace"/>, drawing their
    /// layers in <paramref name="memoryPool"/> and reusing what <paramref name="cache"/> holds.
    /// </summary>
    /// <param name="rootColorSpace">The color space the root layer composites in.</param>
    /// <param name="memoryPool">The memory layers are drawn in.</param>
    /// <param name="cache">What the surfaces reuse across draws.</param>
    public PdfSnapSurfaceParameters(PdfColorSpaceConverter rootColorSpace, PdfMemoryPool memoryPool, PdfSnapCache cache)
    {
        RootColorSpace = rootColorSpace ?? throw new ArgumentNullException(nameof(rootColorSpace));
        MemoryPool = memoryPool ?? throw new ArgumentNullException(nameof(memoryPool));
        Cache = cache ?? throw new ArgumentNullException(nameof(cache));
    }

    /// <summary>
    /// Gets the color space the root layer composites in.
    /// </summary>
    public PdfColorSpaceConverter RootColorSpace { get; }

    /// <summary>
    /// Gets the memory layers are drawn in.
    /// </summary>
    public PdfMemoryPool MemoryPool { get; }

    /// <summary>
    /// Gets what the surfaces reuse across draws.
    /// </summary>
    public PdfSnapCache Cache { get; }
}

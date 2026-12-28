using Microsoft.Extensions.Logging;
using PdfPixel.Fonts.Substitution;
using PdfPixel.Imaging;
using PdfPixel.Memory;
using PdfPixel.Streams;
using System;

namespace PdfPixel.Canvas;

/// <summary>
/// What everything drawn on a <see cref="PdfCanvas"/> shares. What uses the same resources is drawn on one thread at a time.
/// </summary>
public sealed class PdfCanvasResources : IDisposable
{
    /// <summary>
    /// Initializes resources with an empty image cache.
    /// </summary>
    /// <param name="loggerFactory">The logger factory of the decoders and fonts.</param>
    /// <param name="fontSubstitutor">The source of the fonts, disposed after the resources.</param>
    /// <param name="memoryPool">The pool decoded data is rented from, disposed after the resources.</param>
    public PdfCanvasResources(ILoggerFactory loggerFactory, IFontSubstitutor fontSubstitutor, PdfMemoryPool memoryPool)
    {
        LoggerFactory = loggerFactory ?? throw new ArgumentNullException(nameof(loggerFactory));
        MemoryPool = memoryPool ?? throw new ArgumentNullException(nameof(memoryPool));
        StreamDecoder = new PdfStreamDecoder(loggerFactory, memoryPool);
        FontProvider = new FontProvider(fontSubstitutor, loggerFactory);
    }

    internal ILoggerFactory LoggerFactory { get; }

    internal PdfMemoryPool MemoryPool { get; }

    internal PdfStreamDecoder StreamDecoder { get; }

    internal PdfImageCache ImageCache { get; } = new();

    internal FontProvider FontProvider { get; }

    /// <summary>
    /// Returns the decoded image data to the memory pool and releases the fonts.
    /// </summary>
    public void Dispose()
    {
        ImageCache.Clear();
        FontProvider.Dispose();
    }
}

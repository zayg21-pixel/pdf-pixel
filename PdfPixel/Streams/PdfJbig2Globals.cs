using PdfPixel.Jbig2;
using PdfPixel.Memory;
using System;

namespace PdfPixel.Streams;

/// <summary>
/// JBIG2 segments shared by the images whose decode parameters hold the same instance. They are decoded once, when the
/// first of the images is.
/// </summary>
public sealed class PdfJbig2Globals
{
    private Jbig2SegmentCache? _segments;

    /// <summary>
    /// Initializes the globals.
    /// </summary>
    /// <param name="stream">The stream holding the segments.</param>
    /// <exception cref="ArgumentNullException"><paramref name="stream"/> is null.</exception>
    public PdfJbig2Globals(PdfObjectStream stream) => Stream = stream ?? throw new ArgumentNullException(nameof(stream));

    /// <summary>
    /// Gets the stream holding the segments.
    /// </summary>
    public PdfObjectStream Stream { get; }

    /// <summary>
    /// Returns the decoded segments, or null when the stream is empty.
    /// </summary>
    internal Jbig2SegmentCache? GetSegments()
    {
        if (_segments != null)
        {
            return _segments;
        }

        using PdfMemoryBlock data = Stream.DecodeAsMemory((int)PdfMemoryCategory.Resources);

        if (data.Length == 0)
        {
            return null;
        }

        _segments = new Jbig2PageDecoder().DecodeGlobalCache(data.Span);

        return _segments;
    }
}

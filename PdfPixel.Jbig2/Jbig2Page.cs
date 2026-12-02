using System.Collections.Generic;
using PdfPixel.Jbig2.Parsing;

namespace PdfPixel.Jbig2;

/// <summary>
/// A JBIG2 page read from its data by <see cref="Jbig2PageDecoder.ReadPage"/>: its size, known before it is decoded
/// into a target bitmap.
/// </summary>
public sealed class Jbig2Page
{
    internal Jbig2Page(List<Jbig2SegmentHeader> segments, int width, int height, byte defaultPixel)
    {
        Segments = segments;
        Width = width;
        Height = height;
        DefaultPixel = defaultPixel;
    }

    /// <summary>
    /// Gets the page width in pixels.
    /// </summary>
    public int Width { get; }

    /// <summary>
    /// Gets the page height in pixels.
    /// </summary>
    public int Height { get; }

    /// <summary>
    /// Gets the bytes per row of the page bitmap.
    /// </summary>
    public int Stride => Jbig2Bitmap.GetStride(Width);

    internal List<Jbig2SegmentHeader> Segments { get; }

    internal byte DefaultPixel { get; }
}

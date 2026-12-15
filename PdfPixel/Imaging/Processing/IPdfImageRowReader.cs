using PdfPixel.Imaging.Processing.Pipeline;
using System;

namespace PdfPixel.Imaging.Processing;

/// <summary>
/// Reads a window of an image source's samples row by row, in increasing row order, packed from bit 0.
/// </summary>
public interface IPdfImageRowReader : IPdfImageRowSource, IDisposable
{
    /// <summary>
    /// Gets the number of bytes of a row read.
    /// </summary>
    int RowLength { get; }
}

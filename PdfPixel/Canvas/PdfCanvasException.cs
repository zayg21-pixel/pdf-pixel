using System;

namespace PdfPixel.Canvas;

/// <summary>
/// Thrown when data given to the canvas types is not valid, such as an image file of another format.
/// </summary>
public class PdfCanvasException : Exception
{
    /// <summary>
    /// Initializes a new instance with the default message.
    /// </summary>
    public PdfCanvasException()
        : base("The data is not valid.")
    {
    }

    /// <inheritdoc/>
    public PdfCanvasException(string message)
        : base(message)
    {
    }

    /// <inheritdoc/>
    public PdfCanvasException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}

using PdfPixel.Geometry;

namespace PdfPixel.Snap.Painting;

/// <summary>
/// The geometry of an element: draws its shape, within the draw limits and the clip, handing each row to a painter
/// of the element's source.
/// </summary>
internal interface ISnapGeometry
{
    /// <summary>
    /// Gets the pixels the shape can reach, within the draw limits.
    /// </summary>
    PdfIntegerRectangle Bounds { get; }

    /// <summary>
    /// Gets the pixels the shape covers wholly, or <see langword="null"/> when its coverage can be partial.
    /// </summary>
    PdfIntegerRectangle? WholePixels { get; }

    /// <summary>
    /// Draws the shape within <paramref name="limits"/>, handing each row to <paramref name="painter"/>.
    /// </summary>
    /// <param name="painter">Painter each row of the shape is handed to.</param>
    /// <param name="limits">Pixels the shape is drawn within, inside the draw limits.</param>
    void Draw<TPainter>(TPainter painter, in PdfIntegerRectangle limits)
        where TPainter : ISnapRowPainter;
}

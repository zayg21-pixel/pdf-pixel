using PdfPixel.Geometry;

namespace PdfPixel.Commands;

/// <summary>
/// The knockout group a text object is composited as under text knockout (ISO 32000-2 9.3.8): its elements knock out
/// the ones painted before them in the same text object.
/// </summary>
public sealed class PdfTextKnockoutGroup
{
    /// <summary>
    /// Initializes the group over <paramref name="bounds"/>.
    /// </summary>
    /// <param name="bounds">
    /// The area the text object paints, in the space it begins in, or <see langword="null"/> when it is not bounded.
    /// </param>
    public PdfTextKnockoutGroup(PdfRectangle? bounds) => Bounds = bounds;

    /// <summary>
    /// Gets the area the text object paints, in the space it begins in, or <see langword="null"/> when it is not bounded.
    /// </summary>
    public PdfRectangle? Bounds { get; }

    /// <inheritdoc />
    public override string ToString()
    {
        if (Bounds == null)
        {
            return "knockout";
        }
        else
        {
            return $"knockout {Bounds.Value}";
        }
    }
}

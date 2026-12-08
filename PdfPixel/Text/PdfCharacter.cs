using PdfPixel.Geometry;

namespace PdfPixel.Text;

/// <summary>
/// Represents a single extracted character with its Unicode text, its bounding box and the angle of its baseline.
/// </summary>
public readonly struct PdfCharacter
{
    /// <summary>
    /// Initializes a <see cref="PdfCharacter"/> with the given Unicode text, bounding box in the character's upright
    /// frame and angle of that frame.
    /// </summary>
    public PdfCharacter(string? text, in PdfRectangle boundingBox, float angle)
    {
        Text = text;
        BoundingBox = boundingBox;
        Angle = angle;
    }

    /// <summary>
    /// The Unicode text of this character, or <see langword="null"/> if it could not be mapped.
    /// </summary>
    public string? Text { get; }

    /// <summary>
    /// Bounding box of the character in its upright frame: the coordinates of the containing space rotated by
    /// <see cref="Angle"/> backwards about their origin, page coordinates once extracted.
    /// </summary>
    public PdfRectangle BoundingBox { get; }

    /// <summary>
    /// Angle in radians of the character's baseline in the containing space, in (-π, π]: rotating
    /// <see cref="BoundingBox"/> by it about the origin places the box on the character. Zero for upright text.
    /// </summary>
    public float Angle { get; }
}

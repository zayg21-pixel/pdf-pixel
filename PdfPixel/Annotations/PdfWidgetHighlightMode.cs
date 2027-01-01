using PdfPixel.Objects;

namespace PdfPixel.Annotations;

/// <summary>
/// Effect a widget annotation is drawn with while it is pressed.
/// </summary>
[PdfEnum]
public enum PdfWidgetHighlightMode
{
    /// <summary>
    /// Invert the colors of what the annotation draws, not of the page beneath it.
    /// </summary>
    [PdfEnumValue("I")]
    [PdfEnumDefaultValue]
    Invert,

    /// <summary>
    /// No highlighting.
    /// </summary>
    [PdfEnumValue("N")]
    None,

    /// <summary>
    /// Invert the border of the annotation.
    /// </summary>
    [PdfEnumValue("O")]
    Outline,

    /// <summary>
    /// Display the down appearance, or the annotation as if it were being pushed below the surface of the page when it
    /// has none.
    /// </summary>
    [PdfEnumValue("P")]
    Push,

    /// <summary>
    /// Same as <see cref="Push"/>.
    /// </summary>
    [PdfEnumValue("T")]
    Toggle
}

using PdfPixel.Color;
using PdfPixel.Text.Layout;

namespace PdfPixel.Text.RichText;

/// <summary>
/// The style of a character in a <see cref="PdfRichText"/>. A property is <see langword="null"/> when the markup does not
/// set it.
/// </summary>
public sealed class PdfRichTextStyle
{
    internal PdfRichTextStyle()
    {
    }

    /// <summary>
    /// Gets the name of the font family.
    /// </summary>
    public string? FontFamily { get; internal set; }

    /// <summary>
    /// Gets the font size in points, before <see cref="Script"/> reduces it.
    /// </summary>
    public float? FontSize { get; internal set; }

    /// <summary>
    /// Gets the font weight from 100 to 900; 400 is normal and 700 is bold.
    /// </summary>
    public int? FontWeight { get; internal set; }

    /// <summary>
    /// Gets whether the font is italic.
    /// </summary>
    public bool? IsItalic { get; internal set; }

    /// <summary>
    /// Gets the color in sRGB, with components from 0 to 1.
    /// </summary>
    public PdfColor? Color { get; internal set; }

    /// <summary>
    /// Gets the lines drawn with the text.
    /// </summary>
    public PdfTextDecoration Decoration { get; internal set; }

    /// <summary>
    /// Gets whether the text is a subscript or a superscript.
    /// </summary>
    public PdfRichTextScript Script { get; internal set; }

    /// <summary>
    /// Gets the distance in points the text is raised by, negative when it is lowered. It adds to the one of
    /// <see cref="Script"/>.
    /// </summary>
    public float Rise { get; internal set; }

    internal PdfRichTextStyle Clone() => (PdfRichTextStyle)MemberwiseClone();
}

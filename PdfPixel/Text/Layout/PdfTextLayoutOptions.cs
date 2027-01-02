namespace PdfPixel.Text.Layout;

/// <summary>
/// How the lines of a <see cref="PdfTextLayout"/> are broken, spaced and aligned.
/// </summary>
public sealed class PdfTextLayoutOptions
{
    /// <summary>
    /// The width the lines are wrapped to and aligned within, or <see langword="null"/> to break lines only at the line
    /// breaks of the text and align them within the widest one.
    /// </summary>
    public float? MaximumWidth { get; set; }

    /// <summary>
    /// The height the font size is fitted to, or <see langword="null"/> when unlimited.
    /// </summary>
    public float? MaximumHeight { get; set; }

    /// <summary>
    /// Whether lines longer than <see cref="MaximumWidth"/> are wrapped. Defaults to <see langword="true"/>.
    /// </summary>
    public bool WrapLines { get; set; } = true;

    /// <summary>
    /// How the font size is fitted to <see cref="MaximumWidth"/> and <see cref="MaximumHeight"/>. Defaults to
    /// <see cref="PdfTextFontSizeFit.None"/>.
    /// </summary>
    public PdfTextFontSizeFit FontSizeFit { get; set; }

    /// <summary>
    /// The smallest font size fitting results in. Defaults to 1.
    /// </summary>
    public float MinimumFontSize { get; set; } = 1f;

    /// <summary>
    /// The width of the cells the characters are centered in, one in each, or <see langword="null"/> to space them by
    /// their own widths.
    /// </summary>
    public float? CellWidth { get; set; }

    /// <summary>
    /// The justification of each line. Defaults to <see cref="PdfTextAlignment.Left"/>.
    /// </summary>
    public PdfTextAlignment Alignment { get; set; }

    /// <summary>
    /// The distance between baselines, or <see langword="null"/> for the line height of the font.
    /// </summary>
    public float? LineHeight { get; set; }

    /// <summary>
    /// The space added after each character.
    /// </summary>
    public float CharacterSpacing { get; set; }

    /// <summary>
    /// The space added after each space character.
    /// </summary>
    public float WordSpacing { get; set; }

    /// <summary>
    /// The horizontal scale of the characters and the space between them. Defaults to 1.
    /// </summary>
    public float HorizontalScaling { get; set; } = 1f;
}

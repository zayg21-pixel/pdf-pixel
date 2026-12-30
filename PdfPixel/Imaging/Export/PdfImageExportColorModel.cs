namespace PdfPixel.Imaging.Export;

/// <summary>
/// What the color channels of exported samples hold together.
/// </summary>
internal enum PdfImageExportColorModel
{
    /// <summary>
    /// No color channel, alpha alone.
    /// </summary>
    None,

    /// <summary>
    /// One amount of light.
    /// </summary>
    Gray,

    /// <summary>
    /// Red, green and blue light.
    /// </summary>
    Rgb,

    /// <summary>
    /// Amounts of cyan, magenta, yellow and black ink.
    /// </summary>
    Cmyk,

    /// <summary>
    /// Amounts of any inks, cyan, magenta, yellow and black not all among them.
    /// </summary>
    Inks
}

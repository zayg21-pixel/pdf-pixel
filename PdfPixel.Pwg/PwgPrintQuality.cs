namespace PdfPixel.Pwg;

/// <summary>
/// The quality a PWG Raster page is printed at.
/// </summary>
public enum PwgPrintQuality
{
    /// <summary>
    /// The default of the printer.
    /// </summary>
    Default = 0,

    /// <summary>
    /// Draft.
    /// </summary>
    Draft = 3,

    /// <summary>
    /// Normal.
    /// </summary>
    Normal = 4,

    /// <summary>
    /// High.
    /// </summary>
    High = 5
}

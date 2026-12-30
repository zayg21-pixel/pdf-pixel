namespace PdfPixel.Pwg;

/// <summary>
/// How a printer expects the bitmaps of the back sides of sheets, as it reports it.
/// </summary>
public enum PwgSheetBack
{
    /// <summary>
    /// Upright.
    /// </summary>
    Normal,

    /// <summary>
    /// Upright when the sheet is turned over its long edge, rotated by 180 degrees over its short edge.
    /// </summary>
    ManualTumble,

    /// <summary>
    /// Rotated by 180 degrees when the sheet is turned over its long edge, upright over its short edge.
    /// </summary>
    Rotated,

    /// <summary>
    /// Mirrored top to bottom when the sheet is turned over its long edge, left to right over its short edge.
    /// </summary>
    Flipped
}

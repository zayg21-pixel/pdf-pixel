namespace PdfPixel.Pwg;

/// <summary>
/// The sides of a sheet pages are printed on.
/// </summary>
public enum PwgSides
{
    /// <summary>
    /// The front only.
    /// </summary>
    OneSided,

    /// <summary>
    /// Both, the sheet turned over its long edge.
    /// </summary>
    TwoSidedLongEdge,

    /// <summary>
    /// Both, the sheet turned over its short edge.
    /// </summary>
    TwoSidedShortEdge
}

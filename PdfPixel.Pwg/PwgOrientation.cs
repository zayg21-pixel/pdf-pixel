namespace PdfPixel.Pwg;

/// <summary>
/// The orientation of a PWG Raster page.
/// </summary>
public enum PwgOrientation
{
    /// <summary>
    /// Not rotated.
    /// </summary>
    Portrait = 0,

    /// <summary>
    /// Rotated by 90 degrees counterclockwise.
    /// </summary>
    Landscape = 1,

    /// <summary>
    /// Rotated by 180 degrees.
    /// </summary>
    ReversePortrait = 2,

    /// <summary>
    /// Rotated by 90 degrees clockwise.
    /// </summary>
    ReverseLandscape = 3
}

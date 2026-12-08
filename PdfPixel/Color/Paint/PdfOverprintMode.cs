namespace PdfPixel.Color.Paint;

/// <summary>
/// The overprint mode (OPM): how a tint of 0.0 in a DeviceCMYK color is treated when overprint is on.
/// </summary>
public enum PdfOverprintMode
{
    /// <summary>
    /// Every component of the color replaces the one painted before, whatever its value (0).
    /// </summary>
    Standard = 0,

    /// <summary>
    /// A component of 0.0 leaves the one painted before unchanged (1).
    /// </summary>
    NonZero = 1
}

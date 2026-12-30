namespace PdfPixel.Annotations;

/// <summary>
/// Position of the caption of a push button relative to its icon (TP entry).
/// </summary>
public enum PdfCaptionPosition
{
    /// <summary>
    /// Caption without the icon.
    /// </summary>
    CaptionOnly = 0,

    /// <summary>
    /// Icon without the caption.
    /// </summary>
    IconOnly = 1,

    /// <summary>
    /// Caption below the icon.
    /// </summary>
    BelowIcon = 2,

    /// <summary>
    /// Caption above the icon.
    /// </summary>
    AboveIcon = 3,

    /// <summary>
    /// Caption to the right of the icon.
    /// </summary>
    RightOfIcon = 4,

    /// <summary>
    /// Caption to the left of the icon.
    /// </summary>
    LeftOfIcon = 5,

    /// <summary>
    /// Caption drawn over the icon.
    /// </summary>
    OverIcon = 6
}

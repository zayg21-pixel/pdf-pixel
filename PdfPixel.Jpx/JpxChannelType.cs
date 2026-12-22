namespace PdfPixel.Jpx;

/// <summary>
/// Channel types of a cdef box; a value read from a file may be none of these.
/// </summary>
public enum JpxChannelType : ushort
{
    /// <summary>
    /// Color channel.
    /// </summary>
    Color = 0,

    /// <summary>
    /// Unassociated (straight) alpha.
    /// </summary>
    Alpha = 1,

    /// <summary>
    /// Pre-multiplied alpha.
    /// </summary>
    PremultipliedAlpha = 2,

    /// <summary>
    /// Channel not associated with any color or alpha.
    /// </summary>
    Unspecified = 65535
}

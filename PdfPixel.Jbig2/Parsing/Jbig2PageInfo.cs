namespace PdfPixel.Jbig2.Parsing;

/// <summary>
/// Page information parsed from a JBIG2 page information segment (type 48).
/// Contains the page dimensions and default pixel value.
/// </summary>
internal sealed class Jbig2PageInfo
{
    /// <summary>
    /// Page width in pixels.
    /// </summary>
    public int Width { get; set; }

    /// <summary>
    /// Page height in pixels. May be 0xFFFFFFFF for unknown (streaming mode).
    /// </summary>
    public int Height { get; set; }

    /// <summary>
    /// Horizontal resolution in pixels/meter (informational only).
    /// </summary>
    public int XResolution { get; set; }

    /// <summary>
    /// Vertical resolution in pixels/meter (informational only).
    /// </summary>
    public int YResolution { get; set; }

    /// <summary>
    /// Page information flags, the default pixel value among them.
    /// </summary>
    public Jbig2PageInformationFlags Flags { get; set; }
}

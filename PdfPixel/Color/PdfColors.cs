namespace PdfPixel.Color;

/// <summary>
/// Predefined colors, each named after the device color space its components are given in.
/// </summary>
public static class PdfColors
{
    /// <summary>
    /// Black in DeviceGray.
    /// </summary>
    public static readonly PdfColor GrayBlack = new([0f]);

    /// <summary>
    /// White in DeviceGray.
    /// </summary>
    public static readonly PdfColor GrayWhite = new([1f]);

    /// <summary>
    /// Black in DeviceRGB.
    /// </summary>
    public static readonly PdfColor RgbBlack = new([0f, 0f, 0f]);

    /// <summary>
    /// White in DeviceRGB.
    /// </summary>
    public static readonly PdfColor RgbWhite = new([1f, 1f, 1f]);
}

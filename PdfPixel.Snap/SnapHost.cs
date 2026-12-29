using PdfPixel.Color.ColorSpace;
using PdfPixel.Color.Paint;
using PdfPixel.Geometry;
using PdfPixel.Snap.Text;
using System;

namespace PdfPixel.Snap;

/// <summary>
/// The content host drawn now (a page, form, tiling pattern cell, Type 3 glyph, annotation appearance or local
/// drawing), shared by the graphics states of its content: what its content draws with and the text object open in it.
/// </summary>
internal sealed class SnapHost
{
    public SnapHost(int saveCount, PdfDeviceColorMapping defaultColorSpaces, PdfDeviceColorMapping deviceColorMapping)
    {
        SaveCount = saveCount;
        DefaultColorSpaces = defaultColorSpaces;
        DeviceColorMapping = deviceColorMapping;
    }

    /// <summary>
    /// Gets the number of saves the content of the host starts at.
    /// </summary>
    public int SaveCount { get; }

    /// <summary>
    /// Gets the default color spaces of the host (ISO 32000-2 8.6.5.6).
    /// </summary>
    public PdfDeviceColorMapping DefaultColorSpaces { get; }

    /// <summary>
    /// Gets the color spaces device colors are interpreted in: the default color spaces of the host, then the
    /// <see cref="SnapGraphicsState.ContentColorMapping"/> it was entered with.
    /// </summary>
    public PdfDeviceColorMapping DeviceColorMapping { get; }

    /// <summary>
    /// Gets or sets the device matrix of the content space of the host, the space its patterns are placed in.
    /// </summary>
    public PdfMatrix PatternBase { get; set; } = PdfMatrix.Identity;

    /// <summary>
    /// Gets or sets the paint whose color replaces the colors of an uncolored pattern cell or a colorless Type 3 glyph.
    /// </summary>
    public PdfPaint? TintPaint { get; set; }

    /// <summary>
    /// Gets or sets the paint of the group whose elements are drawn in its place: its alpha multiplies each element's,
    /// its blend mode replaces Normal.
    /// </summary>
    public PdfPaint? GroupPaint { get; set; }

    /// <summary>
    /// Gets or sets whether the host is the description of a Type 3 glyph or content drawn within one.
    /// </summary>
    public bool IsType3GlyphContent { get; set; }

    /// <summary>
    /// Gets or sets the text object open in the host, <see langword="null"/> outside a text object.
    /// </summary>
    public SnapTextObject? TextObject { get; set; }
}

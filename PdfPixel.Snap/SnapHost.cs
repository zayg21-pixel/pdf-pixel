using PdfPixel.Snap.Text;

namespace PdfPixel.Snap;

/// <summary>
/// The content host drawn now (a page, form, tiling pattern cell, Type 3 glyph, annotation appearance or local
/// drawing), shared by the graphics states of its content: the text object open in it.
/// </summary>
internal sealed class SnapHost
{
    /// <summary>
    /// Gets or sets the text object open in the host, <see langword="null"/> outside a text object.
    /// </summary>
    public SnapTextObject? TextObject { get; set; }
}

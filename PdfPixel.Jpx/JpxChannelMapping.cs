namespace PdfPixel.Jpx;

/// <summary>
/// How a channel of the image is made from a component of the codestream, as declared in the JP2 Component Mapping
/// box (cmap). Per ISO/IEC 15444-1 I.5.3.5.
/// </summary>
public sealed class JpxChannelMapping
{
    internal JpxChannelMapping(int componentIndex, JpxPaletteColumn? paletteColumn)
    {
        ComponentIndex = componentIndex;
        PaletteColumn = paletteColumn;
    }

    /// <summary>
    /// Gets the zero-based index of the codestream component the channel is made from.
    /// </summary>
    public int ComponentIndex { get; }

    /// <summary>
    /// Gets the palette column the component's samples are indices into, or <see langword="null"/> when the samples are
    /// the channel's own.
    /// </summary>
    public JpxPaletteColumn? PaletteColumn { get; }
}

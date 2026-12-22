namespace PdfPixel.Jpx;

/// <summary>
/// Describes the role of a single image component as declared in the JP2 Channel Definition box (cdef).
/// Per ISO/IEC 15444-1 Table I-11.
/// </summary>
public sealed class JpxChannelDefinition
{
    /// <summary>
    /// Gets or sets the zero-based component index this entry describes.
    /// </summary>
    public ushort ComponentIndex { get; internal set; }

    /// <summary>
    /// Gets or sets the channel type.
    /// </summary>
    public JpxChannelType ChannelType { get; internal set; }

    /// <summary>
    /// Gets or sets the association value.
    /// 0 = applies to the whole image, 1..N = specific color channel, 65535 = no association.
    /// </summary>
    public ushort Association { get; internal set; }

    /// <summary>
    /// Gets a value indicating whether this component carries any kind of alpha (type 1 or 2).
    /// </summary>
    public bool IsAlpha => ChannelType == JpxChannelType.Alpha || ChannelType == JpxChannelType.PremultipliedAlpha;
}

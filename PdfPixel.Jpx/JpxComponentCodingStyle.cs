namespace PdfPixel.Jpx;

/// <summary>
/// Represents component-specific coding style parameters from COC marker segment.
/// </summary>
public sealed class JpxComponentCodingStyle
{
    internal JpxComponentCodingStyle(ushort componentIndex, JpxCodingStyle codingStyle)
    {
        ComponentIndex = componentIndex;
        CodingStyle = codingStyle;
    }

    /// <summary>
    /// Gets the component index this coding style applies to.
    /// </summary>
    public ushort ComponentIndex { get; }

    /// <summary>
    /// Gets the coding style parameters for this component.
    /// </summary>
    public JpxCodingStyle CodingStyle { get; }
}

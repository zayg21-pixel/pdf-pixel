namespace PdfPixel.Jpx;

/// <summary>
/// The enumerated parameters (EP) of a CIELab color specification: the range and offset each channel encodes L*, a*
/// and b* with, and the illuminant.
/// </summary>
public sealed class JpxLabParameters
{
    /// <summary>
    /// Gets the range of L* (RL).
    /// </summary>
    public uint RangeL { get; internal set; }

    /// <summary>
    /// Gets the offset of L* (OL).
    /// </summary>
    public uint OffsetL { get; internal set; }

    /// <summary>
    /// Gets the range of a* (RA).
    /// </summary>
    public uint RangeA { get; internal set; }

    /// <summary>
    /// Gets the offset of a* (OA).
    /// </summary>
    public uint OffsetA { get; internal set; }

    /// <summary>
    /// Gets the range of b* (RB).
    /// </summary>
    public uint RangeB { get; internal set; }

    /// <summary>
    /// Gets the offset of b* (OB).
    /// </summary>
    public uint OffsetB { get; internal set; }

    /// <summary>
    /// Gets the illuminant (IL).
    /// </summary>
    public JpxIlluminant Illuminant { get; internal set; }

    /// <summary>
    /// Gets the color temperature in kelvins when <see cref="Illuminant"/> is
    /// <see cref="JpxIlluminant.ColorTemperature"/>, otherwise <see langword="null"/>.
    /// </summary>
    public ushort? ColorTemperature { get; internal set; }
}

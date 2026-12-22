namespace PdfPixel.Jpx;

/// <summary>
/// Represents quantization parameters from QCD marker segment.
/// </summary>
public sealed class JpxQuantization
{
    /// <summary>
    /// Gets or sets the quantization type (bits 0-4 of Sqcd per ITU-T T.800 Table A.28).
    /// </summary>
    public JpxQuantizationType QuantizationType { get; internal set; }

    /// <summary>
    /// Gets or sets the number of guard bits (bits 5-7 of Sqcd per ITU-T T.800 Table A.28).
    /// </summary>
    public int GuardBits { get; internal set; }

    /// <summary>
    /// Gets or sets the quantization step sizes (SPqcd parameters).
    /// For scalar quantization, contains the step sizes for each subband.
    /// </summary>
    public ushort[] StepSizes { get; internal set; } = [];
}

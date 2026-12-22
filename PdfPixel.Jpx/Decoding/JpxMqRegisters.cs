namespace PdfPixel.Jpx.Decoding;

/// <summary>
/// Registers of the MQ decoder (ITU-T T.800 C.3, software convention). A coding pass keeps them in a local variable.
/// </summary>
internal struct JpxMqRegisters
{
    /// <summary>
    /// Complement of the code value (C register) in the upper 16 bits, followed by the bits read ahead.
    /// </summary>
    public ulong Code;

    /// <summary>
    /// Probability interval (A register), in the upper 16 bits.
    /// </summary>
    public ulong Interval;

    /// <summary>
    /// Number of bits read ahead in <see cref="Code"/> (CT counter).
    /// </summary>
    public int BitsLeft;
}

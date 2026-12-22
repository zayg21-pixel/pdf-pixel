namespace PdfPixel.Jbig2.Decoding;

/// <summary>
/// Registers of the arithmetic decoder (ITU-T T.88 Annex E, software convention). A row keeps them in a local variable.
/// </summary>
internal struct Jbig2ArithmeticRegisters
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

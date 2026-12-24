using System.Collections.Generic;

namespace PdfPixel.Jpx;

/// <summary>
/// A column of the JP2 Palette box (pclr): the value a channel takes for each palette index.
/// Per ISO/IEC 15444-1 I.5.3.4.
/// </summary>
public sealed class JpxPaletteColumn
{
    internal JpxPaletteColumn(int precisionBits, bool isSigned, long[] values)
    {
        PrecisionBits = precisionBits;
        IsSigned = isSigned;
        Values = values;
    }

    /// <summary>
    /// Gets the precision of the values in bits (1-38).
    /// </summary>
    public int PrecisionBits { get; }

    /// <summary>
    /// Gets a value indicating whether the values are signed.
    /// </summary>
    public bool IsSigned { get; }

    /// <summary>
    /// Gets the values, by palette index.
    /// </summary>
    public IReadOnlyList<long> Values { get; }
}

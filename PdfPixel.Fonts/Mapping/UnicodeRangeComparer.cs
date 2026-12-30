using System.Collections.Generic;

namespace PdfPixel.Fonts.Mapping;

/// <summary>
/// Comparer for <see cref="PdfUnicodeRangeMap"/> that orders ranges first by length,
/// then by start code value, and finally by end code value. This ordering enables
/// binary search by code value when ranges are kept sorted.
/// </summary>
internal sealed class UnicodeRangeComparer : IComparer<PdfUnicodeRangeMap>
{
    /// <summary>
    /// Singleton instance to avoid allocations.
    /// </summary>
    public static readonly UnicodeRangeComparer Instance = new();

    private UnicodeRangeComparer()
    {
    }

    public int Compare(PdfUnicodeRangeMap x, PdfUnicodeRangeMap y)
    {
        if (x.Length != y.Length)
        {
            return x.Length.CompareTo(y.Length);
        }

        int startComparison = x.Start.CompareTo(y.Start);
        if (startComparison != 0)
        {
            return startComparison;
        }

        return x.End.CompareTo(y.End);
    }
}

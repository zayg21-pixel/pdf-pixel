using PdfPixel.Geometry;

namespace PdfPixel.Fonts;

/// <summary>
/// Reads geometry from the number arrays of font programs.
/// </summary>
internal static class PdfFontGeometryExtensions
{
    /// <summary>
    /// Reads a <see cref="PdfMatrix"/> [a b c d e f] from a font program's number array.
    /// Returns null if the array is not defined or has fewer than six numbers.
    /// </summary>
    /// <param name="values">The matrix numbers, or null.</param>
    public static PdfMatrix? GetMatrix(this float[]? values)
    {
        if (values == null || values.Length < 6)
        {
            return null;
        }

        return new PdfMatrix(values[0], values[2], values[4], values[1], values[3], values[5]);
    }
}

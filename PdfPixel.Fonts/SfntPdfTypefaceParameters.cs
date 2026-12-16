namespace PdfPixel.Fonts;

/// <summary>
/// Optional construction parameters for <see cref="SfntPdfTypeface"/>.
/// </summary>
public sealed class SfntPdfTypefaceParameters
{
    /// <summary>
    /// The zero-based index, within a TrueType Collection ("ttcf") file, of the font to read. Ignored
    /// for a plain (non-collection) sfnt file.
    /// </summary>
    public int TtcIndex { get; set; }

    /// <summary>
    /// When <see langword="true"/>, the font program comes from a font installed on the system, and
    /// <see cref="PdfFontMetrics"/> names the font the substitutor resolved it from.
    /// </summary>
    public bool IsSystemFont { get; set; }

    /// <summary>
    /// Gets the default parameters: <see cref="TtcIndex"/> = 0, <see cref="IsSystemFont"/> = <see langword="false"/>.
    /// </summary>
    public static SfntPdfTypefaceParameters Default { get; } = new();
}

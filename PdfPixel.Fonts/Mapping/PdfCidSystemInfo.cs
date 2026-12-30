namespace PdfPixel.Fonts.Mapping;

/// <summary>
/// Represents the CIDSystemInfo of a CID font or a CMap, describing the character collection registry, ordering, and supplement.
/// </summary>
public class PdfCidSystemInfo
{
    /// <summary>
    /// Initializes a new instance of the <see cref="PdfCidSystemInfo"/> class.
    /// </summary>
    /// <param name="registry">The registry name, or <see langword="null"/> when absent.</param>
    /// <param name="ordering">The ordering name, or <see langword="null"/> when absent.</param>
    /// <param name="supplement">The supplement number.</param>
    public PdfCidSystemInfo(PdfFontString? registry, PdfFontString? ordering, int supplement)
    {
        Registry = registry;
        Ordering = ordering;
        Supplement = supplement;
    }

    /// <summary>
    /// The registry name identifying the character collection (e.g., "Adobe").
    /// </summary>
    public PdfFontString? Registry { get; }

    /// <summary>
    /// The ordering name specifying the character collection (e.g., "GB1", "CNS1").
    /// </summary>
    public PdfFontString? Ordering { get; }

    /// <summary>
    /// The supplement number indicating the version of the character collection.
    /// </summary>
    public int Supplement { get; }
}

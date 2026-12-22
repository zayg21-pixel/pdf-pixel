namespace PdfPixel.Jbig2.Decoding;

/// <summary>
/// Context template of a region as horizontal runs of pixels.
/// </summary>
internal sealed class Jbig2RowTemplate
{
    /// <summary>
    /// Runs of pixels, those of the decoded bitmap first, then those of the reference bitmap.
    /// </summary>
    public readonly Jbig2RowGroupInfo[] Groups;

    /// <summary>
    /// Whether this is generic template 0 with the default AT pixels (3, -1), (-3, -1), (2, -2) and (-2, -2).
    /// </summary>
    public readonly bool IsDefaultTemplate0;

    /// <summary>
    /// Initializes a new row template.
    /// </summary>
    /// <param name="groups">Runs of pixels.</param>
    /// <param name="isDefaultTemplate0">Whether this is generic template 0 with the default AT pixels.</param>
    public Jbig2RowTemplate(Jbig2RowGroupInfo[] groups, bool isDefaultTemplate0)
    {
        Groups = groups;
        IsDefaultTemplate0 = isDefaultTemplate0;
    }
}

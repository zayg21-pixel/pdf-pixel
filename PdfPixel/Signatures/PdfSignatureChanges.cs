using PdfPixel.Objects;

namespace PdfPixel.Signatures;

/// <summary>
/// Changes made to a document between the previous signature and this one.
/// </summary>
public sealed class PdfSignatureChanges
{
    private PdfSignatureChanges(int pagesAltered, int fieldsAltered, int fieldsFilledIn)
    {
        PagesAltered = pagesAltered;
        FieldsAltered = fieldsAltered;
        FieldsFilledIn = fieldsFilledIn;
    }

    /// <summary>
    /// Gets the number of pages altered.
    /// </summary>
    public int PagesAltered { get; }

    /// <summary>
    /// Gets the number of fields altered.
    /// </summary>
    public int FieldsAltered { get; }

    /// <summary>
    /// Gets the number of fields filled in.
    /// </summary>
    public int FieldsFilledIn { get; }

    /// <summary>
    /// The changes of <paramref name="array"/>, or <see langword="null"/> when it does not hold the three counts.
    /// </summary>
    internal static PdfSignatureChanges? FromArray(PdfArray? array)
    {
        if (array == null || array.Count < 3)
        {
            return null;
        }

        return new PdfSignatureChanges(array.GetIntegerOrDefault(0), array.GetIntegerOrDefault(1), array.GetIntegerOrDefault(2));
    }
}

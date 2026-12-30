using PdfPixel.Memory;
using PdfPixel.Objects;

namespace PdfPixel.Forms;

/// <summary>
/// A text field. Its value is the text, or <see langword="null"/> when absent.
/// </summary>
public sealed class PdfTextFormField : PdfValueFormField<PdfString?>
{
    internal PdfTextFormField(in PdfReference reference, PdfDictionary dictionary, PdfFormField? parent, PdfFormFieldAttributes attributes)
        : base(reference, dictionary, parent, attributes, ReadText)
    {
    }

    /// <summary>
    /// Gets the maximum length of the text in characters (/MaxLen), or <see langword="null"/> when unlimited.
    /// </summary>
    public int? MaximumLength => Attributes.MaximumLength;

    private static PdfString? ReadText(PdfObject? valueObject)
    {
        if (valueObject?.HasStream == true)
        {
            using PdfMemoryBlock textBlock = valueObject.Stream.DecodeAsMemory((int)PdfMemoryCategory.Resources);
            return new PdfString(textBlock.Span.ToArray());
        }

        return valueObject?.Value.AsString();
    }
}

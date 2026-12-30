using PdfPixel.Objects;
using System.Collections.Generic;

namespace PdfPixel.Forms;

/// <summary>
/// A field whose widgets are turned on and off: a check box or a group of radio buttons. Its value is the appearance
/// state of the widget that is on, or <see langword="null"/> when absent.
/// </summary>
public abstract class PdfToggleButtonFormField : PdfValueFormField<PdfString?>
{
    private protected PdfToggleButtonFormField(in PdfReference reference, PdfDictionary dictionary, PdfFormField? parent, PdfFormFieldAttributes attributes)
        : base(reference, dictionary, parent, attributes, ReadState)
    {
        ExportValues = attributes.ExportValues?.GetStrings();
    }

    /// <summary>
    /// Gets the export value of each widget in order (/Opt), or <see langword="null"/> when the appearance states are
    /// exported.
    /// </summary>
    public IReadOnlyList<PdfString>? ExportValues { get; }

    private static PdfString? ReadState(PdfObject? valueObject) => valueObject?.Value.AsName();
}

using PdfPixel.Objects;
using System;

namespace PdfPixel.Forms;

/// <summary>
/// A field that holds a value the user can edit.
/// </summary>
/// <typeparam name="TValue">Type of the value.</typeparam>
public abstract class PdfValueFormField<TValue> : PdfTerminalFormField
{
    private protected PdfValueFormField(
        in PdfReference reference,
        PdfDictionary dictionary,
        PdfFormField? parent,
        PdfFormFieldAttributes attributes,
        Func<PdfObject?, TValue> readValue)
        : base(reference, dictionary, parent, attributes)
    {
        Value = readValue(attributes.Value);
        DefaultValue = readValue(attributes.DefaultValue);
    }

    /// <summary>
    /// Gets the value of the field (/V).
    /// </summary>
    public TValue Value { get; }

    /// <summary>
    /// Gets the value the field is reset to (/DV).
    /// </summary>
    public TValue DefaultValue { get; }
}

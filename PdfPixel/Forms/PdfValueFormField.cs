using PdfPixel.Objects;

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
        TValue value,
        TValue defaultValue)
        : base(reference, dictionary, parent, attributes)
    {
        OriginalValue = value;
        Value = value;
        DefaultValue = defaultValue;
    }

    /// <summary>
    /// Gets the value of the field: <see cref="OriginalValue"/> until it is changed.
    /// </summary>
    public TValue Value { get; private set; }

    /// <summary>
    /// Gets the value the field has in the file (/V).
    /// </summary>
    public TValue OriginalValue { get; }

    /// <summary>
    /// Gets the value the field is reset to (/DV).
    /// </summary>
    public TValue DefaultValue { get; }

    /// <inheritdoc />
    public override void DiscardEdit()
    {
        base.DiscardEdit();
        Value = OriginalValue;
    }

    private protected void EditValue(TValue value)
    {
        Value = value;
        IsEdited = true;
    }
}

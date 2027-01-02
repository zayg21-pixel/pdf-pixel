using PdfPixel.Objects;
using PdfPixel.Parsing;
using PdfPixel.Text.Layout;

namespace PdfPixel.Forms;

/// <summary>
/// The inheritable attributes of a field, with the values inherited from its ancestors and the interactive form.
/// </summary>
internal sealed class PdfFormFieldAttributes
{
    /// <summary>
    /// Initializes a new instance of the <see cref="PdfFormFieldAttributes"/> class.
    /// </summary>
    /// <param name="dictionary">The field dictionary.</param>
    /// <param name="parent">Attributes of the parent field, or null for a root field.</param>
    public PdfFormFieldAttributes(PdfDictionary dictionary, PdfFormFieldAttributes? parent)
    {
        PdfInteractiveForm? form = dictionary.Document.InteractiveForm;

        FieldType = dictionary.GetName(PdfTokens.FieldTypeKey)?.AsEnum<PdfFormFieldType>() ?? parent?.FieldType ?? PdfFormFieldType.Unknown;
        Flags = (PdfFormFieldFlags?)dictionary.GetInteger(PdfTokens.FieldFlagsKey) ?? parent?.Flags ?? PdfFormFieldFlags.None;
        Value = dictionary.GetObject(PdfTokens.ValueKey) ?? parent?.Value;
        DefaultValue = dictionary.GetObject(PdfTokens.DefaultValueKey) ?? parent?.DefaultValue;
        DefaultAppearance = dictionary.GetString(PdfTokens.DefaultAppearanceKey) ?? parent?.DefaultAppearance ?? form?.DefaultAppearance;
        TextAlignment = (PdfTextAlignment?)dictionary.GetInteger(PdfTokens.QuadKey) ?? parent?.TextAlignment ?? form?.TextAlignment ?? PdfTextAlignment.Left;
        MaximumLength = dictionary.GetInteger(PdfTokens.MaxLenKey) ?? parent?.MaximumLength;
        ExportValues = dictionary.GetArray(PdfTokens.OptKey) ?? parent?.ExportValues;
    }

    /// <summary>
    /// Field type (/FT), <see cref="PdfFormFieldType.Unknown"/> when absent.
    /// </summary>
    public PdfFormFieldType FieldType { get; }

    /// <summary>
    /// Field flags (/Ff).
    /// </summary>
    public PdfFormFieldFlags Flags { get; }

    /// <summary>
    /// Field value (/V), or null when absent.
    /// </summary>
    public PdfObject? Value { get; }

    /// <summary>
    /// Default value (/DV), or null when absent.
    /// </summary>
    public PdfObject? DefaultValue { get; }

    /// <summary>
    /// Default appearance string (/DA), or null when absent.
    /// </summary>
    public PdfString? DefaultAppearance { get; }

    /// <summary>
    /// Justification of the text (/Q).
    /// </summary>
    public PdfTextAlignment TextAlignment { get; }

    /// <summary>
    /// Maximum length of a text field (/MaxLen), or null when absent.
    /// </summary>
    public int? MaximumLength { get; }

    /// <summary>
    /// Export values of a check box or radio button field (/Opt), or null when absent.
    /// </summary>
    public PdfArray? ExportValues { get; }
}

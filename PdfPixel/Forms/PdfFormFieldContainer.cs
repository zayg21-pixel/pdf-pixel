using PdfPixel.Objects;
using PdfPixel.Parsing;
using System.Collections.Generic;

namespace PdfPixel.Forms;

/// <summary>
/// A field that only groups other fields and has no value or widgets of its own.
/// </summary>
public sealed class PdfFormFieldContainer : PdfFormField
{
    private readonly PdfArray? _fieldReferences;
    private List<PdfFormField>? _fields;

    internal PdfFormFieldContainer(in PdfReference reference, PdfDictionary dictionary, PdfFormField? parent, PdfFormFieldAttributes attributes)
        : base(reference, dictionary, parent, attributes)
    {
        _fieldReferences = dictionary.GetArray(PdfTokens.KidsKey);
    }

    /// <summary>
    /// Returns the fields the container groups (/Kids), in order.
    /// </summary>
    public IReadOnlyList<PdfFormField> GetFields()
    {
        if (_fields == null)
        {
            _fields = GetFields(_fieldReferences, this);
        }

        return _fields;
    }
}

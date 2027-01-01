using PdfPixel.Forms;
using PdfPixel.Objects;
using System;
using System.Collections.Generic;

namespace PdfPixel.Actions;

/// <summary>
/// Form fields an action names: one field, or the fields with a name.
/// </summary>
public sealed class PdfFormFieldTarget
{
    private readonly IPdfDocumentInternal _document;

    internal PdfFormFieldTarget(PdfObject targetObject)
    {
        _document = targetObject.Document;
        FieldName = targetObject.Value.AsString();

        if (FieldName == null)
        {
            FieldReference = targetObject.Reference;
        }
    }

    /// <summary>
    /// Reference of the field, or <see langword="null"/> when the target is a field name.
    /// </summary>
    public PdfReference? FieldReference { get; }

    /// <summary>
    /// Full name of the fields, or <see langword="null"/> when the target is a reference.
    /// </summary>
    public PdfString? FieldName { get; }

    /// <summary>
    /// Returns the fields of the target; empty when the document has none for it.
    /// </summary>
    public IReadOnlyList<PdfFormField> GetFields()
    {
        if (FieldName != null)
        {
            return _document.InteractiveForm?.FindFields(FieldName.Value.DecodePdfString()) ?? Array.Empty<PdfFormField>();
        }

        if (FieldReference != null)
        {
            PdfFormField? field = PdfFormField.GetField(_document, FieldReference.Value);
            if (field != null)
            {
                return new PdfFormField[] { field };
            }
        }

        return Array.Empty<PdfFormField>();
    }
}

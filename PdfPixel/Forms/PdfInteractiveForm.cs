using PdfPixel.Objects;
using PdfPixel.Parsing;
using PdfPixel.Resources;
using PdfPixel.Text.Layout;
using System;
using System.Collections.Generic;

namespace PdfPixel.Forms;

/// <summary>
/// Document-level interactive form data (the catalog's AcroForm entry).
/// </summary>
public sealed class PdfInteractiveForm
{
    private readonly PdfArray? _fieldReferences;
    private List<PdfFormField>? _fields;

    private PdfInteractiveForm(PdfDictionary dictionary)
    {
        _fieldReferences = dictionary.GetArray(PdfTokens.FieldsKey);


        PdfResourceDictionary? defaultResources = PdfResourceDictionary.GetResourceDictionary(dictionary, PdfTokens.DRKey);
        if (defaultResources != null)
        {
            DefaultResources = new PdfResourceNode(dictionary.Document, defaultResources, parent: null);
        }

        NeedAppearances = dictionary.GetBooleanOrDefault(PdfTokens.NeedAppearancesKey);
        DefaultAppearance = dictionary.GetString(PdfTokens.DefaultAppearanceKey);
        TextAlignment = (PdfTextAlignment)dictionary.GetIntegerOrDefault(PdfTokens.QuadKey);

        int signatureFlags = dictionary.GetIntegerOrDefault(PdfTokens.SigFlagsKey);
        SignatureFlags = (PdfSignatureFlags)signatureFlags & (PdfSignatureFlags.SignaturesExist | PdfSignatureFlags.AppendOnly);
    }

    /// <summary>
    /// Gets whether appearance streams must be constructed for all fields and widgets (NeedAppearances entry).
    /// </summary>
    public bool NeedAppearances { get; }

    /// <summary>
    /// Gets the document-wide default appearance string (DA entry).
    /// </summary>
    public PdfString? DefaultAppearance { get; }

    /// <summary>
    /// Gets the document-wide justification of variable text (Q entry). Default <see cref="PdfTextAlignment.Left"/>.
    /// </summary>
    public PdfTextAlignment TextAlignment { get; }

    /// <summary>
    /// Gets the document-level signature field characteristics (SigFlags entry).
    /// </summary>
    public PdfSignatureFlags SignatureFlags { get; }

    /// <summary>
    /// Gets the default resources default appearance names resolve against, or <see langword="null"/> when absent.
    /// </summary>
    internal PdfResourceNode? DefaultResources { get; }

    /// <summary>
    /// Returns the root fields the form lists (/Fields), in order. A field that only its widgets refer to is not
    /// among them.
    /// </summary>
    public IReadOnlyList<PdfFormField> GetFields()
    {
        if (_fields == null)
        {
            _fields = PdfFormField.GetFields(_fieldReferences, parent: null);
        }

        return _fields;
    }

    /// <summary>
    /// Returns the fields of the form whose <see cref="PdfFormField.GetFullName"/> is <paramref name="fullName"/>;
    /// several fields can share one name.
    /// </summary>
    /// <param name="fullName">Partial names of the ancestors and the field, separated by periods.</param>
    public IReadOnlyList<PdfFormField> FindFields(string fullName)
    {
        if (fullName == null)
        {
            throw new ArgumentNullException(nameof(fullName));
        }

        List<PdfFormField> foundFields = [];
        FindFields(GetFields(), fullName, foundFields);

        return foundFields;
    }

    /// <summary>
    /// The interactive form of <paramref name="catalog"/>, or <see langword="null"/> when the catalog has none.
    /// </summary>
    internal static PdfInteractiveForm? FromCatalog(PdfDictionary catalog)
    {
        PdfDictionary? dictionary = catalog.GetDictionary(PdfTokens.AcroFormKey);
        if (dictionary == null)
        {
            return null;
        }

        return new PdfInteractiveForm(dictionary);
    }

    private static void FindFields(IReadOnlyList<PdfFormField> fields, string fullName, List<PdfFormField> foundFields)
    {
        foreach (PdfFormField field in fields)
        {
            string? fieldName = field.GetFullName();

            if (fieldName == fullName)
            {
                foundFields.Add(field);
            }
            else if (field is PdfFormFieldContainer container && fullName.StartsWith($"{fieldName}.", StringComparison.Ordinal))
            {
                FindFields(container.GetFields(), fullName, foundFields);
            }
        }
    }
}

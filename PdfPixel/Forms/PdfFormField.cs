using Microsoft.Extensions.Logging;
using PdfPixel.Objects;
using PdfPixel.Parsing;
using System;
using System.Collections.Generic;

namespace PdfPixel.Forms;

/// <summary>
/// A field of the interactive form: a <see cref="PdfTerminalFormField"/>, or a <see cref="PdfFormFieldContainer"/>
/// that groups other fields.
/// </summary>
public abstract class PdfFormField
{
    /// <summary>
    /// Number of ancestors followed; the last one is treated as a root field.
    /// </summary>
    private const int MaximumAncestors = 64;

    private protected PdfFormField(in PdfReference reference, PdfDictionary dictionary, PdfFormField? parent, PdfFormFieldAttributes attributes)
    {
        Reference = reference;
        Parent = parent;
        Attributes = attributes;
        PartialName = dictionary.GetString(PdfTokens.PartialFieldNameKey);
    }

    /// <summary>
    /// Gets the reference of the field dictionary.
    /// </summary>
    public PdfReference Reference { get; }

    /// <summary>
    /// Gets the field this one belongs to, or <see langword="null"/> for a root field.
    /// </summary>
    public PdfFormField? Parent { get; }

    /// <summary>
    /// Gets the name of the field within its parent (/T), or <see langword="null"/> when absent.
    /// </summary>
    public PdfString? PartialName { get; }

    /// <summary>
    /// Inheritable attributes of the field.
    /// </summary>
    internal PdfFormFieldAttributes Attributes { get; }

    /// <summary>
    /// Returns the partial names of the ancestors and the field, separated by periods, or <see langword="null"/> when
    /// none of them has a name.
    /// </summary>
    public string? GetFullName()
    {
        string? parentName = Parent?.GetFullName();
        if (PartialName == null)
        {
            return parentName;
        }

        string name = PartialName.Value.DecodePdfString();
        if (parentName == null)
        {
            return name;
        }

        return $"{parentName}.{name}";
    }

    /// <summary>
    /// The field at <paramref name="reference"/> of <paramref name="document"/>, or <see langword="null"/> when absent.
    /// </summary>
    internal static PdfFormField? GetField(IPdfDocumentInternal document, in PdfReference reference) => GetField(document, reference, []);

    /// <summary>
    /// The fields at <paramref name="references"/> that belong to <paramref name="parent"/>, in order.
    /// </summary>
    /// <param name="references">References of the fields, or null when there are none.</param>
    /// <param name="parent">The field that groups them, or null for the root fields.</param>
    internal static List<PdfFormField> GetFields(PdfArray? references, PdfFormField? parent)
    {
        List<PdfFormField> fields = [];
        if (references == null)
        {
            return fields;
        }

        for (int index = 0; index < references.Count; index++)
        {
            PdfReference? reference = references.GetReference(index);

            // Without a partial name it is only a widget.
            if (reference == null || references.GetDictionary(index)?.HasKey(PdfTokens.PartialFieldNameKey) != true)
            {
                continue;
            }

            PdfFormField? field = GetField(references.Document, reference.Value);
            if (field != null && field.Parent == parent)
            {
                fields.Add(field);
            }
        }

        return fields;
    }

    /// <summary>
    /// The field the widget at <paramref name="reference"/> belongs to, or <see langword="null"/> when it has none.
    /// </summary>
    /// <param name="dictionary">The widget dictionary, merged with its field when it has a partial name.</param>
    /// <param name="reference">Reference of the widget, or null for a direct object.</param>
    internal static PdfTerminalFormField? GetWidgetField(PdfDictionary dictionary, PdfReference? reference)
    {
        PdfReference? fieldReference = (dictionary.HasKey(PdfTokens.PartialFieldNameKey)) ? reference : dictionary.GetReference(PdfTokens.ParentKey);

        if (fieldReference == null)
        {
            return null;
        }

        return GetField(dictionary.Document, fieldReference.Value) as PdfTerminalFormField;
    }

    /// <summary>
    /// The field at <paramref name="reference"/>, created together with its ancestors.
    /// </summary>
    /// <param name="document">The document of the field.</param>
    /// <param name="reference">Reference of the field.</param>
    /// <param name="descendants">Fields being created that wait for this one as their ancestor.</param>
    private static PdfFormField? GetField(IPdfDocumentInternal document, in PdfReference reference, HashSet<PdfReference> descendants)
        => document.ObjectCache.GetOrCreate(reference, fieldObject => CreateField(fieldObject, descendants));

    private static PdfFormField? CreateField(PdfObject fieldObject, HashSet<PdfReference> descendants)
    {
        if (fieldObject.Reference == null)
        {
            return null;
        }

        PdfReference reference = fieldObject.Reference.Value;
        PdfDictionary dictionary = fieldObject.Dictionary;
        PdfReference? parentReference = dictionary.GetReference(PdfTokens.ParentKey);
        PdfFormField? parent = null;

        descendants.Add(reference);

        if (parentReference != null)
        {
            if (descendants.Contains(parentReference.Value) || descendants.Count > MaximumAncestors)
            {
                ILogger<PdfFormField> logger = dictionary.Document.LoggerFactory.CreateLogger<PdfFormField>();
                logger.LogWarning("The parents of form field {Reference} form a loop or are nested too deep; using it as a root field.", reference);
            }
            else
            {
                parent = GetField(dictionary.Document, parentReference.Value, descendants);
            }
        }

        PdfFormFieldAttributes attributes = new(dictionary, parent?.Attributes);

        if (attributes.FieldType == PdfFormFieldType.Unknown || HasOnlyChildFields(dictionary))
        {
            return new PdfFormFieldContainer(reference, dictionary, parent, attributes);
        }

        return attributes.FieldType switch
        {
            PdfFormFieldType.Button => CreateButton(reference, dictionary, parent, attributes),
            PdfFormFieldType.Text => new PdfTextFormField(reference, dictionary, parent, attributes),
            PdfFormFieldType.Choice => new PdfChoiceFormField(reference, dictionary, parent, attributes),
            PdfFormFieldType.Signature => new PdfSignatureFormField(reference, dictionary, parent, attributes),
            _ => throw new InvalidOperationException($"Unexpected form field type {attributes.FieldType}.")
        };
    }

    private static PdfTerminalFormField CreateButton(in PdfReference reference, PdfDictionary dictionary, PdfFormField? parent, PdfFormFieldAttributes attributes)
    {
        if ((attributes.Flags & PdfFormFieldFlags.PushButton) != 0)
        {
            return new PdfPushButtonFormField(reference, dictionary, parent, attributes);
        }

        if ((attributes.Flags & PdfFormFieldFlags.Radio) != 0)
        {
            return new PdfRadioButtonFormField(reference, dictionary, parent, attributes);
        }

        return new PdfCheckBoxFormField(reference, dictionary, parent, attributes);
    }

    /// <summary>
    /// Whether /Kids holds only fields; the widgets of the field have no partial name.
    /// </summary>
    private static bool HasOnlyChildFields(PdfDictionary dictionary)
    {
        PdfArray? kids = dictionary.GetArray(PdfTokens.KidsKey);
        if (kids == null || kids.Count == 0)
        {
            return false;
        }

        for (int index = 0; index < kids.Count; index++)
        {
            PdfDictionary? kid = kids.GetDictionary(index);
            if (kid != null && !kid.HasKey(PdfTokens.PartialFieldNameKey))
            {
                return false;
            }
        }

        return true;
    }
}

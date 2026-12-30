using PdfPixel.Objects;
using PdfPixel.Parsing;
using System;
using System.Collections.Generic;

namespace PdfPixel.Signatures;

/// <summary>
/// Locks form fields after a document is signed (FieldMDP).
/// </summary>
public sealed class PdfFieldModificationReference : PdfSignatureReference
{
    internal PdfFieldModificationReference(PdfDictionary dictionary, PdfDictionary? parameters)
        : base(dictionary, PdfSignatureTransformMethod.FieldModification)
    {
        Action = parameters?.GetName(PdfTokens.FieldModificationActionKey)?.AsEnum<PdfFieldModificationAction>();
        FieldNames = parameters?.GetArray(PdfTokens.FieldsKey)?.GetStrings() ?? Array.Empty<PdfString>();
    }

    /// <summary>
    /// Gets which fields are locked (/Action), or <see langword="null"/> when absent.
    /// </summary>
    public PdfFieldModificationAction? Action { get; }

    /// <summary>
    /// Gets the full names of the fields <see cref="Action"/> refers to (/Fields), empty when there are none.
    /// </summary>
    public IReadOnlyList<PdfString> FieldNames { get; }
}

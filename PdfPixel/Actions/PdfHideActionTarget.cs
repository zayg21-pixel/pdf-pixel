using PdfPixel.Annotations;
using PdfPixel.Forms;
using PdfPixel.Objects;
using System.Collections.Generic;
using System.Linq;

namespace PdfPixel.Actions;

/// <summary>
/// What a hide action hides or shows: one annotation, or the widgets of the form fields with a name.
/// </summary>
public sealed class PdfHideActionTarget
{
    private readonly IPdfDocumentInternal _document;

    internal PdfHideActionTarget(PdfObject targetObject)
    {
        _document = targetObject.Document;
        FieldName = targetObject.Value.AsString();

        if (FieldName == null)
        {
            AnnotationReference = targetObject.Reference;
        }
    }

    /// <summary>
    /// Reference of the annotation, or <see langword="null"/> when the target is a field name.
    /// </summary>
    public PdfReference? AnnotationReference { get; }

    /// <summary>
    /// Full name of the form fields, or <see langword="null"/> when the target is an annotation.
    /// </summary>
    public PdfString? FieldName { get; }

    /// <summary>
    /// Returns the annotations of the target; empty when the document has none for it.
    /// </summary>
    public IReadOnlyList<PdfAnnotation> GetAnnotations()
    {
        List<PdfAnnotation> annotations = [];

        if (FieldName != null)
        {
            IReadOnlyList<PdfFormField> fields = _document.InteractiveForm?.FindFields(FieldName.Value.DecodePdfString()) ?? [];

            foreach (PdfTerminalFormField field in fields.OfType<PdfTerminalFormField>())
            {
                annotations.AddRange(field.GetWidgets());
            }
        }
        else if (AnnotationReference != null)
        {
            PdfAnnotation? annotation = PdfAnnotation.GetAnnotation(_document, AnnotationReference.Value);
            if (annotation != null)
            {
                annotations.Add(annotation);
            }
        }

        return annotations;
    }
}

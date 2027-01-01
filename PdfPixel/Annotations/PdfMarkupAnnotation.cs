using PdfPixel.Objects;
using PdfPixel.Parsing;
using PdfPixel.Text;
using System;

namespace PdfPixel.Annotations;

/// <summary>
/// Base class for markup annotations, the annotations that carry an author, a creation date, a pop-up
/// window and replies in addition to the entries common to all annotations.
/// </summary>
public abstract class PdfMarkupAnnotation : PdfAnnotation
{
    /// <summary>
    /// Initializes a new instance of the <see cref="PdfMarkupAnnotation"/> class.
    /// </summary>
    /// <param name="annotationObject">The PDF object representing this markup annotation.</param>
    /// <param name="subtype">The markup annotation subtype.</param>
    private protected PdfMarkupAnnotation(PdfObject annotationObject, PdfAnnotationSubType subtype)
        : base(annotationObject, subtype)
    {
        if (annotationObject == null)
        {
            throw new ArgumentNullException(nameof(annotationObject));
        }

        RichContents = annotationObject.Dictionary.GetString(PdfTokens.RichContentsKey);
        Contents = base.Contents ?? PdfRichTextContentParser.ExtractPlainText(RichContents);

        Title = annotationObject.Dictionary.GetString(PdfTokens.TitleKey);
        Subject = annotationObject.Dictionary.GetString(PdfTokens.SubjectKey);
        CreationDate = PdfDateParser.ParsePdfDate(annotationObject.Dictionary.GetString(PdfTokens.CreationDateKey));
        Popup = annotationObject.Dictionary.GetReference(PdfTokens.PopupKey);
        InReplyTo = annotationObject.Dictionary.GetReference(PdfTokens.InReplyToKey);
        ReplyType = annotationObject.Dictionary.GetNameOrDefault(PdfTokens.ReplyTypeKey).AsEnum<PdfAnnotationReplyType>();
        Intent = annotationObject.Dictionary.GetNameOrDefault(PdfTokens.ITKey).AsEnum<PdfAnnotationIntent>();
    }

    /// <summary>
    /// Gets the annotation's contents, or the plain text of <see cref="RichContents"/> when it has none.
    /// </summary>
    public override PdfString? Contents { get; }

    /// <summary>
    /// Gets the annotation's rich text contents (the RC entry), an XHTML-subset
    /// markup representation of <see cref="PdfAnnotation.Contents"/>.
    /// </summary>
    public PdfString? RichContents { get; }

    /// <summary>
    /// Gets the annotation title/author.
    /// </summary>
    public PdfString? Title { get; }

    /// <summary>
    /// Gets the annotation subject.
    /// </summary>
    public PdfString? Subject { get; }

    /// <summary>
    /// Gets the creation date of the annotation, or null when absent or unparsable.
    /// </summary>
    public DateTime? CreationDate { get; }

    /// <summary>
    /// Gets the reference to the popup annotation associated with this markup annotation, if any.
    /// </summary>
    public PdfReference? Popup { get; }

    /// <summary>
    /// Gets the reference to the annotation that this annotation is in reply to, or null when it is not a reply.
    /// </summary>
    public PdfReference? InReplyTo { get; }

    /// <summary>
    /// Gets the reply type indicating the relationship between this annotation and the one specified by InReplyTo.
    /// </summary>
    public PdfAnnotationReplyType ReplyType { get; }

    /// <summary>
    /// Intent of the markup annotation (/IT). Default <see cref="PdfAnnotationIntent.None"/>.
    /// </summary>
    public PdfAnnotationIntent Intent { get; }

    /// <inheritdoc />
    public override PdfAnnotationVisualStateKind SupportedStates
    {
        get
        {
            if (Appearance != null && Appearance.HasForm(AppearanceState))
            {
                return base.SupportedStates;
            }

            return GetFallbackStates() | PdfAnnotationVisualStateKind.Normal;
        }
    }

    /// <summary>
    /// Returns the visual states the annotation has its own look in when there is no appearance stream to draw. By
    /// default only <see cref="PdfAnnotationVisualStateKind.Normal"/>.
    /// </summary>
    protected virtual PdfAnnotationVisualStateKind GetFallbackStates() => PdfAnnotationVisualStateKind.Normal;
}

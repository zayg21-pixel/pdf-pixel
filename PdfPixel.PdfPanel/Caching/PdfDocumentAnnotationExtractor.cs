using PdfPixel.Annotations;
using PdfPixel.Geometry;
using PdfPixel.Objects;
using PdfPixel.PdfPanel.Annotations;
using System;
using System.Collections.Generic;
using System.Linq;

namespace PdfPixel.PdfPanel.Caching;

internal static class PdfDocumentAnnotationExtractor
{
    public static PdfAnnotationPopup? GetActiveAnnotation(PdfPanelPage page, in PdfPoint pagePosition, float scale, float referenceScale)
    {
        PdfAnnotationPopup[]? popups = page?.Popups;

        if (page == null || popups == null)
        {
            return null;
        }

        PdfPoint pdfPosition = page.PdfToPageMatrix.Invert().MapPoint(pagePosition);

        return popups.FirstOrDefault(x =>
            x.IsInteractive
                && x.HitTest(pdfPosition, scale, referenceScale));
    }

    public static PdfAnnotationPopup[] CreateAnnotationPopups(this PdfPanelDocument panelDocument, int pageNumber)
    {
        if (pageNumber < 1 || pageNumber > panelDocument.Document.Pages.Count)
        {
            return Array.Empty<PdfAnnotationPopup>();
        }

        IReadOnlyList<PdfPageAnnotation> pageAnnotations = panelDocument.Document.Pages[pageNumber - 1].GetAnnotations();
        if (pageAnnotations.Count == 0)
        {
            return Array.Empty<PdfAnnotationPopup>();
        }

        HashSet<PdfReference> annotationReferences = BuildAnnotationReferences(pageAnnotations);
        Dictionary<PdfReference, List<PdfMarkupAnnotation>> repliesByParent = BuildRepliesByParent(pageAnnotations);
        List<PdfAnnotationPopup> popups = [];
        HashSet<PdfAnnotation> processedAnnotations = [];

        foreach (PdfPageAnnotation pageAnnotation in pageAnnotations)
        {
            PdfAnnotation annotation = pageAnnotation.Content;

            if (processedAnnotations.Contains(annotation) || !IsThreadRoot(annotation, annotationReferences))
            {
                continue;
            }

            PdfAnnotationMessage[] thread = BuildThread(annotation, repliesByParent, processedAnnotations);
            popups.Add(new PdfAnnotationPopup(panelDocument, pageAnnotation, thread));
        }

        return popups.ToArray();
    }

    /// <summary>
    /// Whether <paramref name="annotation"/> starts a thread: it either replies to nothing, or replies
    /// to an annotation that <paramref name="annotationReferences"/> does not contain.
    /// </summary>
    private static bool IsThreadRoot(PdfAnnotation annotation, HashSet<PdfReference> annotationReferences)
    {
        PdfReference? parentReference = (annotation as PdfMarkupAnnotation)?.InReplyTo;

        return parentReference == null || !annotationReferences.Contains(parentReference.Value);
    }

    /// <summary>
    /// Builds the message tree rooted at <paramref name="annotation"/>. An annotation carrying no
    /// contents produces no message of its own and its replies take its place.
    /// </summary>
    private static PdfAnnotationMessage[] BuildThread(
        PdfAnnotation annotation,
        Dictionary<PdfReference, List<PdfMarkupAnnotation>> repliesByParent,
        HashSet<PdfAnnotation> processedAnnotations)
    {
        if (!processedAnnotations.Add(annotation))
        {
            return Array.Empty<PdfAnnotationMessage>();
        }

        List<PdfAnnotationMessage> replies = [];

        foreach (PdfMarkupAnnotation reply in FindDirectReplies(annotation, repliesByParent))
        {
            replies.AddRange(BuildThread(reply, repliesByParent, processedAnnotations));
        }

        PdfAnnotationMessage? message = annotation.CreateAnnotationMessage(replies.ToArray());

        if (message == null)
        {
            return replies.ToArray();
        }

        return new PdfAnnotationMessage[] { message };
    }

    /// <summary>
    /// Collects the references of every annotation on the page.
    /// </summary>
    private static HashSet<PdfReference> BuildAnnotationReferences(IReadOnlyList<PdfPageAnnotation> pageAnnotations)
    {
        HashSet<PdfReference> annotationReferences = [];

        foreach (PdfPageAnnotation pageAnnotation in pageAnnotations)
        {
            PdfReference? reference = pageAnnotation.Content.Reference;

            if (reference != null)
            {
                annotationReferences.Add(reference.Value);
            }
        }

        return annotationReferences;
    }

    /// <summary>
    /// Groups the page's markup annotations by the annotation they reply to, so that the replies of a given
    /// annotation are found by a single lookup instead of a scan over every annotation on the page.
    /// </summary>
    private static Dictionary<PdfReference, List<PdfMarkupAnnotation>> BuildRepliesByParent(IReadOnlyList<PdfPageAnnotation> pageAnnotations)
    {
        Dictionary<PdfReference, List<PdfMarkupAnnotation>> repliesByParent = [];

        foreach (PdfPageAnnotation pageAnnotation in pageAnnotations)
        {
            if (pageAnnotation.Content is not PdfMarkupAnnotation markupAnnotation
                || markupAnnotation.Reference == null
                || markupAnnotation.InReplyTo == null)
            {
                continue;
            }

            PdfReference parentReference = markupAnnotation.InReplyTo.Value;

            if (!repliesByParent.TryGetValue(parentReference, out List<PdfMarkupAnnotation>? replies))
            {
                replies = new List<PdfMarkupAnnotation>();
                repliesByParent[parentReference] = replies;
            }

            replies.Add(markupAnnotation);
        }

        return repliesByParent;
    }

    private static List<PdfMarkupAnnotation> FindDirectReplies(
        PdfAnnotation annotation,
        Dictionary<PdfReference, List<PdfMarkupAnnotation>> repliesByParent)
    {
        if (annotation.Reference == null)
        {
            return new List<PdfMarkupAnnotation>();
        }

        if (!repliesByParent.TryGetValue(annotation.Reference.Value, out List<PdfMarkupAnnotation>? replies))
        {
            return new List<PdfMarkupAnnotation>();
        }

        return replies;
    }
}

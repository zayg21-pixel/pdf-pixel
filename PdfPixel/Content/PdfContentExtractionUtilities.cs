using PdfPixel.Geometry;
using PdfPixel.Objects;
using PdfPixel.Tagging;

namespace PdfPixel.Content;

/// <summary>
/// Helpers shared by the extractors of a content tree.
/// </summary>
internal static class PdfContentExtractionUtilities
{
    /// <summary>
    /// Returns the matrix mapping the content of <paramref name="item"/> into the space of its content tree.
    /// </summary>
    public static PdfMatrix GetContentMatrix(PdfContentItem item) => item.Matrix.PreConcat(item.Command.Matrix);

    /// <summary>
    /// Returns the alternate description (/Alt) of <paramref name="scope"/> or of its structure element,
    /// or <see langword="null"/> when absent.
    /// </summary>
    public static PdfString? GetAlternateDescription(PdfContentScope scope)
    {
        if (scope is PdfMarkedContentScope markedContent && markedContent.AlternateDescription != null)
        {
            return markedContent.AlternateDescription;
        }

        return scope.StructureElement?.AlternateDescription;
    }

    /// <summary>
    /// Returns the replacement text (/ActualText) of <paramref name="scope"/> or of its structure element,
    /// or <see langword="null"/> when absent.
    /// </summary>
    public static PdfString? GetActualText(PdfContentScope scope)
    {
        if (scope is PdfMarkedContentScope markedContent && markedContent.ActualText != null)
        {
            return markedContent.ActualText;
        }

        return scope.StructureElement?.ActualText;
    }
}

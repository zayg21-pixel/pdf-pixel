using PdfPixel.Annotations;
using PdfPixel.Commands;
using PdfPixel.Geometry;
using PdfPixel.OptionalContent;
using PdfPixel.PdfPanel.Annotations;

namespace PdfPixel.PdfPanel.Rendering;

/// <summary>
/// What the tiles of a page are rasterized with: antialiasing, colorant separation, transfer functions, the optional
/// content states and the states of the page's static annotations.
/// </summary>
internal sealed class PdfPageTileSettings
{
    /// <summary>
    /// Initializes the settings; <paramref name="annotationStates"/> is <see langword="null"/> while the page's
    /// annotations are not loaded.
    /// </summary>
    public PdfPageTileSettings(
        bool antialias,
        PdfColorantSeparation colorantSeparation,
        bool applyTransferFunction,
        PdfOptionalContentStates optionalContentStates,
        PdfAnnotationStates? annotationStates)
    {
        Antialias = antialias;
        ColorantSeparation = colorantSeparation;
        ApplyTransferFunction = applyTransferFunction;
        OptionalContentStates = optionalContentStates;
        AnnotationStates = annotationStates;
    }

    /// <summary>
    /// Gets whether the tiles are rasterized with antialiasing.
    /// </summary>
    public bool Antialias { get; }

    /// <summary>
    /// Gets when the tiles are rasterized with overprint and spot colorants.
    /// </summary>
    public PdfColorantSeparation ColorantSeparation { get; }

    /// <summary>
    /// Gets whether the tiles are rasterized with the content's transfer functions.
    /// </summary>
    public bool ApplyTransferFunction { get; }

    /// <summary>
    /// Gets the optional content states the tiles are rasterized with.
    /// </summary>
    public PdfOptionalContentStates OptionalContentStates { get; }

    /// <summary>
    /// Gets the states the page's static annotations are drawn in, the dynamic ones hidden, or <see langword="null"/>
    /// while they are not loaded.
    /// </summary>
    public PdfAnnotationStates? AnnotationStates { get; }

    /// <summary>
    /// Returns the settings with <paramref name="annotationStates"/> as the states of the page's annotations.
    /// </summary>
    public PdfPageTileSettings WithAnnotationStates(PdfAnnotationStates annotationStates)
        => new(Antialias, ColorantSeparation, ApplyTransferFunction, OptionalContentStates, annotationStates);

    /// <summary>
    /// Returns whether the pixels of <paramref name="destination"/> of <paramref name="page"/> rasterized with these
    /// settings differ from those of <paramref name="settings"/>; annotation states missing on either side compare equal.
    /// </summary>
    public bool IsOutOfDate(in PdfRectangle destination, PdfPageTileSettings settings, PdfPanelPage page)
    {
        if (Antialias != settings.Antialias
            || ColorantSeparation != settings.ColorantSeparation
            || ApplyTransferFunction != settings.ApplyTransferFunction
            || OptionalContentStates != settings.OptionalContentStates)
        {
            return true;
        }

        if (AnnotationStates == null || settings.AnnotationStates == null)
        {
            return false;
        }

        foreach (PdfRectangle region in page.GetChangedAnnotationRegions(AnnotationStates, settings.AnnotationStates))
        {
            PdfRectangle overlap = PdfRectangle.Intersect(destination, region);

            if (overlap.HasArea)
            {
                return true;
            }
        }

        return false;
    }
}

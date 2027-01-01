using PdfPixel.Annotations;
using PdfPixel.PdfPanel.Annotations;
using PdfPixel.PdfPanel.Rendering;
using System.Collections.Generic;

namespace PdfPixel.PdfPanel.Scheduling;

/// <summary>
/// A page of a <see cref="ContentUpdateRequest"/>.
/// </summary>
internal sealed class ContentUpdatePage
{
    /// <summary>
    /// Initializes the page of a request.
    /// </summary>
    public ContentUpdatePage(
        PdfPanelPage page,
        float scale,
        float referenceScale,
        int rotation,
        PdfPageTileSettings settings,
        IReadOnlyList<ContentUpdateTile> tiles)
    {
        Page = page;
        Scale = scale;
        ReferenceScale = referenceScale;
        Rotation = rotation;
        Settings = settings;
        Tiles = tiles;
    }

    /// <summary>
    /// The page.
    /// </summary>
    public PdfPanelPage Page { get; }

    /// <summary>
    /// Scale the tiles are rasterized at.
    /// </summary>
    public float Scale { get; }

    /// <summary>
    /// Scale of a zoom of 100%.
    /// </summary>
    public float ReferenceScale { get; }

    /// <summary>
    /// Rotation of the page in degrees when the request was built.
    /// </summary>
    public int Rotation { get; }

    /// <summary>
    /// Settings the tiles of the page are rasterized with; without annotation states when the page's annotations were not
    /// loaded when the request was built.
    /// </summary>
    public PdfPageTileSettings Settings { get; }

    /// <summary>
    /// Tiles of the page to rasterize, in the order they are rasterized.
    /// </summary>
    public IReadOnlyList<ContentUpdateTile> Tiles { get; }

    /// <summary>
    /// Returns <see cref="Settings"/>, its missing annotation states created once the
    /// page's annotations are loaded.
    /// </summary>
    public PdfPageTileSettings ResolveSettings()
    {
        if (Settings.AnnotationStates != null)
        {
            return Settings;
        }

        PdfAnnotationStates? annotationStates = Page.CreateAnnotationStates(PdfPanelAnnotationKind.Static, Scale, ReferenceScale, Rotation);

        if (annotationStates == null)
        {
            return Settings;
        }
        else
        {
            return Settings.WithAnnotationStates(annotationStates);
        }
    }
}

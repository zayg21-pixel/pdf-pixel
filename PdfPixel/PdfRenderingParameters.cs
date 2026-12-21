namespace PdfPixel;

/// <summary>
/// Parameters for PDF page rendering, passed to <see cref="IPdfPage.Render"/> and propagated through
/// <see cref="Rendering.PdfGraphicsState"/> for the lifetime of a single page parse.
/// </summary>
public class PdfRenderingParameters
{
    /// <summary>
    /// When false, paths are neither rendered nor extracted.
    /// </summary>
    public bool ProcessPaths { get; set; } = true;

    /// <summary>
    /// When false, images are neither rendered nor extracted.
    /// </summary>
    public bool ProcessImages { get; set; } = true;

    /// <summary>
    /// When false, shadings are neither rendered nor extracted.
    /// </summary>
    public bool ProcessShadings { get; set; } = true;

    /// <summary>
    /// When false, text is neither rendered nor extracted.
    /// </summary>
    public bool ProcessText { get; set; } = true;

    /// <summary>
    /// When false, drawing commands of every processed content group are suppressed.
    /// </summary>
    public bool RenderContent { get; set; } = true;

    /// <summary>
    /// When true, an <see cref="Commands.IPdfContentCommand"/> is emitted for every painting operation of a processed
    /// content group and content scopes are resolved against the document structure tree.
    /// </summary>
    public bool ExtractContent { get; set; } = true;
}

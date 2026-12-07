namespace PdfPixel.Snap;

/// <summary>
/// The <see cref="Memory.PdfMemoryPool"/> categories Snap rents in, 32 to 63.
/// </summary>
public enum PdfSnapMemoryCategory
{
    /// <summary>
    /// No Snap category.
    /// </summary>
    None = 0,

    /// <summary>
    /// A surface's root result, kept as long as the surface.
    /// </summary>
    Root = 32,

    /// <summary>
    /// Group, knockout text, soft mask and tiling window layers with their shape, alpha and backdrop planes.
    /// </summary>
    Layers = 33,

    /// <summary>
    /// Soft mask values held by the graphics state.
    /// </summary>
    SoftMasks = 34,

    /// <summary>
    /// Image reader rows, row source rings and row processing buffers.
    /// </summary>
    ImageRows = 35,

    /// <summary>
    /// Tiling window planes.
    /// </summary>
    TilingWindows = 36,

    /// <summary>
    /// Gradient ramps, mesh colors and positions, and function shading grids, held while the shading is drawn.
    /// </summary>
    Shadings = 37,

    /// <summary>
    /// Edge lists, rasterizer rows and clip rows, held while a shape is rasterized.
    /// </summary>
    Rasterization = 38,

    /// <summary>
    /// Glyph stencils kept by the <see cref="PdfSnapCache"/>.
    /// </summary>
    GlyphStencils = 39
}

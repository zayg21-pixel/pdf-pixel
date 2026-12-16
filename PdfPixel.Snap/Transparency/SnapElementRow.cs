using PdfPixel.Snap.Painting;
using PdfPixel.Snap.Rasterization;

namespace PdfPixel.Snap.Transparency;

/// <summary>
/// One row of an element composited into a <see cref="SnapLayer"/>: the runs of its coverage and, per pixel from the
/// coverage's <see cref="SnapCoverageRow.Start"/>, its color, shape, alpha and mask, read over the runs only.
/// </summary>
internal readonly ref struct SnapElementRow
{
    public SnapElementRow(in SnapCoverageRow coverage, in SnapRowValues color, in SnapRowValues shape, in SnapRowValues alpha, in SnapRowValues mask)
    {
        Coverage = coverage;
        Color = color;
        Shape = shape;
        Alpha = alpha;
        Mask = mask;
    }

    public SnapCoverageRow Coverage { get; }

    /// <summary>
    /// Gets Cs in the layer's blending space, not premultiplied.
    /// </summary>
    public SnapRowValues Color { get; }

    /// <summary>
    /// Gets the element's own shape, coverage excluded.
    /// </summary>
    public SnapRowValues Shape { get; }

    /// <summary>
    /// Gets the element's own alpha, coverage, mask and constant alpha excluded.
    /// </summary>
    public SnapRowValues Alpha { get; }

    /// <summary>
    /// Gets the soft mask or an image's own mask.
    /// </summary>
    public SnapRowValues Mask { get; }
}

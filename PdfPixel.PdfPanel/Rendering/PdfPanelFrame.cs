using PdfPixel.Geometry;
using System.Collections.Generic;

namespace PdfPixel.PdfPanel.Rendering;

/// <summary>
/// Layout of the panel at a render: its size, its scale and the visible pages.
/// </summary>
public sealed class PdfPanelFrame
{
    internal PdfPanelFrame(PdfPanelContext context, PdfPanelPage[] visiblePages)
    {
        PanelSize = new PdfSize(context.PanelWidth, context.PanelHeight);
        Scale = context.Scale;
        ReferenceScale = context.ReferenceScale;

        var framePages = new PdfPanelFramePage[visiblePages.Length];

        for (int pageIndex = 0; pageIndex < visiblePages.Length; pageIndex++)
        {
            PdfPanelPage page = visiblePages[pageIndex];
            PdfPoint offset = new(
                (page.Offset.X - context.HorizontalOffset) / Scale,
                (page.Offset.Y - context.VerticalOffset) / Scale);
            framePages[pageIndex] = new PdfPanelFramePage(this, page, offset);
        }

        Pages = framePages;
    }

    /// <summary>
    /// Width and height of the panel in device pixels.
    /// </summary>
    public PdfSize PanelSize { get; }

    /// <summary>
    /// Scale the pages are displayed at (<see cref="PdfPanelContext.Scale"/>).
    /// </summary>
    public float Scale { get; }

    /// <summary>
    /// Scale at which the pages are displayed at a zoom of 100% (<see cref="PdfPanelContext.ReferenceScale"/>).
    /// </summary>
    public float ReferenceScale { get; }

    /// <summary>
    /// Pages visible in the panel, in render order.
    /// </summary>
    public IReadOnlyList<PdfPanelFramePage> Pages { get; }
}

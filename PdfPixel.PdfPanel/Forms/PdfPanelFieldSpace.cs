using PdfPixel.Geometry;
using PdfPixel.PdfPanel.Annotations;
using PdfPixel.PdfPanel.Input;
using PdfPixel.PdfPanel.Rendering;

namespace PdfPixel.PdfPanel.Forms;

/// <summary>
/// The space the field of a widget is drawn upright in, whose y axis points up, at the current zoom and rotation. It is the
/// one place where the positions and distances of the panel are converted for a field.
/// </summary>
internal sealed class PdfPanelFieldSpace
{
    private readonly PdfPanelContext _context;

    /// <summary>
    /// Initializes the space of the field of <paramref name="widget"/>.
    /// </summary>
    public PdfPanelFieldSpace(PdfPanelContext context, PdfAnnotationPopup widget)
    {
        _context = context;
        Widget = widget;
    }

    /// <summary>
    /// Widget of the field.
    /// </summary>
    public PdfAnnotationPopup Widget { get; }

    /// <summary>
    /// Transformation from this space to page space.
    /// </summary>
    public PdfMatrix ToPageMatrix => Widget.GetUprightToPageMatrix(_context.Scale, _context.ReferenceScale);

    /// <summary>
    /// One point at a zoom of 100%, for what has the same size on screen at every zoom.
    /// </summary>
    public float Unit => GetDistance(_context.ReferenceScale);

    /// <summary>
    /// Returns <paramref name="panelDistance"/>, in panel pixels, as a distance in this space.
    /// </summary>
    public float GetDistance(float panelDistance) => panelDistance / (_context.Scale * ToPageMatrix.GetAxisLengths().Height);

    /// <summary>
    /// Returns <paramref name="position"/> in this space, also outside of the page, where a drag can lead, or
    /// <see langword="null"/> while the page of the widget is not visible.
    /// </summary>
    public PdfPoint? GetPoint(in PdfPanelPointerPosition position)
    {
        PdfPanelFramePage? page = FindFramePage();

        if (page == null)
        {
            return null;
        }

        return ToPageMatrix.PostConcat(page.Value.ContentToPanel).Invert().MapPoint(position.PanelPosition);
    }

    /// <summary>
    /// Returns the page of the widget as the panel shows it now, or <see langword="null"/> while it is not visible.
    /// </summary>
    public PdfPanelFramePage? FindFramePage()
    {
        PdfPanelFrame frame = new(_context);

        foreach (PdfPanelFramePage page in frame.Pages)
        {
            if (page.Page.PageNumber == Widget.PageAnnotation.Page.PageNumber)
            {
                return page;
            }
        }

        return null;
    }
}

using PdfPixel.Geometry;
using PdfPixel.Snap.Rasterization;
using System;

namespace PdfPixel.PdfPanel.Rendering;

/// <summary>
/// Visible page of a <see cref="PdfPanelFrame"/>. Its content coordinates start at the top-left corner of the
/// unrotated page.
/// </summary>
public readonly struct PdfPanelFramePage
{
    /// <summary>
    /// Height of a page over its width up to which a page that fits the width of the panel is requested whole.
    /// </summary>
    private const float MaximumWholePageRatio = 1.5f;

    /// <summary>
    /// Initializes a page of <paramref name="frame"/> whose top-left corner is at <paramref name="offset"/> from the
    /// panel's, before scaling.
    /// </summary>
    internal PdfPanelFramePage(PdfPanelFrame frame, PdfPanelPage page, in PdfPoint offset)
    {
        Page = page;
        Frame = frame;
        Rotation = page.Rotation;
        ContentToPanel = CreateContentToPanel(page, offset, frame.Scale);
        PanelBounds = PdfSnapGrid.SnapToDevicePixels(ContentToPanel.MapRect(PdfRectangle.FromLocationAndSize(0, 0, page.Size.Width, page.Size.Height)));
    }

    /// <summary>
    /// Gets the frame the page belongs to.
    /// </summary>
    public PdfPanelFrame Frame { get; }

    /// <summary>
    /// Gets the page shown.
    /// </summary>
    public PdfPanelPage Page { get; }

    /// <summary>
    /// Gets the matrix that maps content coordinates to panel pixels.
    /// </summary>
    public PdfMatrix ContentToPanel { get; }

    /// <summary>
    /// Gets the matrix that maps the page rotated by <see cref="Rotation"/>, with the origin at the top-left corner of
    /// the rotated page, to content coordinates.
    /// </summary>
    public PdfMatrix UprightToContent => GetContentToPage(Rotation).Invert();

    /// <summary>
    /// Gets the part of the page visible in the panel, in content coordinates.
    /// </summary>
    public PdfRectangle VisibleRegion
    {
        get
        {
            PdfRectangle pageBounds = PdfRectangle.FromLocationAndSize(0, 0, Page.Size.Width, Page.Size.Height);

            return PdfRectangle.Intersect(ContentToPanel.Invert().MapRect(VisibleBounds), pageBounds);
        }
    }

    /// <summary>
    /// Gets the clockwise rotation the page is shown at in degrees, normalized to 0-359. Changing the rotation of
    /// <see cref="Page"/> affects the next frame only.
    /// </summary>
    public int Rotation { get; }

    /// <summary>
    /// Gets the size of the page rotated by <see cref="Rotation"/>.
    /// </summary>
    public PdfSize RotatedSize => Page.GetRotatedSize(Rotation);

    /// <summary>
    /// Gets whether the content of the whole page is requested, its part outside the panel included, so that it needs no
    /// placeholder: the page fits the panel, or fits its width and is not much taller than wide.
    /// </summary>
    public bool IsRequestedWhole
    {
        get
        {
            PdfSize rotatedSize = RotatedSize;

            return PanelBounds.Width <= PdfSnapGrid.SnapToWholePixel(Frame.PanelSize.Width)
                && (PanelBounds.Height <= PdfSnapGrid.SnapToWholePixel(Frame.PanelSize.Height)
                    || rotatedSize.Height <= rotatedSize.Width * MaximumWholePageRatio);
        }
    }

    /// <summary>
    /// Gets the whole panel pixels the page is drawn on, those outside the panel included.
    /// </summary>
    internal PdfRectangle PanelBounds { get; }

    /// <summary>
    /// Gets the part of <see cref="PanelBounds"/> inside the panel, without area when the page is not visible.
    /// </summary>
    internal PdfRectangle VisibleBounds
        => PdfRectangle.Intersect(PanelBounds, PdfRectangle.FromLocationAndSize(0, 0, Frame.PanelSize.Width, Frame.PanelSize.Height));

    /// <summary>
    /// Gets the part of the page whose content is requested, in content coordinates: the whole page when
    /// <see cref="IsRequestedWhole"/>, otherwise <see cref="VisibleRegion"/>.
    /// </summary>
    internal PdfRectangle RequestedRegion
    {
        get
        {
            if (IsRequestedWhole)
            {
                return PdfRectangle.FromLocationAndSize(0, 0, Page.Size.Width, Page.Size.Height);
            }
            else
            {
                return VisibleRegion;
            }
        }
    }

    /// <summary>
    /// Returns the matrix that maps panel pixels to the page rotated by <paramref name="rotation"/> degrees, with the
    /// origin at the top-left corner of the rotated page.
    /// </summary>
    /// <param name="rotation">Clockwise rotation in degrees, a multiple of 90.</param>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when <paramref name="rotation"/> is not a multiple of 90.</exception>
    public PdfMatrix GetPanelToPage(int rotation)
    {
        int normalizedRotation = rotation % 360;

        if (normalizedRotation < 0)
        {
            normalizedRotation += 360;
        }

        if (normalizedRotation % 90 != 0)
        {
            throw new ArgumentOutOfRangeException(nameof(rotation));
        }

        return ContentToPanel.Invert().PostConcat(GetContentToPage(normalizedRotation));
    }

    private PdfMatrix GetContentToPage(int normalizedRotation)
    {
        PdfPoint rotationOffset = GetRotationOffset(Page, normalizedRotation);

        return PdfMatrix.CreateRotationDegrees(normalizedRotation)
            .PostConcat(PdfMatrix.CreateTranslation(rotationOffset.X, rotationOffset.Y));
    }

    private static PdfMatrix CreateContentToPanel(PdfPanelPage page, in PdfPoint offset, float scale)
    {
        PdfPoint rotationOffset = GetRotationOffset(page, page.Rotation);

        return PdfMatrix.CreateRotationDegrees(page.Rotation)
            .PostConcat(PdfMatrix.CreateScale(scale, scale))
            .PostConcat(PdfMatrix.CreateTranslation(
                PdfSnapGrid.SnapToWholePixel((offset.X + rotationOffset.X) * scale),
                PdfSnapGrid.SnapToWholePixel((offset.Y + rotationOffset.Y) * scale)));
    }

    /// <summary>
    /// Returns the translation that brings the top-left corner of the page, rotated around its origin, back to it.
    /// </summary>
    private static PdfPoint GetRotationOffset(PdfPanelPage page, int normalizedRotation)
    {
        PdfSize rotatedSize = page.GetRotatedSize(normalizedRotation);
        float rotationOffsetX = normalizedRotation switch { 90 or 180 => rotatedSize.Width, _ => 0f };
        float rotationOffsetY = normalizedRotation switch { 180 or 270 => rotatedSize.Height, _ => 0f };

        return new PdfPoint(rotationOffsetX, rotationOffsetY);
    }
}

using PdfPixel.Color.Paint;
using PdfPixel.Geometry;
using PdfPixel.Imaging;
using PdfPixel.Imaging.Decoding;
using PdfPixel.Snap.Imaging;
using PdfPixel.Snap.Painting;
using PdfPixel.Snap.Rasterization;

namespace PdfPixel.Snap;

public sealed partial class PdfSnapSurface
{
    // The image occupies the unit square of user space with its first row at the top.
    private static readonly PdfRectangle ImageFootprint = new(0, 0, 1, 1);

    // Maps the unit square, first row at the top, onto PDF image space, whose first row is at y = 1.
    private static readonly PdfMatrix ImageMatrix = PdfMatrix.Concat(PdfMatrix.CreateScale(1, -1), PdfMatrix.CreateTranslation(0, -1));

    /// <summary>
    /// Draws <paramref name="image"/> with <paramref name="paint"/>, masked as its <see cref="IPdfImage.MaskKind"/>
    /// says, over the unit square of user space, by the image rule of ISO 32000-2 10.7.4, averaging samples where a
    /// pixel covers more than one.
    /// </summary>
    private void DrawImage(IPdfImage image, PdfPaint paint)
    {
        if (IsEmpty)
        {
            return;
        }

        bool isStencil = image.MaskKind == PdfImageMaskKind.Stencil;
        PdfMatrix unitToDevice = _state.DeviceMatrix.PreConcat(ImageMatrix);
        PdfRectangle footprint = ImageFootprint;
        PdfIntegerRectangle bounds = PdfIntegerRectangle.Intersect(PdfSnapGrid.RoundOut(unitToDevice.MapRect(footprint)), GetDrawLimits());

        if (!bounds.HasArea)
        {
            return;
        }

        SnapImageArea area = GetImageArea(unitToDevice, footprint, bounds, byGlyphRule: isStencil && _state.Host.IsType3GlyphContent);

        if (!area.Visible.HasArea)
        {
            return;
        }

        SnapImageGeometry geometry = new(this, area.Footprint, bounds);

        try
        {
            if (isStencil)
            {
                using SnapImageStencil? stencil = CreateImageStencil(image, area);

                if (stencil != null)
                {
                    DrawWithPaint(new SnapImageStencilGeometry(this, stencil, bounds), paint);
                }
            }
            else
            {
                DrawColorImage(image, paint, geometry, area);
            }
        }
        finally
        {
            image.Decoder.ReleaseSamples();
            image.MaskImage?.Decoder.ReleaseSamples();
        }
    }

    /// <summary>
    /// Draws a color image over its footprint, or over its explicit stencil mask as its shape (ISO 32000-2 11.6.4.2).
    /// </summary>
    private void DrawColorImage(IPdfImage image, PdfPaint paint, in SnapImageGeometry geometry, in SnapImageArea area)
    {
        using SnapImagePainter? painter = CreateImagePainter(image, paint, area);

        if (painter == null)
        {
            // The image's color space paints nothing, or the tint in effect gives no color.
        }
        else if (image.MaskKind == PdfImageMaskKind.Mask && image.MaskImage != null)
        {
            DrawColorImageShape(image.MaskImage, area, geometry.Bounds, painter);
        }
        else
        {
            geometry.Draw(painter, GetDrawLimits());
        }
    }

    /// <summary>
    /// Draws a color image over its explicit stencil mask as its shape (ISO 32000-2 11.6.4.2).
    /// </summary>
    private void DrawColorImageShape(IPdfImage maskImage, in SnapImageArea area, in PdfIntegerRectangle bounds, SnapImagePainter painter)
    {
        using SnapImageStencil? shape = CreateImageStencil(maskImage, area);

        if (shape == null)
        {
            return;
        }

        new SnapImageStencilGeometry(this, shape, bounds).Draw(painter, GetDrawLimits());
    }

    private readonly struct SnapImageArea
    {
        public SnapImageArea(in PdfMatrix unitToDevice, in PdfIntegerRectangle visible, bool isAligned, in SnapImageFootprint footprint)
        {
            UnitToDevice = unitToDevice;
            Visible = visible;
            IsAligned = isAligned;
            Footprint = footprint;
        }

        public PdfMatrix UnitToDevice { get; }

        public PdfIntegerRectangle Visible { get; }

        public bool IsAligned { get; }

        public SnapImageFootprint Footprint { get; }
    }

    private readonly struct SnapImageGeometry : ISnapGeometry
    {
        private readonly PdfSnapSurface _surface;
        private readonly SnapImageFootprint _footprint;

        public SnapImageGeometry(PdfSnapSurface surface, in SnapImageFootprint footprint, in PdfIntegerRectangle bounds)
        {
            _surface = surface;
            _footprint = footprint;
            Bounds = bounds;
        }

        /// <inheritdoc />
        public PdfIntegerRectangle Bounds { get; }

        /// <inheritdoc />
        public PdfIntegerRectangle? WholePixels => _footprint.Pixels;

        /// <inheritdoc />
        public void Draw<TPainter>(TPainter painter, in PdfIntegerRectangle limits)
            where TPainter : ISnapRowPainter
        {
            if (_footprint.Pixels != null)
            {
                _surface.Draw(new SnapRectangleSource(_footprint.Pixels.Value, limits), painter);
            }
            else
            {
                SnapEdgeList edges = _surface.Rasterizer.StartOutline();
                _footprint.AddOutline(edges);
                _surface.Draw(new SnapOutlineSource(_surface.Rasterizer, edges, PdfPathFillType.Winding, _footprint.AreaCoverage, limits), painter);
            }
        }
    }
}

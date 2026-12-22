using Microsoft.Extensions.Logging;
using PdfPixel.Color.Paint;
using PdfPixel.Geometry;
using PdfPixel.Imaging;
using PdfPixel.Imaging.Decoding;
using PdfPixel.Imaging.Processing.Pipeline;
using PdfPixel.Snap.Imaging;
using PdfPixel.Snap.Painting;
using PdfPixel.Snap.Rasterization;
using System;

namespace PdfPixel.Snap;

public sealed partial class PdfSnapSurface
{
    // The image occupies the unit square of user space with its first row at the top.
    private static readonly PdfRectangle ImageFootprint = new(0, 0, 1, 1);

    // Maps the unit square, first row at the top, onto PDF image space, whose first row is at y = 1.
    private static readonly PdfMatrix ImageMatrix = PdfMatrix.Concat(PdfMatrix.CreateScale(1, -1), PdfMatrix.CreateTranslation(0, -1));

    /// <summary>
    /// Draws <paramref name="samples"/> over the unit square, its first row at the top, averaging samples where a pixel
    /// covers more than one; an alpha channel is the samples' soft mask.
    /// </summary>
    /// <param name="samples">
    /// Integer samples holding each component of the paint's color space once, in any order, and at most one alpha
    /// channel.
    /// </param>
    /// <param name="matrix">The matrix from the unit square to current user space.</param>
    /// <param name="paint">The paint whose color space the samples are in, composited with its alpha and blend mode.</param>
    /// <param name="interpolate">Whether the samples are interpolated where they are enlarged.</param>
    public void DrawImage(PdfImageSamples samples, in PdfMatrix matrix, PdfPaint paint, bool interpolate)
    {
        PdfImageSamplesDecoder decoder = new(samples, paint, interpolate);

        DrawImage(decoder, paint, matrix);
    }

    /// <summary>
    /// Draws the samples of <paramref name="decoder"/> over the unit square, its first row at the top, averaging samples
    /// where a pixel covers more than one.
    /// </summary>
    /// <param name="decoder">The decoder of the image, kept across draws to reuse its tiles.</param>
    /// <param name="paint">The paint the image is composited with.</param>
    /// <param name="matrix">The matrix from the unit square to current user space.</param>
    public void DrawImage(IPdfImageDecoder decoder, PdfPaint paint, in PdfMatrix matrix)
    {
        if (decoder == null)
        {
            throw new ArgumentNullException(nameof(decoder));
        }

        if (paint == null)
        {
            throw new ArgumentNullException(nameof(paint));
        }

        DrawImage(decoder, maskDecoder: null, paint, matrix);
    }

    /// <summary>
    /// Draws <paramref name="image"/> with <paramref name="paint"/>, masked by the image its <see cref="PdfImage.MaskKind"/>
    /// names, over the unit square of user space.
    /// </summary>
    private void DrawImage(PdfImage image, PdfPaint paint)
    {
        IPdfImageDecoder? decoder = image.Decoder;

        if (decoder == null)
        {
            _logger.LogWarning("An image whose encoding is not supported is skipped.");
            return;
        }

        DrawImage(decoder, image.MaskImage?.Decoder, paint, ImageMatrix);
    }

    /// <summary>
    /// Draws an image by the image rule of ISO 32000-2 10.7.4, averaging samples where a pixel covers more than one,
    /// over the unit square <paramref name="imageMatrix"/> maps to user space.
    /// </summary>
    private void DrawImage(IPdfImageDecoder decoder, IPdfImageDecoder? maskDecoder, PdfPaint paint, in PdfMatrix imageMatrix)
    {
        if (IsEmpty)
        {
            return;
        }

        PdfMatrix unitToDevice = _state.DeviceMatrix.PreConcat(imageMatrix);
        PdfRectangle footprint = ImageFootprint;
        PdfIntegerRectangle bounds = PdfIntegerRectangle.Intersect(PdfSnapGrid.RoundOut(unitToDevice.MapRect(footprint)), GetDrawLimits());

        if (!bounds.HasArea)
        {
            return;
        }

        SnapImageArea area = GetImageArea(unitToDevice, footprint, bounds, byGlyphRule: decoder.HasImageMask && _state.Host.IsType3GlyphContent);

        if (!area.Visible.HasArea)
        {
            return;
        }

        SnapImageGeometry geometry = new(this, area.Footprint, bounds);

        try
        {
            if (decoder.HasImageMask)
            {
                using SnapImageStencil? stencil = CreateImageStencil(decoder, area);

                if (stencil != null)
                {
                    DrawWithPaint(new SnapImageStencilGeometry(this, stencil, bounds), paint);
                }
            }
            else
            {
                DrawColorImage(decoder, maskDecoder, paint, geometry, area);
            }
        }
        finally
        {
            decoder.ReleaseSamples();
            maskDecoder?.ReleaseSamples();
        }
    }

    /// <summary>
    /// Draws a color image over its footprint, or over its explicit stencil mask as its shape (ISO 32000-2 11.6.4.2).
    /// </summary>
    private void DrawColorImage(IPdfImageDecoder decoder, IPdfImageDecoder? maskDecoder, PdfPaint paint, in SnapImageGeometry geometry, in SnapImageArea area)
    {
        using SnapImagePainter? painter = CreateImagePainter(decoder, maskDecoder, paint, area);

        if (painter == null)
        {
            // The image's color space paints nothing, or the tint in effect gives no color.
        }
        else if (decoder.MaskKind == PdfImageMaskKind.Mask && maskDecoder != null)
        {
            DrawColorImageShape(maskDecoder, area, geometry.Bounds, painter);
        }
        else
        {
            geometry.Draw(painter, GetDrawLimits());
        }
    }

    /// <summary>
    /// Draws a color image over its explicit stencil mask as its shape (ISO 32000-2 11.6.4.2).
    /// </summary>
    private void DrawColorImageShape(IPdfImageDecoder maskDecoder, in SnapImageArea area, in PdfIntegerRectangle bounds, SnapImagePainter painter)
    {
        using SnapImageStencil? shape = CreateImageStencil(maskDecoder, area);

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

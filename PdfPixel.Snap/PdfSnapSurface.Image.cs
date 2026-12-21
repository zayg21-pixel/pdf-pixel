using Microsoft.Extensions.Logging;
using PdfPixel.Color;
using PdfPixel.Color.ColorSpace;
using PdfPixel.Color.Icc;
using PdfPixel.Color.Paint;
using PdfPixel.Color.Transform;
using PdfPixel.Commands;
using PdfPixel.Geometry;
using PdfPixel.Imaging;
using PdfPixel.Imaging.Decoding;
using PdfPixel.Imaging.Processing;
using PdfPixel.Imaging.Processing.Pipeline;
using PdfPixel.Objects;
using PdfPixel.Snap.Color;
using PdfPixel.Snap.Imaging;
using PdfPixel.Snap.Painting;
using PdfPixel.Snap.Rasterization;
using System;
using System.Collections.Generic;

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

    /// <summary>
    /// Returns the painter of a color image, its soft mask or opacity channel as mask (ISO 32000-2 11.6.4.3) and color
    /// key as shape (11.6.4.2), or <see langword="null"/> when its color space paints nothing (8.6.6.4) or the tint in
    /// effect gives no color.
    /// </summary>
    private SnapImagePainter? CreateImagePainter(IPdfImageDecoder decoder, IPdfImageDecoder? maskDecoder, PdfPaint paint, in SnapImageArea area)
    {
        PdfImageMaskKind maskKind = decoder.MaskKind;
        PdfImageDecodeInfo decodeInfo = SelectImageSamples(decoder, area);
        PdfImageSampleInfo samples = decodeInfo.Samples;

        PdfColorSpaceConverter paintedColorSpace = samples.ColorSpace;

        if (_state.Host.TintPaint != null)
        {
            paintedColorSpace = _state.Host.TintPaint.ColorSpace;
        }

        // Under a tint the image is painted in the tint's color, which a tint in the Pattern color space does not give.
        if (IsNoneColorSpace(paintedColorSpace)
            || (_state.Host.TintPaint != null && !HasConvertibleColor(_state.Host.TintPaint)))
        {
            return null;
        }

        PdfColorSpaceConverter colorSpace = samples.ColorSpace;
        PdfRange[] decode = PdfImageSourceSteps.GetColorDecode(decoder.Decode, colorSpace, samples.ComponentCount, samples.BitsPerComponent);
        PdfPalette? palette = null;
        PdfPaint imagePaint = paint.WithColorSpace(colorSpace);

        if (colorSpace is PdfIndexedColorSpaceConverter indexed)
        {
            palette = indexed.Palette;
            imagePaint = paint.WithColorSpace(indexed.BaseColorSpace);
        }

        int[]? colorKey = null;

        if (maskKind == PdfImageMaskKind.ColorKey && decoder.ColorKeyMask?.Length == samples.ComponentCount * 2)
        {
            colorKey = decoder.ColorKeyMask;
        }

        PdfImageSourceSteps colorSteps = PdfImageSourceSteps.ForColors(samples, decode, colorKey, palette);
        SnapImagePlacement colors = CreatePlacement(decoder, readsAlpha: false, invertsSamples: false, samples, colorSteps, area);

        try
        {
            return CreateMaskedImagePainter(decoder, maskDecoder, paint, area, decodeInfo, decode, colorSteps, colors, palette, imagePaint);
        }
        catch
        {
            colors.Dispose();
            throw;
        }
    }

    /// <summary>
    /// Returns the painter of a color image whose colors are placed by <paramref name="colors"/>, creating the
    /// placement of its mask.
    /// </summary>
    private SnapImagePainter CreateMaskedImagePainter(
        IPdfImageDecoder decoder,
        IPdfImageDecoder? maskDecoder,
        PdfPaint paint,
        in SnapImageArea area,
        PdfImageDecodeInfo decodeInfo,
        PdfRange[] decode,
        PdfImageSourceSteps colorSteps,
        SnapImagePlacement colors,
        PdfPalette? palette,
        PdfPaint imagePaint)
    {
        PdfImageMaskKind maskKind = decoder.MaskKind;
        SnapImagePlacement? mask = null;
        PdfColor? matte = null;

        switch (maskKind)
        {
            case PdfImageMaskKind.SoftMask:
            {
                if (maskDecoder != null)
                {
                    PdfImageSampleInfo maskSamples = SelectImageSamples(maskDecoder, area).Samples;
                    PdfImageSourceSteps maskSteps = PdfImageSourceSteps.ForMask(maskSamples, PdfImageSourceSteps.GetMaskDecode(maskDecoder.Decode));

                    mask = CreatePlacement(maskDecoder, readsAlpha: false, invertsSamples: false, maskSamples, maskSteps, area);
                    matte = decoder.Matte;
                }

                break;
            }
            case PdfImageMaskKind.SoftMaskInData:
            case PdfImageMaskKind.PremultipliedSoftMaskInData:
            {
                PdfImageSampleInfo? alphaSamples = decodeInfo.Alpha;

                if (alphaSamples != null)
                {
                    mask = CreatePlacement(decoder, readsAlpha: true, invertsSamples: false, alphaSamples, PdfImageSourceSteps.ForMask(alphaSamples, PdfImageSourceSteps.GetMaskDecode(null)), area);

                    if (maskKind == PdfImageMaskKind.PremultipliedSoftMaskInData && palette == null)
                    {
                        matte = PdfImageSourceSteps.GetDecodedZero(decode);
                    }
                }

                break;
            }
        }

        PdfRange[]? componentRanges = null;

        if (mask == null || matte?.Components.Length != colorSteps.ComponentCount)
        {
            matte = null;
        }
        else
        {
            componentRanges = PdfImageSourceSteps.GetComponentRanges(imagePaint.ColorSpace, colorSteps.ComponentCount);
        }

        SnapColorConverter converter = GetTargetConverter(imagePaint);
        float[] paintColor = GetGroupColor();
        float paintAlpha = paint.Alpha;
        ulong keptComponents;

        if (_state.Host.TintPaint != null)
        {
            paintAlpha = ResolveColor(paint, paintColor);
            keptComponents = GetColorKeptComponents(paint);
        }
        else
        {
            keptComponents = GetKeptComponents(imagePaint, converter);
        }

        return new SnapImagePainter(
            this,
            colors,
            colorSteps.ComponentCount,
            mask,
            matte,
            componentRanges,
            converter,
            paint,
            paintColor,
            paintAlpha,
            _state.Host.TintPaint != null,
            keptComponents,
            area.Visible.Width);
    }

    /// <summary>
    /// Returns where an image lands. By the image rule, the same for color images and stencil masks: the whole pixels of
    /// an image along the device axes, quarter turns included, and the outline by pixel centers of any other. By the
    /// glyph rule: every pixel its exact outline touches.
    /// </summary>
    private SnapImageArea GetImageArea(in PdfMatrix unitToDevice, in PdfRectangle footprint, in PdfIntegerRectangle bounds, bool byGlyphRule)
    {
        PdfIntegerRectangle? pixels = PdfSnapGrid.GetImagePixels(footprint, unitToDevice);

        if (byGlyphRule)
        {
            SnapImageFootprint glyphFootprint = SnapImageFootprint.CreateGlyphFootprint(footprint, unitToDevice, _executionContext.Parameters.Antialias);

            return new SnapImageArea(unitToDevice, bounds, PdfSnapGrid.IsUnturned(unitToDevice), glyphFootprint);
        }
        else if (pixels != null && PdfSnapGrid.IsUnturned(unitToDevice))
        {
            SnapImageFootprint imageFootprint = new(pixels, footprint, unitToDevice);

            return new SnapImageArea(unitToDevice, PdfIntegerRectangle.Intersect(pixels.Value, GetDrawLimits()), isAligned: true, imageFootprint);
        }
        else
        {
            SnapImageFootprint imageFootprint = new(pixels, footprint, unitToDevice);

            return new SnapImageArea(unitToDevice, bounds, isAligned: false, imageFootprint);
        }
    }

    /// <summary>
    /// Selects the decoder's samples for the image's whole footprint, decoding and caching what the visible region
    /// reaches.
    /// </summary>
    private PdfImageDecodeInfo SelectImageSamples(IPdfImageDecoder decoder, in SnapImageArea area)
    {
        PdfMatrix unitToDevice = area.UnitToDevice;
        PdfIntegerRectangle? alignedPixels = null;
        PdfIntegerSize targetSize;
        PdfRectangle? region = null;

        if (area.IsAligned)
        {
            alignedPixels = area.Footprint.Pixels;
        }

        if (alignedPixels != null)
        {
            targetSize = new PdfIntegerSize(alignedPixels.Value.Width, alignedPixels.Value.Height);
        }
        else
        {
            targetSize = PdfSnapGrid.GetResizedSize(unitToDevice);
        }

        if (_state.VisibleRegion != null)
        {
            region = unitToDevice.Invert().MapRect(_state.VisibleRegion.Value);
        }

        return decoder.SelectSamples(targetSize, region, _executionContext.Parameters.ImageCacheParameters, _executionContext.ExecutionObserver);
    }

    private SnapImagePlacement CreatePlacement(
        IPdfImageDecoder decoder,
        bool readsAlpha,
        bool invertsSamples,
        PdfImageSampleInfo samples,
        PdfImageSourceSteps sourceSteps,
        in SnapImageArea area)
    {
        PdfIntegerSize sampleSize = samples.Size;
        SnapImageGrid grid;

        if (area.IsAligned)
        {
            grid = PdfSnapGrid.GetAlignedImageGrid(sampleSize, area.Visible, area.UnitToDevice);
        }
        else
        {
            grid = PdfSnapGrid.GetResizedImageGrid(sampleSize, area.Visible, area.UnitToDevice);
        }

        int gridHeight = grid.Vertical.DestinationCount;
        PdfImageOutputRows outputRows = sourceSteps.CreateOutputRows(
            decoder,
            readsAlpha,
            invertsSamples,
            grid.Horizontal,
            grid.Vertical,
            SnapImagePlacement.GetKeptRowCount(grid.DeviceToGrid, area.Visible, gridHeight),
            _executionContext.ExecutionObserver,
            Scratch.MemoryPool,
            (int)PdfSnapMemoryCategory.ImageRows);

        try
        {
            return new SnapImagePlacement(outputRows,grid.DeviceToGrid, area.Visible, grid.Horizontal.DestinationCount, gridHeight);
        }
        catch
        {
            outputRows.Dispose();
            throw;
        }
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
                _surface.Draw(new SnapRectangleSource(_surface.Rasterizer, _footprint.Pixels.Value, limits), painter);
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

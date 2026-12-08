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

        DrawImage(decoder, maskDecoder: null, paint, source: null, matrix);
    }

    /// <summary>
    /// Draws <paramref name="image"/> with <paramref name="paint"/>, masked by the image its <see cref="PdfImage.MaskKind"/>
    /// names, over the unit square of user space.
    /// </summary>
    private void DrawImage(PdfImage image, PdfPaint paint, PdfGroupSource? source)
    {
        IPdfImageDecoder? decoder = image.Decoder;

        if (decoder == null)
        {
            ReportUnsupported(PdfCommandKind.DrawImage);
            return;
        }

        DrawImage(decoder, image.MaskImage?.Decoder, paint, source, ImageMatrix);
    }

    /// <summary>
    /// Draws an image by the image rule of ISO 32000-2 10.7.4, averaging samples where a pixel covers more than one,
    /// over the unit square <paramref name="imageMatrix"/> maps to user space.
    /// </summary>
    private void DrawImage(IPdfImageDecoder decoder, IPdfImageDecoder? maskDecoder, PdfPaint paint, PdfGroupSource? source, in PdfMatrix imageMatrix)
    {
        if (IsEmpty)
        {
            return;
        }

        PrepareTextObjectDraw(paint);

        PdfMatrix unitToDevice = _state.DeviceMatrix.PreConcat(imageMatrix);
        PdfRectangle footprint = ImageFootprint;
        PdfIntegerRectangle bounds = PdfIntegerRectangle.Intersect(PdfSnapGrid.RoundOut(unitToDevice.MapRect(footprint)), GetDrawLimits());

        if (bounds.Width <= 0 || bounds.Height <= 0)
        {
            return;
        }

        SnapImageArea area = GetImageArea(unitToDevice, footprint, bounds);

        if (area.Visible.Width <= 0 || area.Visible.Height <= 0)
        {
            return;
        }

        SnapImageGeometry geometry = new(this, area.Footprint);

        try
        {
            if (decoder.HasImageMask)
            {
                using SnapImageStencil? stencil = CreateImageStencil(decoder, area);

                if (stencil != null)
                {
                    DrawWithPaint(new SnapImageStencilGeometry(this, stencil), bounds, paint, source);
                }
            }
            else
            {
                DrawColorImage(decoder, maskDecoder, paint, geometry, area);
            }
        }
        finally
        {
            PdfCommandExecutionParameters parameters = _executionContext.Parameters;

            decoder.ReleaseTiles(parameters.ImageCacheParameters);
            maskDecoder?.ReleaseTiles(parameters.ImageCacheParameters);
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
            // The image's color space paints nothing.
        }
        else if (decoder.MaskKind == PdfImageMaskKind.Mask && maskDecoder != null)
        {
            DrawColorImageShape(maskDecoder, area, painter);
        }
        else
        {
            geometry.Draw(painter);
        }
    }

    /// <summary>
    /// Draws a color image over its explicit stencil mask as its shape (ISO 32000-2 11.6.4.2).
    /// </summary>
    private void DrawColorImageShape(IPdfImageDecoder maskDecoder, in SnapImageArea area, SnapImagePainter painter)
    {
        using SnapImageStencil? shape = CreateImageStencil(maskDecoder, area);

        if (shape == null)
        {
            return;
        }

        new SnapImageStencilGeometry(this, shape).Draw(painter);
    }

    /// <summary>
    /// Returns the painter of a color image, its soft mask or opacity channel as mask (ISO 32000-2 11.6.4.3) and color
    /// key as shape (11.6.4.2), or <see langword="null"/> when its color space paints nothing (8.6.6.4).
    /// </summary>
    private SnapImagePainter? CreateImagePainter(IPdfImageDecoder decoder, IPdfImageDecoder? maskDecoder, PdfPaint paint, in SnapImageArea area)
    {
        PdfImageMaskKind maskKind = decoder.MaskKind;
        PdfImageDecodeInfo decodeInfo = SelectImageTiles(decoder, area);
        PdfImageSampleInfo samples = decodeInfo.Samples;

        PdfColorSpaceConverter paintedColorSpace = samples.ColorSpace;

        if (_state.TintPaint != null)
        {
            paintedColorSpace = _state.TintPaint.ColorSpace;
        }

        if (paintedColorSpace.PaintsNothing)
        {
            return null;
        }

        PdfPaint samplesPaint = paint.WithColorSpace(samples.ColorSpace, paint.DeviceColorMapping);
        PdfColorSpaceConverter colorSpace = samplesPaint.DeviceColorMapping.Map(samplesPaint.ColorSpace);
        PdfRange[] decode = PdfImageSourceSteps.GetColorDecode(decoder.Decode, colorSpace, samples.ComponentCount, samples.BitsPerComponent);
        PdfPalette? palette = null;
        PdfPaint imagePaint = samplesPaint;

        if (colorSpace is PdfIndexedColorSpaceConverter indexed)
        {
            palette = indexed.Palette;
            imagePaint = paint.WithColorSpace(indexed.BaseColorSpace, paint.DeviceColorMapping);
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
        float[]? matte = null;

        switch (maskKind)
        {
            case PdfImageMaskKind.SoftMask:
            {
                if (maskDecoder != null)
                {
                    PdfImageSampleInfo maskSamples = SelectImageTiles(maskDecoder, area).Samples;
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

        if (mask == null || matte?.Length != colorSteps.ComponentCount)
        {
            matte = null;
        }
        else
        {
            PdfColorSpaceConverter componentColorSpace = imagePaint.DeviceColorMapping.Map(imagePaint.ColorSpace);
            componentRanges = PdfImageSourceSteps.GetComponentRanges(componentColorSpace, colorSteps.ComponentCount);
        }

        SnapColorConverter converter = _state.Target.GetConverter(imagePaint);
        float[] paintColor = GetGroupColor();
        float paintAlpha = ResolveColor(paint, paintColor);
        ulong keptComponents;

        if (_state.TintPaint != null)
        {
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
            _state.TintPaint != null,
            keptComponents,
            area.Visible.Width);
    }

    /// <summary>
    /// Returns where an image lands, by one rule for color images and stencil masks: the whole pixels of an image along
    /// the device axes, quarter turns included, and the outline by pixel centers of any other.
    /// </summary>
    private SnapImageArea GetImageArea(in PdfMatrix unitToDevice, in PdfRectangle footprint, in PdfIntegerRectangle bounds)
    {
        PdfIntegerRectangle? pixels = PdfSnapGrid.GetImagePixels(footprint, unitToDevice);
        SnapImageFootprint imageFootprint = new(pixels, footprint, unitToDevice);

        if (pixels != null && PdfSnapGrid.IsUnturned(unitToDevice))
        {
            return new SnapImageArea(unitToDevice, PdfIntegerRectangle.Intersect(pixels.Value, GetDrawLimits()), isAligned: true, imageFootprint);
        }
        else
        {
            return new SnapImageArea(unitToDevice, bounds, isAligned: false, imageFootprint);
        }
    }

    /// <summary>
    /// Selects the decoder's tiles for the image's whole footprint, prefetching what the visible region reaches.
    /// </summary>
    private PdfImageDecodeInfo SelectImageTiles(IPdfImageDecoder decoder, in SnapImageArea area)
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

        return decoder.SelectTiles(targetSize, region, _executionContext.Parameters.ImageTileSize, _executionContext.ExecutionObserver);
    }

    private SnapImagePlacement CreatePlacement(
        IPdfImageDecoder decoder,
        bool readsAlpha,
        bool invertsSamples,
        PdfImageSampleInfo samples,
        PdfImageSourceSteps sourceSteps,
        in SnapImageArea area)
    {
        PdfIntegerSize sampleSize = samples.Grid.ImageSize;
        PdfMatrix unitToDevice = area.UnitToDevice;
        PdfIntegerRectangle visible = area.Visible;
        IPdfExecutionObserver observer = _executionContext.ExecutionObserver;
        var memoryCategory = (int)PdfSnapMemoryCategory.ImageRows;

        if (area.IsAligned)
        {
            PdfImageRowAxisMapping horizontal = PdfSnapGrid.GetImageColumnMapping(sampleSize.Width, visible, unitToDevice);
            PdfImageRowAxisMapping vertical = PdfSnapGrid.GetImageRowMapping(sampleSize.Height, visible, unitToDevice);
            bool mirrors = unitToDevice.ScaleX < 0;
            bool readsBottomUp = unitToDevice.ScaleY < 0;
            PdfImageRowSource rowSource = sourceSteps.CreateRowSource(
                decoder,
                readsAlpha,
                invertsSamples,
                horizontal,
                vertical,
                readsBottomUp,
                mirrors,
                keptRowCount: 1,
                observer,
                Scratch.MemoryPool,
                memoryCategory);

            return new SnapAlignedImagePlacement(rowSource, visible);
        }
        else
        {
            SnapResizedImageGrid grid = PdfSnapGrid.GetResizedImageGrid(sampleSize, visible, unitToDevice);
            int bandRowCount = GetBandRowCount(grid.DeviceToResized, visible.Width, grid.Vertical.DestinationCount);
            PdfImageRowSource rowSource = sourceSteps.CreateRowSource(
                decoder,
                readsAlpha,
                invertsSamples,
                grid.Horizontal,
                grid.Vertical,
                grid.ReadsBottomUp,
                mirrors: false,
                bandRowCount,
                observer,
                Scratch.MemoryPool,
                memoryCategory);

            return new SnapTransformedImagePlacement(rowSource, grid.DeviceToResized, visible, grid.Horizontal.DestinationCount, grid.Vertical.DestinationCount);
        }
    }

    /// <summary>
    /// Returns how many resized rows a device row <paramref name="visibleWidth"/> pixels wide can cross under
    /// <paramref name="deviceToResized"/>, at most <paramref name="resizedHeight"/>.
    /// </summary>
    private static int GetBandRowCount(in PdfMatrix deviceToResized, int visibleWidth, int resizedHeight)
    {
        int crossedRows = (int)Math.Ceiling(Math.Abs(deviceToResized.SkewY) * visibleWidth) + 2;

        return Math.Max(1, Math.Min(resizedHeight, crossedRows));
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

        public SnapImageGeometry(PdfSnapSurface surface, in SnapImageFootprint footprint)
        {
            _surface = surface;
            _footprint = footprint;
        }

        /// <inheritdoc />
        public PdfIntegerRectangle? WholePixels => _footprint.Pixels;

        /// <inheritdoc />
        public void Draw<TPainter>(TPainter painter)
            where TPainter : ISnapRowPainter
        {
            if (_footprint.Pixels != null)
            {
                _surface.Draw(new SnapRectangleSource(_surface.Rasterizer, _footprint.Pixels.Value, _surface.GetDrawLimits()), painter);
            }
            else
            {
                SnapEdgeList edges = _surface.Rasterizer.StartOutline();
                _footprint.AddOutline(edges);
                _surface.Draw(new SnapOutlineSource(_surface.Rasterizer, edges, PdfPathFillType.Winding, areaCoverage: false, _surface.GetDrawLimits()), painter);
            }
        }
    }
}

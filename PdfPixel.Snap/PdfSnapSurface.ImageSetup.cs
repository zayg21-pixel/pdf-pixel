using PdfPixel.Color;
using PdfPixel.Color.ColorSpace;
using PdfPixel.Color.Paint;
using PdfPixel.Geometry;
using PdfPixel.Imaging;
using PdfPixel.Imaging.Decoding;
using PdfPixel.Imaging.Processing;
using PdfPixel.Imaging.Processing.Pipeline;
using PdfPixel.Objects;
using PdfPixel.Snap.Color;
using PdfPixel.Snap.Imaging;
using PdfPixel.Snap.Rasterization;

namespace PdfPixel.Snap;

public sealed partial class PdfSnapSurface
{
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

        bool paintsNothing = samples.ColorSpace.MarksNothing();

        if (_state.Host.TintPaint != null)
        {
            paintsNothing = PaintsNothing(_state.Host.TintPaint);
        }

        if (paintsNothing)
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
}

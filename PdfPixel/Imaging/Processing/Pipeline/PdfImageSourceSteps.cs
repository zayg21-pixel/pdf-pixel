using PdfPixel.Color.ColorSpace;
using PdfPixel.Color.Transform;
using PdfPixel.Geometry;
using PdfPixel.Imaging.Decoding;
using PdfPixel.Memory;
using PdfPixel.Objects;
using System;
using System.Collections.Generic;

namespace PdfPixel.Imaging.Processing.Pipeline;

/// <summary>
/// The row-processing steps of one image source, its colors, its mask or its stencil, around the resize to a
/// destination size: unpack, Decode, color key and palette lookup, and the rows they produce.
/// </summary>
public sealed class PdfImageSourceSteps
{
    private const int FloatBitsPerComponent = sizeof(float) * 8;

    private readonly PdfImageSampleInfo _samples;
    private readonly PdfRange[]? _decode;
    private readonly int[]? _colorKey;
    private readonly PdfPalette? _palette;

    private PdfImageSourceSteps(
        PdfImageSampleInfo samples,
        PdfRange[]? decode,
        int[]? colorKey,
        PdfPalette? palette,
        int componentCount,
        PdfImageSourceInterpolation interpolation)
    {
        _samples = samples;
        _decode = decode;
        _colorKey = colorKey;
        _palette = palette;
        ComponentCount = componentCount;
        Interpolation = interpolation;
    }

    /// <summary>
    /// Gets the number of color components of an output row: the palette's base components for an indexed image.
    /// </summary>
    public int ComponentCount { get; }

    /// <summary>
    /// Gets how the source is interpolated where it is enlarged.
    /// </summary>
    public PdfImageSourceInterpolation Interpolation { get; }

    /// <summary>
    /// Gets the channels of an output row: the components, plus the color key's shape when there is one.
    /// </summary>
    public int ChannelCount => ComponentCount + ((_colorKey != null) ? 1 : 0);

    /// <summary>
    /// Gets whether the source, without palette or color key, is resized by averaging its packed codes before
    /// Decode.
    /// </summary>
    public bool AveragesCodes => _palette == null && _colorKey == null;

    /// <summary>
    /// Gets the bits per component of the source's samples.
    /// </summary>
    public int BitsPerComponent => _samples.BitsPerComponent;

    /// <summary>
    /// Returns the steps of an image's colors: <paramref name="decode"/> applied to its codes, or to the palette's indices
    /// when there is a <paramref name="palette"/>, and the shape of its <paramref name="colorKey"/> as an extra channel
    /// when there is one. A 1-bit image is enlarged by area.
    /// </summary>
    public static PdfImageSourceSteps ForColors(PdfImageSampleInfo samples, PdfRange[] decode, int[]? colorKey, PdfPalette? palette)
    {
        if (samples == null)
        {
            throw new ArgumentNullException(nameof(samples));
        }

        if (decode == null)
        {
            throw new ArgumentNullException(nameof(decode));
        }

        int componentCount = (palette != null) ? palette.BaseColorSpace.Components : samples.ComponentCount;
        var interpolation = PdfImageSourceInterpolation.AsRequested;

        if (samples.BitsPerComponent == 1)
        {
            interpolation = PdfImageSourceInterpolation.ByArea;
        }

        return new PdfImageSourceSteps(samples, decode, colorKey, palette, componentCount, interpolation);
    }

    /// <summary>
    /// Returns the steps of a soft mask or an opacity channel, one component decoded by <paramref name="decode"/>.
    /// </summary>
    public static PdfImageSourceSteps ForMask(PdfImageSampleInfo samples, PdfRange[] decode)
    {
        if (samples == null)
        {
            throw new ArgumentNullException(nameof(samples));
        }

        if (decode == null)
        {
            throw new ArgumentNullException(nameof(decode));
        }

        return new PdfImageSourceSteps(samples, decode, null, null, 1, PdfImageSourceInterpolation.AsRequested);
    }

    /// <summary>
    /// Returns the steps of a stencil mask, its bits as coverage, never interpolated.
    /// </summary>
    public static PdfImageSourceSteps ForStencil(PdfImageSampleInfo samples)
    {
        if (samples == null)
        {
            throw new ArgumentNullException(nameof(samples));
        }

        return new PdfImageSourceSteps(samples, null, null, null, 1, PdfImageSourceInterpolation.Never);
    }

    /// <summary>
    /// Returns the steps of a stencil mask drawn by the glyph rule, its bits as coverage: by the area of each
    /// destination sample its painting samples cover when <paramref name="antialias"/> is set, otherwise by the sample
    /// under its center.
    /// </summary>
    public static PdfImageSourceSteps ForGlyphStencil(PdfImageSampleInfo samples, bool antialias)
    {
        if (samples == null)
        {
            throw new ArgumentNullException(nameof(samples));
        }

        var interpolation = PdfImageSourceInterpolation.ByPoint;

        if (antialias)
        {
            interpolation = PdfImageSourceInterpolation.ByCoveredArea;
        }

        return new PdfImageSourceSteps(samples, null, null, null, 1, interpolation);
    }

    /// <summary>
    /// Returns the image's /Decode when it has one per component, otherwise the default of ISO 32000-2 Table 88: the
    /// code range of an indexed image, the component ranges of its color space, or 0 to 1.
    /// </summary>
    public static PdfRange[] GetColorDecode(PdfRange[]? decode, PdfColorSpaceConverter colorSpace, int componentCount, int bitsPerComponent)
    {
        if (colorSpace == null)
        {
            throw new ArgumentNullException(nameof(colorSpace));
        }

        if (decode?.Length == componentCount)
        {
            return decode;
        }

        if (colorSpace is PdfIndexedColorSpaceConverter)
        {
            var indexDecode = new PdfRange[componentCount];
            indexDecode[0] = new PdfRange(0f, (1 << bitsPerComponent) - 1);
            return indexDecode;
        }

        return GetComponentRanges(colorSpace, componentCount);
    }

    /// <summary>
    /// Returns the range of each component of <paramref name="colorSpace"/>: its component ranges when it has one per
    /// component, otherwise 0 to 1.
    /// </summary>
    public static PdfRange[] GetComponentRanges(PdfColorSpaceConverter colorSpace, int componentCount)
    {
        if (colorSpace == null)
        {
            throw new ArgumentNullException(nameof(colorSpace));
        }

        var ranges = new PdfRange[componentCount];
        PdfRange[]? componentRanges = colorSpace.ComponentRanges;

        for (int componentIndex = 0; componentIndex < componentCount; componentIndex++)
        {
            if (componentRanges?.Length == componentCount)
            {
                ranges[componentIndex] = componentRanges[componentIndex];
            }
            else
            {
                ranges[componentIndex] = new PdfRange(0f, 1f);
            }
        }

        return ranges;
    }

    /// <summary>
    /// Returns the /Decode of a soft mask when it has one range, otherwise 0 to 1.
    /// </summary>
    public static PdfRange[] GetMaskDecode(PdfRange[]? decode)
    {
        if (decode?.Length == 1)
        {
            return decode;
        }

        return [new PdfRange(0f, 1f)];
    }

    /// <summary>
    /// Returns whether a stencil mask paints where the sample is zero (ISO 32000-2 8.9.6.2); a Decode of [1 0] swaps it.
    /// </summary>
    public static bool PaintsOnZero(PdfRange[]? decode) => decode == null || decode.Length < 1 || decode[0].Min < decode[0].Max;

    /// <summary>
    /// Returns what each component's code 0 decodes to: the matte of colors premultiplied with an opacity channel.
    /// </summary>
    public static float[] GetDecodedZero(PdfRange[] decode)
    {
        if (decode == null)
        {
            throw new ArgumentNullException(nameof(decode));
        }

        var values = new float[decode.Length];

        for (int component = 0; component < decode.Length; component++)
        {
            values[component] = decode[component].Min;
        }

        return values;
    }

    /// <summary>
    /// Returns the float output rows of the source read from <paramref name="decoder"/>, resized from its samples to
    /// the destination of <paramref name="horizontal"/> and <paramref name="vertical"/>: by box over the samples a
    /// destination pixel covers, interpolated where an axis grows by <see cref="Interpolation"/>, and only unpacked
    /// where both axes map one sample to one pixel.
    /// </summary>
    /// <param name="decoder">The decoder whose tiles are read.</param>
    /// <param name="readsAlpha">Whether the decoder's alpha tiles are read instead of its color tiles.</param>
    /// <param name="invertsSamples">Whether every sample bit is complemented.</param>
    /// <param name="horizontal">The mapping from the samples of a row to the destination columns.</param>
    /// <param name="vertical">The mapping from the sample rows to the destination rows.</param>
    /// <param name="keptRowCount">The number of output rows kept.</param>
    /// <param name="cacheParameters">When the decoded data of the image is cached.</param>
    /// <param name="observer">Observer notified as tiles are decoded, which can cancel it.</param>
    /// <param name="memoryPool">The pool the rows are rented from.</param>
    /// <param name="memoryCategory">The category the rows are rented in.</param>
    public PdfImageOutputRows CreateOutputRows(
        IPdfImageDecoder decoder,
        bool readsAlpha,
        bool invertsSamples,
        in PdfImageRowAxisMapping horizontal,
        in PdfImageRowAxisMapping vertical,
        int keptRowCount,
        PdfImageCacheParameters cacheParameters,
        IPdfExecutionObserver observer,
        PdfMemoryPool memoryPool,
        int memoryCategory)
    {
        if (decoder == null)
        {
            throw new ArgumentNullException(nameof(decoder));
        }

        (IPdfImageRowProcessingStep[] resizeSteps, PdfIntegerRectangle window) = CreateResize(decoder, horizontal, vertical);
        IPdfImageRowReader reader = decoder.CreateRowReader(readsAlpha, invertsSamples, _samples, window, cacheParameters, observer, memoryPool, memoryCategory);

        IPdfImageRowProcessingStep[] steps = CreateSteps(window.Width, resizeSteps);

        return new PdfImageOutputRows(
            reader,
            steps,
            ChannelCount,
            horizontal.DestinationCount,
            keptRowCount,
            memoryPool,
            memoryCategory);
    }

    /// <summary>
    /// Returns the steps resizing to the destination by <see cref="Interpolation"/>, on packed codes or on floats after a
    /// palette or color key, and the source window they read.
    /// </summary>
    private (IPdfImageRowProcessingStep[] Steps, PdfIntegerRectangle Window) CreateResize(
        IPdfImageDecoder decoder,
        in PdfImageRowAxisMapping horizontal,
        in PdfImageRowAxisMapping vertical)
    {
        switch (Interpolation)
        {
            case PdfImageSourceInterpolation.AsRequested:
                if (decoder.Interpolate)
                {
                    return CreateInterpolatedResize(PdfImageRowInterpolationMode.Linear, horizontal, vertical);
                }
                else
                {
                    return CreateUninterpolatedResize(horizontal, vertical);
                }

            case PdfImageSourceInterpolation.ByArea:
                return CreateInterpolatedResize(PdfImageRowInterpolationMode.Area, horizontal, vertical);

            case PdfImageSourceInterpolation.Never:
                return CreateUninterpolatedResize(horizontal, vertical);

            case PdfImageSourceInterpolation.ByCoveredArea:
                return CreateResampling(PdfImageRowInterpolationMode.Area, horizontal, vertical);

            case PdfImageSourceInterpolation.ByPoint:
                return CreateResampling(PdfImageRowInterpolationMode.Point, horizontal, vertical);

            default:
                throw new NotSupportedException($"Source interpolation {Interpolation} is not supported.");
        }
    }

    /// <summary>
    /// Returns the box resize followed by the interpolation by <paramref name="mode"/> of the axes that grow, which the
    /// box resize then keeps at their source samples; without an axis that grows, the resize without interpolation.
    /// </summary>
    private (IPdfImageRowProcessingStep[] Steps, PdfIntegerRectangle Window) CreateInterpolatedResize(
        PdfImageRowInterpolationMode mode,
        in PdfImageRowAxisMapping horizontal,
        in PdfImageRowAxisMapping vertical)
    {
        if (horizontal.Grows || vertical.Grows)
        {
            PdfImageRowAxisTaps columns = GetGrowingTaps(mode, horizontal);
            PdfImageRowAxisTaps rows = GetGrowingTaps(mode, vertical);
            PdfImageRowResizeStep box = CreateBoxResize(GetBoxMapping(horizontal, columns), GetBoxMapping(vertical, rows));
            PdfImageRowInterpolationStep interpolationStep = new(ChannelCount, columns, rows);

            return ([box, interpolationStep], box.SourceWindow);
        }
        else
        {
            return CreateUninterpolatedResize(horizontal, vertical);
        }
    }

    /// <summary>
    /// Returns the box resize; where both axes map one source sample to one destination sample there is nothing to
    /// resize: packed codes are only unpacked.
    /// </summary>
    private (IPdfImageRowProcessingStep[] Steps, PdfIntegerRectangle Window) CreateUninterpolatedResize(
        in PdfImageRowAxisMapping horizontal,
        in PdfImageRowAxisMapping vertical)
    {
        if (horizontal.IsOneToOne && vertical.IsOneToOne)
        {
            int left = horizontal.GetNearestSource(0);
            int top = vertical.GetNearestSource(0);
            PdfIntegerRectangle window = new(left, top, left + horizontal.DestinationCount, top + vertical.DestinationCount);

            if (AveragesCodes)
            {
                return ([new PdfImageRowUnpackStep(window.Width, ChannelCount, BitsPerComponent)], window);
            }
            else
            {
                return ([], window);
            }
        }
        else
        {
            PdfImageRowResizeStep box = CreateBoxResize(horizontal, vertical);

            return ([box], box.SourceWindow);
        }
    }

    /// <summary>
    /// Returns the steps resampling both axes by <paramref name="mode"/>, enlarged or shrunk, and the source window they
    /// read; packed codes are unpacked first.
    /// </summary>
    private (IPdfImageRowProcessingStep[] Steps, PdfIntegerRectangle Window) CreateResampling(
        PdfImageRowInterpolationMode mode,
        in PdfImageRowAxisMapping horizontal,
        in PdfImageRowAxisMapping vertical)
    {
        PdfImageRowAxisTaps columns = PdfImageRowAxisTaps.Create(mode, horizontal);
        PdfImageRowAxisTaps rows = PdfImageRowAxisTaps.Create(mode, vertical);
        PdfIntegerRectangle window = new(columns.InputRange.Start, rows.InputRange.Start, columns.InputRange.End, rows.InputRange.End);
        PdfImageRowInterpolationStep resampling = new(ChannelCount, columns, rows);

        if (AveragesCodes)
        {
            return ([new PdfImageRowUnpackStep(window.Width, ChannelCount, BitsPerComponent), resampling], window);
        }
        else
        {
            return ([resampling], window);
        }
    }

    /// <summary>
    /// Returns the taps of an axis interpolated by <paramref name="mode"/> where it grows; along one that does not, the
    /// box resize before the interpolation already writes its destination samples.
    /// </summary>
    private static PdfImageRowAxisTaps GetGrowingTaps(PdfImageRowInterpolationMode mode, in PdfImageRowAxisMapping mapping)
    {
        if (mapping.Grows)
        {
            return PdfImageRowAxisTaps.Create(mode, mapping);
        }
        else
        {
            return PdfImageRowAxisTaps.Kept(mapping.DestinationCount);
        }
    }

    /// <summary>
    /// Returns the mapping the box resize uses along an axis that is interpolated after it by <paramref name="taps"/>:
    /// the source samples the taps read where the axis grows, otherwise the axis as it is.
    /// </summary>
    private static PdfImageRowAxisMapping GetBoxMapping(in PdfImageRowAxisMapping mapping, PdfImageRowAxisTaps taps)
    {
        if (mapping.Grows)
        {
            return mapping.GetSourceSamplesMapping(taps.InputRange);
        }
        else
        {
            return mapping;
        }
    }

    private PdfImageRowResizeStep CreateBoxResize(in PdfImageRowAxisMapping horizontal, in PdfImageRowAxisMapping vertical)
    {
        if (AveragesCodes)
        {
            return new PdfImageRowResizeStep(ChannelCount, PdfImageSampleFormat.Integer, BitsPerComponent, horizontal, vertical);
        }
        else
        {
            return new PdfImageRowResizeStep(ChannelCount, PdfImageSampleFormat.Float, FloatBitsPerComponent, horizontal, vertical);
        }
    }

    private IPdfImageRowProcessingStep[] CreateSteps(int width, IPdfImageRowProcessingStep[] resizeSteps)
    {
        List<IPdfImageRowProcessingStep> steps = [];

        if (AveragesCodes)
        {
            steps.AddRange(resizeSteps);

            if (_decode != null && !IsUnitDecode(_decode))
            {
                steps.Add(new PdfImageRowDecodeStep(_decode, ChannelCount));
            }
        }
        else
        {
            AddUnpackedSteps(steps, width, resizeSteps);
        }

        return steps.ToArray();
    }

    /// <summary>
    /// Returns whether every range of <paramref name="decode"/> is 0 to 1, so that it maps samples onto themselves.
    /// </summary>
    private static bool IsUnitDecode(PdfRange[] decode)
    {
        foreach (PdfRange range in decode)
        {
            if (range.Min != 0f || range.Max != 1f)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// Adds the color key on raw codes, unpack and Decode or the palette lookup, and premultiplies by the key around
    /// the resize.
    /// </summary>
    private void AddUnpackedSteps(List<IPdfImageRowProcessingStep> steps, int width, IPdfImageRowProcessingStep[] resizeSteps)
    {
        int bitsPerComponent = _samples.BitsPerComponent;
        int componentCount = _samples.ComponentCount;
        bool hasColorKey = _colorKey != null;

        if (_colorKey != null)
        {
            steps.Add(new PdfImageRowColorKeyMaskStep(width, componentCount, bitsPerComponent, _colorKey));
        }

        if (_palette != null && _decode != null)
        {
            steps.Add(new PdfImageRowLookupStep(CreatePaletteSampler(_palette, _decode), width, bitsPerComponent, ComponentCount, hasColorKey));
        }
        else
        {
            steps.Add(new PdfImageRowUnpackStep(width, ChannelCount, bitsPerComponent));

            if (_decode != null && !IsUnitDecode(_decode))
            {
                steps.Add(new PdfImageRowDecodeStep(_decode, ChannelCount));
            }
        }

        if (hasColorKey)
        {
            steps.Add(new PdfImageRowPremultiplyStep(ComponentCount, PdfImageSampleFormat.Float, FloatBitsPerComponent));
        }

        steps.AddRange(resizeSteps);

        if (hasColorKey)
        {
            steps.Add(new PdfImageRowUnpremultiplyStep(ComponentCount, PdfImageSampleFormat.Float, FloatBitsPerComponent));
        }
    }

    private static PdfColorSampler CreatePaletteSampler(PdfPalette palette, PdfRange[] decode)
    {
        int baseComponentCount = palette.BaseColorSpace.Components;
        PdfChainedColorTransform baseIdentity = new(new ChainedColorTransform(), baseComponentCount, baseComponentCount);
        IPdfColorTransform[] transforms = [new PdfDecodeColorTransform(decode), new PdfPaletteColorTransform(palette, baseIdentity)];

        return new PdfColorSampler(transforms);
    }
}

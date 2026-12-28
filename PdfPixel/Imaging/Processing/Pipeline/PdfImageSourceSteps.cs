using PdfPixel.Color;
using PdfPixel.Color.ColorSpace;
using PdfPixel.Geometry;
using PdfPixel.Imaging.Decoding;
using PdfPixel.Memory;
using PdfPixel.Objects;
using System;
using System.Collections.Generic;

namespace PdfPixel.Imaging.Processing.Pipeline;

/// <summary>
/// The row-processing steps of one image source, its colors, its mask or its stencil, around the resize to a
/// destination size: the channels, color key and palette lookup on the codes, the resize to floats, and Decode, and the
/// rows they produce.
/// </summary>
public sealed class PdfImageSourceSteps
{
    private const int FloatBitsPerComponent = sizeof(float) * 8;
    private const int LookupBitsPerComponent = 8;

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
        CodeBitsPerComponent = (palette != null) ? LookupBitsPerComponent : samples.BitsPerComponent;
    }

    /// <summary>
    /// Gets the number of color components of an output row: the palette's base components for an indexed image.
    /// </summary>
    public int ComponentCount { get; }

    /// <summary>
    /// Gets how the source is resampled to its destination.
    /// </summary>
    public PdfImageSourceInterpolation Interpolation { get; }

    /// <summary>
    /// Gets the channels of an output row: the components, plus the color key's shape when there is one.
    /// </summary>
    public int ChannelCount => ComponentCount + ((_colorKey != null) ? 1 : 0);

    /// <summary>
    /// Gets the bits per component of the codes the resize reads: the palette's lookup values for an indexed image,
    /// otherwise the source's samples.
    /// </summary>
    public int CodeBitsPerComponent { get; }

    /// <summary>
    /// Returns the steps of an image's colors: <paramref name="decode"/> applied to its codes, or to the palette's indices
    /// when there is a <paramref name="palette"/>, and the shape of its <paramref name="colorKey"/> as an extra channel
    /// when there is one. A 1-bit image is enlarged by area, unless it asks for one mode enlarged or shrunk.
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
    /// Returns the steps of a stencil mask, its bits as coverage, never interpolated unless it asks for one mode enlarged
    /// or shrunk.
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
    /// Returns the fewest samples per axis <paramref name="image"/> is decoded with to be drawn at
    /// <paramref name="destinationSize"/>: all of them when it is resampled by <see cref="PdfImageInterpolation.Nearest"/>
    /// or <see cref="PdfImageInterpolation.Linear"/>, which read the samples themselves, not a reduced decode of them.
    /// </summary>
    public static PdfIntegerSize GetTargetSize(IPdfImage image, in PdfIntegerSize destinationSize)
    {
        if (image == null)
        {
            throw new ArgumentNullException(nameof(image));
        }

        switch (image.Interpolation)
        {
            case PdfImageInterpolation.Default:
            case PdfImageInterpolation.Smooth:
                return destinationSize;

            case PdfImageInterpolation.Nearest:
            case PdfImageInterpolation.Linear:
                return new PdfIntegerSize(image.Decoder.Width, image.Decoder.Height);

            default:
                throw new NotSupportedException($"Image interpolation {image.Interpolation} is not supported.");
        }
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
    public static PdfColor GetDecodedZero(PdfRange[] decode)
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

        return new PdfColor(values);
    }

    /// <summary>
    /// Returns the float output rows of the source, read from the samples the decoder of <paramref name="image"/>
    /// selected and resized to the destination of <paramref name="horizontal"/> and <paramref name="vertical"/>, as
    /// <see cref="Interpolation"/> and the image's own <see cref="IPdfImage.Interpolation"/> say.
    /// </summary>
    /// <param name="image">The image whose selected samples are read.</param>
    /// <param name="readsAlpha">Whether the selected alpha is read instead of the selected colors.</param>
    /// <param name="invertsSamples">Whether every sample bit is complemented.</param>
    /// <param name="horizontal">The mapping from the samples of a row to the destination columns.</param>
    /// <param name="vertical">The mapping from the sample rows to the destination rows.</param>
    /// <param name="keptRowCount">The number of output rows kept.</param>
    /// <param name="observer">Observer notified as tiles are decoded, which can cancel it.</param>
    /// <param name="memoryPool">The pool the rows are rented from.</param>
    /// <param name="memoryCategory">The category the rows are rented in.</param>
    public PdfImageOutputRows CreateOutputRows(
        IPdfImage image,
        bool readsAlpha,
        bool invertsSamples,
        in PdfImageRowAxisMapping horizontal,
        in PdfImageRowAxisMapping vertical,
        int keptRowCount,
        IPdfExecutionObserver observer,
        PdfMemoryPool memoryPool,
        int memoryCategory)
    {
        if (image == null)
        {
            throw new ArgumentNullException(nameof(image));
        }

        (IPdfImageRowProcessingStep[] resizeSteps, PdfIntegerRectangle window) = CreateResize(image, horizontal, vertical);
        IPdfImageRowReader reader = image.Decoder.CreateRowReader(readsAlpha, invertsSamples, window, observer, memoryPool, memoryCategory);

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
    /// Returns the steps resizing the packed codes to the destination by <see cref="Interpolation"/>, giving floats, and
    /// the source window they read.
    /// </summary>
    private (IPdfImageRowProcessingStep[] Steps, PdfIntegerRectangle Window) CreateResize(
        IPdfImage image,
        in PdfImageRowAxisMapping horizontal,
        in PdfImageRowAxisMapping vertical)
    {
        switch (Interpolation)
        {
            case PdfImageSourceInterpolation.AsRequested:
            case PdfImageSourceInterpolation.ByArea:
            case PdfImageSourceInterpolation.Never:
                return CreateImageResize(image.Interpolation, horizontal, vertical);

            case PdfImageSourceInterpolation.ByCoveredArea:
                return CreateResampling(PdfImageRowInterpolationMode.Area, horizontal, vertical);

            case PdfImageSourceInterpolation.ByPoint:
                return CreateResampling(PdfImageRowInterpolationMode.Point, horizontal, vertical);

            default:
                throw new NotSupportedException($"Source interpolation {Interpolation} is not supported.");
        }
    }

    /// <summary>
    /// Returns the resampling <paramref name="imageInterpolation"/> asks for by one mode, enlarged or shrunk, otherwise
    /// the resize averaging where an axis shrinks and choosing by <see cref="Interpolation"/> where it grows.
    /// </summary>
    private (IPdfImageRowProcessingStep[] Steps, PdfIntegerRectangle Window) CreateImageResize(
        PdfImageInterpolation imageInterpolation,
        in PdfImageRowAxisMapping horizontal,
        in PdfImageRowAxisMapping vertical)
    {
        switch (imageInterpolation)
        {
            case PdfImageInterpolation.Default:
            case PdfImageInterpolation.Smooth:
                if (Interpolation == PdfImageSourceInterpolation.ByArea)
                {
                    return CreateInterpolatedResize(PdfImageRowInterpolationMode.Area, horizontal, vertical);
                }
                else if (Interpolation == PdfImageSourceInterpolation.AsRequested && imageInterpolation == PdfImageInterpolation.Smooth)
                {
                    return CreateInterpolatedResize(PdfImageRowInterpolationMode.Linear, horizontal, vertical);
                }
                else
                {
                    return CreateUninterpolatedResize(horizontal, vertical);
                }

            case PdfImageInterpolation.Nearest:
                return CreateResampling(PdfImageRowInterpolationMode.Point, horizontal, vertical);

            case PdfImageInterpolation.Linear:
                return CreateResampling(PdfImageRowInterpolationMode.Linear, horizontal, vertical);

            default:
                throw new NotSupportedException($"Image interpolation {imageInterpolation} is not supported.");
        }
    }

    /// <summary>
    /// Returns the resampling by <paramref name="mode"/> where both axes grow, the box resize of the axis that does not
    /// followed by the interpolation of the one that does, or the resize without interpolation where none grows.
    /// </summary>
    private (IPdfImageRowProcessingStep[] Steps, PdfIntegerRectangle Window) CreateInterpolatedResize(
        PdfImageRowInterpolationMode mode,
        in PdfImageRowAxisMapping horizontal,
        in PdfImageRowAxisMapping vertical)
    {
        if (horizontal.Grows && vertical.Grows)
        {
            return CreateResampling(mode, horizontal, vertical);
        }
        else if (horizontal.Grows || vertical.Grows)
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

            return ([new PdfImageRowUnpackStep(window.Width, ChannelCount, CodeBitsPerComponent)], window);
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

        return ([new PdfImageRowUnpackStep(window.Width, ChannelCount, CodeBitsPerComponent), resampling], window);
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
        => new(ChannelCount, CodeBitsPerComponent, horizontal, vertical);

    /// <summary>
    /// Returns the steps of rows of <paramref name="width"/> samples: the components picked from the input channels, the
    /// color key and the palette lookup on the codes, <paramref name="resizeSteps"/> from the codes to floats, the color
    /// key's alpha divided out, then Decode, or the ranges of the palette's base color space.
    /// </summary>
    private IPdfImageRowProcessingStep[] CreateSteps(int width, IPdfImageRowProcessingStep[] resizeSteps)
    {
        List<IPdfImageRowProcessingStep> steps = [];
        bool hasColorKey = _colorKey != null;
        PdfRange[]? decode = _decode;

        if (_samples.Channels != null && !AreInputChannels(_samples.Channels, _samples.InputChannelCount))
        {
            steps.Add(new PdfImageRowChannelMapStep(_samples.InputChannelCount, _samples.Channels, PdfImageSampleFormat.Integer, _samples.BitsPerComponent));
        }

        if (_colorKey != null)
        {
            steps.Add(new PdfImageRowColorKeyMaskStep(width, _samples.ComponentCount, _samples.BitsPerComponent, _colorKey));
        }

        if (_palette != null && _decode != null)
        {
            steps.Add(new PdfImageRowLookupStep(_palette, _decode[0], width, _samples.BitsPerComponent, hasColorKey));
            decode = GetComponentRanges(_palette.BaseColorSpace, ComponentCount);
        }

        steps.AddRange(resizeSteps);

        if (hasColorKey)
        {
            steps.Add(new PdfImageRowUnpremultiplyStep(ComponentCount, PdfImageSampleFormat.Float, FloatBitsPerComponent));
        }

        if (decode != null && !IsUnitDecode(decode))
        {
            steps.Add(new PdfImageRowDecodeStep(decode, ChannelCount));
        }

        return steps.ToArray();
    }

    /// <summary>
    /// Returns whether <paramref name="channels"/> are all the input channels, in order.
    /// </summary>
    private static bool AreInputChannels(int[] channels, int inputChannelCount)
    {
        if (channels.Length != inputChannelCount)
        {
            return false;
        }

        for (int index = 0; index < channels.Length; index++)
        {
            if (channels[index] != index)
            {
                return false;
            }
        }

        return true;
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
}

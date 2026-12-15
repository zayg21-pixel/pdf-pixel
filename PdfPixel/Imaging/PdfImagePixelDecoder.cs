using PdfPixel.Color;
using PdfPixel.Color.ColorSpace;
using PdfPixel.Color.Transform;
using PdfPixel.Geometry;
using PdfPixel.Imaging.Decoding;
using PdfPixel.Imaging.Processing;
using PdfPixel.Imaging.Processing.Pipeline;
using PdfPixel.Memory;
using PdfPixel.Objects;
using System;

namespace PdfPixel.Imaging;

/// <summary>
/// Decodes a whole image into unpremultiplied 8-bit RGBA pixels, through the same image sources the renderer reads:
/// its colors converted into DeviceRGB, and its soft mask, opacity channel, stencil mask or color key as alpha.
/// </summary>
internal static class PdfImagePixelDecoder
{
    private const int RgbaChannelCount = 4;
    private const int RgbComponentCount = 3;

    private static readonly PdfImageChannel[] RgbaChannels =
    [
        PdfImageChannel.Component(0),
        PdfImageChannel.Component(1),
        PdfImageChannel.Component(2),
        PdfImageChannel.Alpha
    ];

    /// <summary>
    /// Returns the pixels of <paramref name="image"/> at the larger size of the image and its mask, reduced to fit
    /// within <see cref="PdfImageDecodingParameters.MaximumSize"/>, or <see langword="null"/> when its encoding is not
    /// supported. A stencil mask image is black, its stencil as alpha.
    /// </summary>
    public static PdfImageSamples? Decode(PdfImage image, PdfImageDecodingParameters parameters, IPdfExecutionObserver observer)
    {
        IPdfImageDecoder? decoder = image.Decoder;

        if (decoder == null)
        {
            return null;
        }

        PdfImage? maskImage = null;

        if (parameters.ApplyMask)
        {
            maskImage = image.MaskImage;
        }

        IPdfImageDecoder? maskDecoder = maskImage?.Decoder;
        PdfIntegerSize outputSize = GetOutputSize(image, maskImage, parameters.MaximumSize);
        PdfMemoryPool memoryPool = image.Document.MemoryPool;

        try
        {
            if (decoder.HasImageMask)
            {
                return DecodeStencil(decoder, outputSize, parameters.ImageTileSize, parameters.ImageCacheParameters, observer, memoryPool);
            }
            else
            {
                return DecodeColors(image, decoder, maskDecoder, parameters, outputSize, observer, memoryPool);
            }
        }
        finally
        {
            decoder.ReleaseTiles(parameters.ImageCacheParameters);
            maskDecoder?.ReleaseTiles(parameters.ImageCacheParameters);
        }
    }

    /// <summary>
    /// Returns the pixels of a stencil mask: black, the share of painting samples each pixel covers as alpha.
    /// </summary>
    private static PdfImageSamples DecodeStencil(
        IPdfImageDecoder decoder,
        in PdfIntegerSize outputSize,
        int tileSize,
        PdfImageCacheParameters cacheParameters,
        IPdfExecutionObserver observer,
        PdfMemoryPool memoryPool)
    {
        PdfImageSampleInfo samples = decoder.SelectTiles(outputSize, null, tileSize, observer).Samples;
        bool paintsOnZero = PdfImageSourceSteps.PaintsOnZero(decoder.Decode);
        PdfImageSamples pixels = new(outputSize.Width, outputSize.Height, PdfImageSampleFormat.Integer, 8, RgbaChannels, isPremultiplied: false);

        PdfImageSourceSteps stencilSteps = PdfImageSourceSteps.ForStencil(samples);
        using PdfImageOutputRows coverage = CreateOutputRows(stencilSteps, decoder, readsAlpha: false, invertsSamples: paintsOnZero, samples, outputSize, cacheParameters, observer, memoryPool);

        for (int y = 0; y < outputSize.Height; y++)
        {
            ReadOnlySpan<float> coverageRow = coverage.ReadOutputRow(y);
            Span<byte> pixelRow = pixels.GetRow(y);

            for (int x = 0; x < outputSize.Width; x++)
            {
                pixelRow[(x * RgbaChannelCount) + 3] = ToByte(coverageRow[x]);
            }
        }

        return pixels;
    }

    /// <summary>
    /// Returns the pixels of a color image.
    /// </summary>
    private static PdfImageSamples DecodeColors(
        PdfImage image,
        IPdfImageDecoder decoder,
        IPdfImageDecoder? maskDecoder,
        PdfImageDecodingParameters parameters,
        in PdfIntegerSize outputSize,
        IPdfExecutionObserver observer,
        PdfMemoryPool memoryPool)
    {
        PdfImageDecodeInfo decodeInfo = decoder.SelectTiles(outputSize, null, parameters.ImageTileSize, observer);
        PdfImageSampleInfo samples = decodeInfo.Samples;
        PdfColorSpaceConverter colorSpace = samples.ColorSpace;
        PdfColorSpaceConverter componentColorSpace = colorSpace;
        PdfRange[] decode = PdfImageSourceSteps.GetColorDecode(decoder.Decode, colorSpace, samples.ComponentCount, samples.BitsPerComponent);
        PdfPalette? palette = null;

        if (colorSpace is PdfIndexedColorSpaceConverter indexed)
        {
            palette = indexed.Palette;
            componentColorSpace = indexed.BaseColorSpace;
        }

        int[]? colorKey = null;

        if (parameters.ApplyMask && decoder.MaskKind == PdfImageMaskKind.ColorKey && decoder.ColorKeyMask?.Length == samples.ComponentCount * 2)
        {
            colorKey = decoder.ColorKeyMask;
        }

        PdfImageSourceSteps colorSteps = PdfImageSourceSteps.ForColors(samples, decode, colorKey, palette);
        PdfColorSampler sampler = CreateRgbSampler(componentColorSpace, parameters);

        using PdfImageOutputRows colors = CreateOutputRows(colorSteps, decoder, readsAlpha: false, invertsSamples: false, samples, outputSize, parameters.ImageCacheParameters, observer, memoryPool);
        (PdfImageOutputRows? mask, float[]? matte) = CreateMask(decoder, maskDecoder, decodeInfo, decode, palette, parameters, outputSize, observer, memoryPool);

        try
        {
            PdfRange[]? componentRanges = null;

            if (mask == null || matte?.Length != colorSteps.ComponentCount)
            {
                matte = null;
            }
            else
            {
                componentRanges = PdfImageSourceSteps.GetComponentRanges(componentColorSpace, colorSteps.ComponentCount);
            }

            return ConvertPixels(colors, colorSteps, colorKey != null, mask, matte, componentRanges, sampler, outputSize);
        }
        finally
        {
            mask?.Dispose();
        }
    }

    /// <summary>
    /// Returns the source of the image's alpha by its mask kind, when masks are applied: its soft mask with its matte,
    /// its opacity channel, premultiplied by the decoded zero unless it is indexed, or its stencil mask's coverage.
    /// </summary>
    private static (PdfImageOutputRows? Mask, float[]? Matte) CreateMask(
        IPdfImageDecoder decoder,
        IPdfImageDecoder? maskDecoder,
        PdfImageDecodeInfo decodeInfo,
        PdfRange[] decode,
        PdfPalette? palette,
        PdfImageDecodingParameters parameters,
        in PdfIntegerSize outputSize,
        IPdfExecutionObserver observer,
        PdfMemoryPool memoryPool)
    {
        if (!parameters.ApplyMask)
        {
            return (null, null);
        }

        PdfImageMaskKind maskKind = decoder.MaskKind;

        switch (maskKind)
        {
            case PdfImageMaskKind.SoftMask when maskDecoder != null:
            {
                PdfImageSampleInfo maskSamples = maskDecoder.SelectTiles(outputSize, null, parameters.ImageTileSize, observer).Samples;
                PdfImageSourceSteps maskSteps = PdfImageSourceSteps.ForMask(maskSamples, PdfImageSourceSteps.GetMaskDecode(maskDecoder.Decode));

                PdfImageOutputRows mask = CreateOutputRows(
                    maskSteps,
                    maskDecoder,
                    readsAlpha: false,
                    invertsSamples: false,
                    maskSamples,
                    outputSize,
                    parameters.ImageCacheParameters,
                    observer,
                    memoryPool);

                return (mask, decoder.Matte);
            }
            case PdfImageMaskKind.SoftMaskInData when decodeInfo.Alpha != null:
            case PdfImageMaskKind.PremultipliedSoftMaskInData when decodeInfo.Alpha != null:
            {
                PdfImageSampleInfo alphaSamples = decodeInfo.Alpha;
                PdfImageSourceSteps alphaSteps = PdfImageSourceSteps.ForMask(alphaSamples, PdfImageSourceSteps.GetMaskDecode(null));
                PdfImageOutputRows alpha = CreateOutputRows(
                    alphaSteps,
                    decoder,
                    readsAlpha: true,
                    invertsSamples: false,
                    alphaSamples,
                    outputSize,
                    parameters.ImageCacheParameters,
                    observer,
                    memoryPool);
                float[]? matte = null;

                if (maskKind == PdfImageMaskKind.PremultipliedSoftMaskInData && palette == null)
                {
                    matte = PdfImageSourceSteps.GetDecodedZero(decode);
                }

                return (alpha, matte);
            }
            case PdfImageMaskKind.Mask when maskDecoder != null:
            {
                PdfImageSampleInfo maskSamples = maskDecoder.SelectTiles(outputSize, null, parameters.ImageTileSize, observer).Samples;
                bool paintsOnZero = PdfImageSourceSteps.PaintsOnZero(maskDecoder.Decode);
                PdfImageSourceSteps stencilSteps = PdfImageSourceSteps.ForStencil(maskSamples);

                PdfImageOutputRows coverage = CreateOutputRows(
                    stencilSteps,
                    maskDecoder,
                    readsAlpha: false,
                    invertsSamples: paintsOnZero,
                    maskSamples,
                    outputSize,
                    parameters.ImageCacheParameters,
                    observer,
                    memoryPool);

                return (coverage, null);
            }
            default:
            {
                return (null, null);
            }
        }
    }

    /// <summary>
    /// Writes each pixel of <paramref name="colors"/> converted into 8-bit RGB, its colors recovered from the matte
    /// first, and its alpha the color key's shape times the mask.
    /// </summary>
    private static PdfImageSamples ConvertPixels(
        PdfImageOutputRows colors,
        PdfImageSourceSteps colorSteps,
        bool hasColorKey,
        PdfImageOutputRows? mask,
        float[]? matte,
        PdfRange[]? componentRanges,
        PdfColorSampler sampler,
        in PdfIntegerSize outputSize)
    {
        int componentCount = colorSteps.ComponentCount;
        int channelCount = colorSteps.ChannelCount;
        var components = new float[componentCount];
        var rgb = new float[RgbComponentCount];
        PdfImageSamples pixels = new(outputSize.Width, outputSize.Height, PdfImageSampleFormat.Integer, 8, RgbaChannels, isPremultiplied: false);

        for (int y = 0; y < outputSize.Height; y++)
        {
            ReadOnlySpan<float> colorRow = colors.ReadOutputRow(y);
            ReadOnlySpan<float> maskRow = default;

            if (mask != null)
            {
                maskRow = mask.ReadOutputRow(y);
            }

            Span<byte> pixelRow = pixels.GetRow(y);

            for (int x = 0; x < outputSize.Width; x++)
            {
                int offset = x * channelCount;
                float shape = 1f;
                float maskAlpha = 1f;

                if (hasColorKey)
                {
                    shape = colorRow[offset + componentCount];
                }

                if (mask != null)
                {
                    maskAlpha = maskRow[x];
                }

                colorRow.Slice(offset, componentCount).CopyTo(components);

                if (matte != null && componentRanges != null)
                {
                    Unblend(components, matte, componentRanges, maskAlpha);
                }

                sampler.Sample(ref components[0], ref rgb[0]);

                int pixelOffset = x * RgbaChannelCount;
                pixelRow[pixelOffset] = ToByte(rgb[0]);
                pixelRow[pixelOffset + 1] = ToByte(rgb[1]);
                pixelRow[pixelOffset + 2] = ToByte(rgb[2]);
                pixelRow[pixelOffset + 3] = ToByte(shape * maskAlpha);
            }
        }

        return pixels;
    }

    /// <summary>
    /// Recovers colors preblended with the matte (ISO 32000-2 11.6.5.2): c = m + (c' - m) / a, within the range of each
    /// component.
    /// </summary>
    private static void Unblend(float[] components, float[] matte, PdfRange[] componentRanges, float alpha)
    {
        float inverseAlpha = (alpha > 0) ? 1 / alpha : 0;

        for (int component = 0; component < components.Length; component++)
        {
            float unblended = matte[component] + ((components[component] - matte[component]) * inverseAlpha);
            PdfRange range = componentRanges[component];
            components[component] = Math.Max(range.Min, Math.Min(range.Max, unblended));
        }
    }

    /// <summary>
    /// Returns the sampler converting colors of <paramref name="colorSpace"/> into DeviceRGB, device color spaces
    /// through the mapping of <paramref name="parameters"/>.
    /// </summary>
    private static PdfColorSampler CreateRgbSampler(PdfColorSpaceConverter colorSpace, PdfImageDecodingParameters parameters)
    {
        PdfColorSpaceConverter deviceRgb = PdfColorSpaceResolver.ResolveDeviceConverter(PdfColorSpaceType.DeviceRGB);
        IPdfColorTransform transform = PdfColorTransformFactory.Create(
            colorSpace,
            parameters.DeviceColorMapping,
            deviceRgb,
            parameters.DeviceColorMapping,
            parameters.RenderingIntent,
            parameters.UseBlackPointCompensation);

        return new PdfColorSampler([transform]);
    }

    /// <summary>
    /// Returns the output rows of a source resized from its samples to <paramref name="outputSize"/>.
    /// </summary>
    private static PdfImageOutputRows CreateOutputRows(
        PdfImageSourceSteps steps,
        IPdfImageDecoder decoder,
        bool readsAlpha,
        bool invertsSamples,
        PdfImageSampleInfo samples,
        in PdfIntegerSize outputSize,
        PdfImageCacheParameters cacheParameters,
        IPdfExecutionObserver observer,
        PdfMemoryPool memoryPool)
    {
        PdfIntegerSize sampleSize = samples.Grid.ImageSize;
        PdfImageRowAxisMapping horizontal = CreateMapping(sampleSize.Width, outputSize.Width);
        PdfImageRowAxisMapping vertical = CreateMapping(sampleSize.Height, outputSize.Height);

        return steps.CreateOutputRows(
            decoder,
            readsAlpha,
            invertsSamples,
            horizontal,
            vertical,
            keptRowCount: 1,
            cacheParameters,
            observer,
            memoryPool,
            (int)PdfMemoryCategory.ImageRows);
    }

    /// <summary>
    /// Returns the mapping spreading <paramref name="sourceCount"/> samples evenly over
    /// <paramref name="destinationCount"/> samples, each destination centered on its share of the source.
    /// </summary>
    private static PdfImageRowAxisMapping CreateMapping(int sourceCount, int destinationCount)
    {
        float step = (float)sourceCount / destinationCount;

        return new PdfImageRowAxisMapping(sourceCount, destinationCount, step / 2, step);
    }

    /// <summary>
    /// Returns the larger size of the image and its mask, reduced to fit within <paramref name="maximumSize"/>, keeping
    /// its proportions.
    /// </summary>
    private static PdfIntegerSize GetOutputSize(PdfImage image, PdfImage? maskImage, PdfIntegerSize? maximumSize)
    {
        int width = image.Width;
        int height = image.Height;

        if (maskImage != null)
        {
            width = Math.Max(width, maskImage.Width);
            height = Math.Max(height, maskImage.Height);
        }

        if (maximumSize == null)
        {
            return new PdfIntegerSize(width, height);
        }

        double scale = Math.Min(1, Math.Min((double)maximumSize.Value.Width / width, (double)maximumSize.Value.Height / height));

        return new PdfIntegerSize(Math.Max(1, (int)Math.Round(width * scale)), Math.Max(1, (int)Math.Round(height * scale)));
    }

    private static byte ToByte(float value) => (byte)Math.Round(Math.Max(0f, Math.Min(1f, value)) * 255f);
}

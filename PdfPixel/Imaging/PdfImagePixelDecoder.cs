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
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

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
    /// within <see cref="PdfImageDecodingParameters.MaximumSize"/>. A stencil mask image is black, its stencil as alpha.
    /// </summary>
    public static PdfImageSamples Decode(IPdfImage image, PdfImageDecodingParameters parameters, PdfMemoryPool memoryPool, IPdfExecutionObserver observer)
    {
        IPdfImage? maskImage = null;

        if (parameters.ApplyMask)
        {
            maskImage = image.MaskImage;
        }

        PdfIntegerSize outputSize = GetOutputSize(image, maskImage, parameters.MaximumSize);

        try
        {
            if (image.MaskKind == PdfImageMaskKind.Stencil)
            {
                return DecodeStencil(image, outputSize, parameters.ImageCacheParameters, observer, memoryPool);
            }
            else
            {
                return DecodeColors(image, parameters, outputSize, observer, memoryPool);
            }
        }
        finally
        {
            image.Decoder.ReleaseSamples();
            maskImage?.Decoder.ReleaseSamples();
        }
    }

    /// <summary>
    /// Returns the pixels of a stencil mask: black, the share of painting samples each pixel covers as alpha.
    /// </summary>
    private static PdfImageSamples DecodeStencil(
        IPdfImage image,
        in PdfIntegerSize outputSize,
        PdfImageCacheParameters cacheParameters,
        IPdfExecutionObserver observer,
        PdfMemoryPool memoryPool)
    {
        PdfImageSampleInfo samples = image.Decoder.SelectSamples(PdfImageSourceSteps.GetTargetSize(image, outputSize), null, cacheParameters, observer).Samples;
        bool paintsOnZero = PdfImageSourceSteps.PaintsOnZero(samples.Decode);
        PdfImageSamples pixels = new(outputSize.Width, outputSize.Height, PdfImageSampleFormat.Integer, 8, RgbaChannels, isPremultiplied: false);

        PdfImageSourceSteps stencilSteps = PdfImageSourceSteps.ForStencil(samples);
        using PdfImageOutputRows coverage = CreateOutputRows(stencilSteps, image, readsAlpha: false, invertsSamples: paintsOnZero, samples, outputSize, observer, memoryPool);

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
        IPdfImage image,
        PdfImageDecodingParameters parameters,
        in PdfIntegerSize outputSize,
        IPdfExecutionObserver observer,
        PdfMemoryPool memoryPool)
    {
        PdfImageDecodeInfo decodeInfo = image.Decoder.SelectSamples(PdfImageSourceSteps.GetTargetSize(image, outputSize), null, parameters.ImageCacheParameters, observer);
        PdfImageSampleInfo samples = decodeInfo.Samples;
        PdfColorSpaceConverter colorSpace = samples.ColorSpace;
        PdfColorSpaceConverter componentColorSpace = colorSpace;
        PdfRange[] decode = PdfImageSourceSteps.GetColorDecode(samples.Decode, colorSpace, samples.ComponentCount, samples.BitsPerComponent);
        PdfPalette? palette = null;

        if (colorSpace is PdfIndexedColorSpaceConverter indexed)
        {
            palette = indexed.Palette;
            componentColorSpace = indexed.BaseColorSpace;
        }

        int[]? colorKey = null;

        if (parameters.ApplyMask && image.MaskKind == PdfImageMaskKind.ColorKey && image.ColorKeyMask?.Length == samples.ComponentCount * 2)
        {
            colorKey = image.ColorKeyMask;
        }

        PdfImageSourceSteps colorSteps = PdfImageSourceSteps.ForColors(samples, decode, colorKey, palette);
        IPdfColorTransform rgbTransform = CreateRgbTransform(componentColorSpace, parameters);

        using PdfImageOutputRows colors = CreateOutputRows(colorSteps, image, readsAlpha: false, invertsSamples: false, samples, outputSize, observer, memoryPool);
        (PdfImageOutputRows? mask, PdfColor? matte) = CreateMask(image, decodeInfo, decode, palette, parameters, outputSize, observer, memoryPool);

        try
        {
            PdfRange[]? componentRanges = null;

            if (mask == null || matte?.Components.Length != colorSteps.ComponentCount)
            {
                matte = null;
            }
            else
            {
                componentRanges = PdfImageSourceSteps.GetComponentRanges(componentColorSpace, colorSteps.ComponentCount);
            }

            return ConvertPixels(colors, colorSteps, colorKey != null, mask, matte, componentRanges, rgbTransform, outputSize, memoryPool);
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
    private static (PdfImageOutputRows? Mask, PdfColor? Matte) CreateMask(
        IPdfImage image,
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

        PdfImageMaskKind maskKind = image.MaskKind;
        IPdfImage? maskImage = image.MaskImage;

        switch (maskKind)
        {
            case PdfImageMaskKind.SoftMask when maskImage != null:
            {
                PdfImageSampleInfo maskSamples = maskImage.Decoder.SelectSamples(PdfImageSourceSteps.GetTargetSize(maskImage, outputSize), null, parameters.ImageCacheParameters, observer).Samples;
                PdfImageSourceSteps maskSteps = PdfImageSourceSteps.ForMask(maskSamples, PdfImageSourceSteps.GetMaskDecode(maskSamples.Decode));

                return (CreateOutputRows(maskSteps, maskImage, readsAlpha: false, invertsSamples: false, maskSamples, outputSize, observer, memoryPool), maskImage.Matte);
            }
            case PdfImageMaskKind.SoftMaskInData when decodeInfo.Alpha != null:
            case PdfImageMaskKind.PremultipliedSoftMaskInData when decodeInfo.Alpha != null:
            {
                PdfImageSampleInfo alphaSamples = decodeInfo.Alpha;
                PdfImageSourceSteps alphaSteps = PdfImageSourceSteps.ForMask(alphaSamples, PdfImageSourceSteps.GetMaskDecode(alphaSamples.Decode));
                PdfImageOutputRows alpha = CreateOutputRows(alphaSteps, image, readsAlpha: true, invertsSamples: false, alphaSamples, outputSize, observer, memoryPool);
                PdfColor? matte = null;

                if (maskKind == PdfImageMaskKind.PremultipliedSoftMaskInData && palette == null)
                {
                    matte = PdfImageSourceSteps.GetDecodedZero(decode);
                }

                return (alpha, matte);
            }
            case PdfImageMaskKind.Mask when maskImage != null:
            {
                PdfImageSampleInfo maskSamples = maskImage.Decoder.SelectSamples(PdfImageSourceSteps.GetTargetSize(maskImage, outputSize), null, parameters.ImageCacheParameters, observer).Samples;
                bool paintsOnZero = PdfImageSourceSteps.PaintsOnZero(maskSamples.Decode);
                PdfImageSourceSteps stencilSteps = PdfImageSourceSteps.ForStencil(maskSamples);

                return (CreateOutputRows(stencilSteps, maskImage, readsAlpha: false, invertsSamples: paintsOnZero, maskSamples, outputSize, observer, memoryPool), null);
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
        PdfColor? matte,
        PdfRange[]? componentRanges,
        IPdfColorTransform rgbTransform,
        in PdfIntegerSize outputSize,
        PdfMemoryPool memoryPool)
    {
        int componentCount = colorSteps.ComponentCount;
        int channelCount = colorSteps.ChannelCount;
        int width = outputSize.Width;
        int transformLength = width * Unsafe.SizeOf<Vector4>();
        int rgbLength = width * RgbComponentCount * sizeof(float);
        int componentsLength = width * componentCount * sizeof(float);
        using PdfMemoryBlock block = memoryPool.Rent(transformLength + rgbLength + componentsLength, (int)PdfMemoryCategory.ImageRows);
        Span<Vector4> transformBuffer = MemoryMarshal.Cast<byte, Vector4>(block.Span.Slice(0, transformLength));
        Span<float> rgb = MemoryMarshal.Cast<byte, float>(block.Span.Slice(transformLength, rgbLength));
        Span<float> components = MemoryMarshal.Cast<byte, float>(block.Span.Slice(transformLength + rgbLength, componentsLength));
        PdfImageSamples pixels = new(width, outputSize.Height, PdfImageSampleFormat.Integer, 8, RgbaChannels, isPremultiplied: false);

        for (int y = 0; y < outputSize.Height; y++)
        {
            ReadOnlySpan<float> colorRow = colors.ReadOutputRow(y);
            ReadOnlySpan<float> maskRow = default;

            if (mask != null)
            {
                maskRow = mask.ReadOutputRow(y);
            }

            Span<byte> pixelRow = pixels.GetRow(y);

            for (int x = 0; x < width; x++)
            {
                Span<float> pixelComponents = components.Slice(x * componentCount, componentCount);
                float shape = 1f;
                float maskAlpha = 1f;

                if (hasColorKey)
                {
                    shape = colorRow[(x * channelCount) + componentCount];
                }

                if (mask != null)
                {
                    maskAlpha = maskRow[x];
                }

                colorRow.Slice(x * channelCount, componentCount).CopyTo(pixelComponents);

                if (matte != null && componentRanges != null)
                {
                    Unblend(pixelComponents, matte.Value.Components.Span, componentRanges, maskAlpha);
                }

                pixelRow[(x * RgbaChannelCount) + RgbComponentCount] = ToByte(shape * maskAlpha);
            }

            ref float rgbColor = ref MemoryMarshal.GetReference(rgb);
            ref byte pixel = ref MemoryMarshal.GetReference(pixelRow);

            rgbTransform.Transform(ref MemoryMarshal.GetReference(components), componentCount, ref rgbColor, RgbComponentCount, width, transformBuffer);

            for (int x = 0; x < width; x++)
            {
                pixel = ToByte(rgbColor);
                Unsafe.Add(ref pixel, 1) = ToByte(Unsafe.Add(ref rgbColor, 1));
                Unsafe.Add(ref pixel, 2) = ToByte(Unsafe.Add(ref rgbColor, 2));
                rgbColor = ref Unsafe.Add(ref rgbColor, RgbComponentCount);
                pixel = ref Unsafe.Add(ref pixel, RgbaChannelCount);
            }
        }

        return pixels;
    }

    /// <summary>
    /// Recovers colors preblended with the matte (ISO 32000-2 11.6.5.2): c = m + (c' - m) / a, within the range of each
    /// component.
    /// </summary>
    private static void Unblend(in Span<float> components, in ReadOnlySpan<float> matte, PdfRange[] componentRanges, float alpha)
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
    /// Returns the transform converting colors of <paramref name="colorSpace"/> into DeviceRGB, device color spaces
    /// through the mapping of <paramref name="parameters"/>.
    /// </summary>
    private static IPdfColorTransform CreateRgbTransform(PdfColorSpaceConverter colorSpace, PdfImageDecodingParameters parameters)
    {
        PdfColorSpaceConverter deviceRgb = PdfColorSpaceResolver.ResolveDeviceConverter(PdfColorSpaceType.DeviceRGB);

        return PdfColorTransformFactory.Create(
            colorSpace,
            parameters.DeviceColorMapping,
            deviceRgb,
            parameters.DeviceColorMapping,
            parameters.RenderingIntent,
            parameters.UseBlackPointCompensation);
    }

    /// <summary>
    /// Returns the output rows of a source resized from its samples to <paramref name="outputSize"/>.
    /// </summary>
    private static PdfImageOutputRows CreateOutputRows(
        PdfImageSourceSteps steps,
        IPdfImage image,
        bool readsAlpha,
        bool invertsSamples,
        PdfImageSampleInfo samples,
        in PdfIntegerSize outputSize,
        IPdfExecutionObserver observer,
        PdfMemoryPool memoryPool)
    {
        PdfIntegerSize sampleSize = samples.Size;
        PdfImageRowAxisMapping horizontal = CreateMapping(sampleSize.Width, outputSize.Width);
        PdfImageRowAxisMapping vertical = CreateMapping(sampleSize.Height, outputSize.Height);

        return steps.CreateOutputRows(
            image,
            readsAlpha,
            invertsSamples,
            horizontal,
            vertical,
            keptRowCount: 1,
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
    private static PdfIntegerSize GetOutputSize(IPdfImage image, IPdfImage? maskImage, PdfIntegerSize? maximumSize)
    {
        int width = image.Decoder.Width;
        int height = image.Decoder.Height;

        if (maskImage != null)
        {
            width = Math.Max(width, maskImage.Decoder.Width);
            height = Math.Max(height, maskImage.Decoder.Height);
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

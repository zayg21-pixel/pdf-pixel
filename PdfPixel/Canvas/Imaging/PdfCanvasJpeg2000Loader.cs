using PdfPixel.Color.ColorSpace;
using PdfPixel.Imaging.Decoding;
using PdfPixel.Jpx;
using PdfPixel.Memory;
using PdfPixel.Objects;
using PdfPixel.Streams;
using System;

namespace PdfPixel.Canvas.Imaging;

/// <summary>
/// Loads JPEG 2000 files as canvas images.
/// </summary>
internal sealed class PdfCanvasJpeg2000Loader : PdfCanvasImageLoader
{
    // The decoder takes the depth from the data.
    private const int BitsPerComponent = 8;

    public PdfCanvasJpeg2000Loader(PdfCanvasResources resources)
        : base(resources)
    {
    }

    /// <summary>
    /// Returns the image of the JPEG 2000 file in <paramref name="data"/>, which it owns.
    /// </summary>
    /// <exception cref="PdfCanvasException">The file is not a valid JPEG 2000 file.</exception>
    public PdfCanvasImage Load(PdfMemoryBlockStream data, PdfCanvasImageOptions options)
    {
        JpxHeader header;

        try
        {
            header = JpxHeader.Parse(data.Block.Span);
        }
        catch (Exception exception)
        {
            throw new PdfCanvasException("The header of the JPEG 2000 file is not valid.", exception);
        }

        if (header.CodestreamOffset < 0 || header.Width is 0 or > int.MaxValue || header.Height is 0 or > int.MaxValue)
        {
            throw new PdfCanvasException("The JPEG 2000 file holds no image.");
        }

        PdfColorSpaceConverter? colorSpace = null;

        // Without a color space of the image, its decoder takes the one the file defines.
        if (!options.UseEmbeddedProfile)
        {
            int colorChannelCount = header.ChannelMappings.Count;

            if (header.OpacityChannelIndex >= 0)
            {
                colorChannelCount--;
            }

            colorSpace = PdfColorSpaceResolver.ResolveDeviceConverter(colorChannelCount);
        }

        PdfImageMaskKind maskKind = GetMaskKind(header);
        PdfObjectStream stream = new(Resources.StreamDecoder, [new PdfStreamFilter(PdfFilterType.JPXDecode, decodeParameters: null)], data);
        PdfImageDecoder decoder = PdfImageDecoder.Create(
            stream,
            (int)header.Width,
            (int)header.Height,
            BitsPerComponent,
            colorSpace,
            decode: null,
            maskKind,
            Resources.LoggerFactory,
            Resources.MemoryPool,
            Resources.ImageCache);

        return new PdfCanvasImage(decoder, data, options.Interpolation, maskKind);
    }

    /// <summary>
    /// Returns how the opacity channel of the image, when it has one, masks its colors.
    /// </summary>
    private static PdfImageMaskKind GetMaskKind(JpxHeader header)
    {
        int opacityChannel = header.OpacityChannelIndex;

        foreach (JpxChannelDefinition definition in header.ChannelDefinitions)
        {
            if (definition.ChannelIndex == opacityChannel && definition.IsAlpha)
            {
                return (definition.ChannelType == JpxChannelType.PremultipliedAlpha)
                    ? PdfImageMaskKind.PremultipliedSoftMaskInData
                    : PdfImageMaskKind.SoftMaskInData;
            }
        }

        return PdfImageMaskKind.None;
    }
}

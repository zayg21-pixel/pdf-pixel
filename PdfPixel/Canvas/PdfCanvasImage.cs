using Microsoft.Extensions.Logging;
using PdfPixel.Color.ColorSpace;
using PdfPixel.Imaging;
using PdfPixel.Imaging.Decoding;
using PdfPixel.Jpeg;
using PdfPixel.Jpx;
using PdfPixel.Memory;
using PdfPixel.Objects;
using PdfPixel.Streams;
using System;
using System.IO;

namespace PdfPixel.Canvas;

/// <summary>
/// An image file drawn on a <see cref="PdfCanvas"/>. It owns the stream of the file and is kept until nothing draws it
/// any more, recordings included.
/// </summary>
public sealed class PdfCanvasImage : IDisposable
{
    private const int CmykComponentCount = 4;

    // JPEG has 8-bit samples here, and JPEG 2000 takes the depth from its data.
    private const int BitsPerComponent = 8;

    private readonly PdfStreamImage _image;

    private PdfCanvasImage(PdfStreamImage image) => _image = image;

    /// <summary>
    /// Gets the image the file holds, valid until this object is disposed.
    /// </summary>
    public IPdfImage Image => _image;

    /// <summary>
    /// Loads the image file in <paramref name="data"/>.
    /// </summary>
    /// <param name="data">The whole file, a seekable stream, owned by the image on successful loading.</param>
    /// <param name="format">The format of the file.</param>
    /// <param name="resources">The resources the image is decoded with, disposed after the image.</param>
    /// <param name="options">How the image is drawn; <see langword="null"/> for the defaults.</param>
    /// <returns>The image.</returns>
    /// <exception cref="ArgumentException"><paramref name="data"/> is not seekable.</exception>
    /// <exception cref="PdfCanvasException">The file is not a valid image of <paramref name="format"/>.</exception>
    public static PdfCanvasImage Load(Stream data, PdfCanvasImageFormat format, PdfCanvasResources resources, PdfCanvasImageOptions? options = null)
    {
        if (data == null)
        {
            throw new ArgumentNullException(nameof(data));
        }

        if (resources == null)
        {
            throw new ArgumentNullException(nameof(resources));
        }

        if (!data.CanSeek)
        {
            throw new ArgumentException("The stream must be seekable.", nameof(data));
        }

        PdfCanvasImageOptions imageOptions = options ?? new PdfCanvasImageOptions();
        PdfStreamImage image = format switch
        {
            PdfCanvasImageFormat.Jpeg => LoadJpeg(data, resources, imageOptions),
            PdfCanvasImageFormat.Jpeg2000 => LoadJpeg2000(data, resources, imageOptions),
            _ => throw new ArgumentOutOfRangeException(nameof(format), format, "The image format is not valid.")
        };

        return new PdfCanvasImage(image);
    }

    private static PdfStreamImage LoadJpeg(Stream data, PdfCanvasResources resources, PdfCanvasImageOptions options)
    {
        PdfObjectStream stream = CreateStream(data, PdfFilterType.DCTDecode, resources);
        using PdfMemoryBlock file = stream.DecodeAsMemory((int)PdfMemoryCategory.ImageStreams);
        JpegHeader header;

        try
        {
            header = JpegHeader.Parse(file.Span);
        }
        catch (Exception exception)
        {
            throw new PdfCanvasException("The header of the JPEG file is not valid.", exception);
        }

        if (header.ContentOffset < 0 || header.Width <= 0 || header.Height <= 0)
        {
            throw new PdfCanvasException("The JPEG file holds no image.");
        }

        PdfColorSpaceConverter? colorSpace = null;
        PdfRange[]? decode = null;

        if (options.UseEmbeddedProfile)
        {
            colorSpace = GetEmbeddedColorSpace(header, resources.LoggerFactory.CreateLogger<PdfCanvasImage>());
        }

        // A CMYK JPEG file holds its inks inverted, unlike CMYK JPEG data in a PDF.
        if (header.ComponentCount == CmykComponentCount)
        {
            PdfRange inverted = new(1, 0);
            decode = new PdfRange[] { inverted, inverted, inverted, inverted };
        }

        return new PdfStreamImage(
            resources.StreamDecoder,
            stream.Filters,
            data,
            header.Width,
            header.Height,
            BitsPerComponent,
            resources.LoggerFactory,
            resources.MemoryPool,
            resources.ImageCache,
            leaveOpen: false,
            colorSpace,
            decode,
            options.Interpolate);
    }

    private static PdfStreamImage LoadJpeg2000(Stream data, PdfCanvasResources resources, PdfCanvasImageOptions options)
    {
        PdfObjectStream stream = CreateStream(data, PdfFilterType.JPXDecode, resources);
        using PdfMemoryBlock file = stream.DecodeAsMemory((int)PdfMemoryCategory.ImageStreams);
        JpxHeader header;

        try
        {
            header = JpxHeader.Parse(file.Span);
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

        var maskKind = PdfImageMaskKind.None;

        if (options.UseEmbeddedAlpha)
        {
            maskKind = GetMaskKind(header);
        }

        return new PdfStreamImage(
            resources.StreamDecoder,
            stream.Filters,
            data,
            (int)header.Width,
            (int)header.Height,
            BitsPerComponent,
            resources.LoggerFactory,
            resources.MemoryPool,
            resources.ImageCache,
            leaveOpen: false,
            colorSpace,
            interpolate: options.Interpolate,
            maskKind: maskKind);
    }

    private static PdfObjectStream CreateStream(Stream data, PdfFilterType filter, PdfCanvasResources resources)
        => new(resources.StreamDecoder, [new PdfStreamFilter(filter, decodeParameters: null)], data);

    /// <summary>
    /// Returns the color space of the ICC profile in a JPEG file, or <see langword="null"/> when it has none that fits.
    /// </summary>
    private static PdfIccColorSpaceConverter? GetEmbeddedColorSpace(JpegHeader header, ILogger logger)
    {
        byte[]? profile = header.GetIccProfile();
        int componentCount = header.ComponentCount;

        if (profile == null)
        {
            return null;
        }

        PdfIccColorSpaceConverter colorSpace = new(componentCount, alternate: null, profile, range: null, metadata: null);

        if (colorSpace.Profile == null || colorSpace.Profile.ChannelsCount != componentCount)
        {
            logger.LogWarning("The ICC profile of a JPEG file is ignored: it is not valid for {ComponentCount} components.", componentCount);

            return null;
        }

        return colorSpace;
    }

    /// <summary>
    /// Returns how the opacity channel of a JPEG 2000 image, when it has one, masks its colors.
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

    /// <inheritdoc />
    public override string? ToString() => Image.ToString();

    /// <summary>
    /// Closes the file; the image can no longer be drawn.
    /// </summary>
    public void Dispose() => _image.Dispose();
}

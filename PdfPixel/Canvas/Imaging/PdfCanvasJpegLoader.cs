using PdfPixel.Color.ColorSpace;
using PdfPixel.Imaging.Decoding;
using PdfPixel.Jpeg;
using PdfPixel.Memory;
using PdfPixel.Objects;
using PdfPixel.Streams;
using System;

namespace PdfPixel.Canvas.Imaging;

/// <summary>
/// Loads JPEG files as canvas images.
/// </summary>
internal sealed class PdfCanvasJpegLoader : PdfCanvasImageLoader
{
    private const int CmykComponentCount = 4;
    private const int BitsPerComponent = 8;

    public PdfCanvasJpegLoader(PdfCanvasResources resources)
        : base(resources)
    {
    }

    /// <summary>
    /// Returns the image of the JPEG file in <paramref name="data"/>, which it owns.
    /// </summary>
    /// <exception cref="PdfCanvasException">The file is not a valid JPEG file.</exception>
    public PdfCanvasImage Load(PdfMemoryBlockStream data, PdfCanvasImageOptions options)
    {
        JpegHeader header;

        try
        {
            header = JpegHeader.Parse(data.Block.Span);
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
            colorSpace = GetProfileColorSpace(header.GetIccProfile(), header.ComponentCount);
        }

        // A CMYK JPEG file holds its inks inverted, unlike CMYK JPEG data in a PDF.
        if (header.ComponentCount == CmykComponentCount)
        {
            PdfRange inverted = new(1, 0);
            decode = new PdfRange[] { inverted, inverted, inverted, inverted };
        }

        PdfObjectStream stream = new(Resources.StreamDecoder, [new PdfStreamFilter(PdfFilterType.DCTDecode, decodeParameters: null)], data);
        PdfImageDecoder decoder = PdfImageDecoder.Create(
            stream,
            header.Width,
            header.Height,
            BitsPerComponent,
            colorSpace,
            decode,
            PdfImageMaskKind.None,
            Resources.LoggerFactory,
            Resources.MemoryPool,
            Resources.ImageCache);

        return new PdfCanvasImage(decoder, data, options.Interpolation, PdfImageMaskKind.None);
    }
}

using Microsoft.Extensions.Logging;
using PdfPixel.Color;
using PdfPixel.Color.ColorSpace;
using PdfPixel.Imaging.Decoding;
using PdfPixel.Memory;
using PdfPixel.Objects;
using PdfPixel.Parsing;
using PdfPixel.Resources;
using PdfPixel.Streams;
using System;
using System.IO;

namespace PdfPixel.Imaging;

/// <summary>
/// An image that is not an image XObject: one an application makes from encoded samples, or an inline image, written in a
/// content stream between the BI and EI operators.
/// </summary>
public sealed class PdfStreamImage : IPdfImage, IDisposable
{
    private static readonly PdfNameValue DefaultInlineColorSpace = new(PdfColorSpaceType.DeviceGray.AsPdfString());

    private readonly Stream _data;
    private readonly bool _leaveOpen;

    /// <summary>
    /// Initializes an image of the samples encoded in <paramref name="data"/>. An image is drawn or decoded on one thread
    /// at a time.
    /// </summary>
    /// <param name="streamDecoder">The decoder the data is decoded with.</param>
    /// <param name="filters">The filters the data is encoded with, in the order they are decoded; empty for raw samples.</param>
    /// <param name="data">The encoded samples, a seekable stream.</param>
    /// <param name="width">The width in pixels.</param>
    /// <param name="height">The height in pixels.</param>
    /// <param name="bitsPerComponent">The bits per color component: 1, 2, 4, 8 or 16, and 1 for a stencil mask. JPEG 2000 data defines its own.</param>
    /// <param name="loggerFactory">The logger factory of the decoder.</param>
    /// <param name="memoryPool">The pool decoded data is rented from.</param>
    /// <param name="imageCache">The cache decoded data is kept in.</param>
    /// <param name="leaveOpen">Whether <paramref name="data"/> stays open when the image is disposed.</param>
    /// <param name="colorSpace">The color space of the samples; <see langword="null"/> for a stencil mask, and for the color space the data defines, which unencoded samples do not.</param>
    /// <param name="decode">The range each component is decoded to; <see langword="null"/> for the defaults of the color space.</param>
    /// <param name="interpolate">Whether the image asks to be interpolated where it is enlarged.</param>
    /// <param name="renderingIntent">The rendering intent; <see langword="null"/> when not specified.</param>
    /// <param name="maskKind">Whether the image is a stencil mask itself, or what masks it.</param>
    /// <param name="maskImage">The image that masks this one, given for <see cref="PdfImageMaskKind.SoftMask"/> and, as a stencil mask, for <see cref="PdfImageMaskKind.Mask"/>.</param>
    /// <param name="colorKeyMask">The minimum and maximum code of each component masked out, given for <see cref="PdfImageMaskKind.ColorKey"/>.</param>
    /// <param name="matte">For a soft-mask image, the color the colors of the image it masks are premultiplied with.</param>
    /// <exception cref="ArgumentNullException">A required argument is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The size, the bits per component or the mask kind is not valid.</exception>
    /// <exception cref="ArgumentException">A filter is not known, or the mask arguments do not match <paramref name="maskKind"/>.</exception>
    public PdfStreamImage(
        PdfStreamDecoder streamDecoder,
        PdfStreamFilter[] filters,
        Stream data,
        int width,
        int height,
        int bitsPerComponent,
        ILoggerFactory loggerFactory,
        PdfMemoryPool memoryPool,
        PdfImageCache imageCache,
        bool leaveOpen,
        PdfColorSpaceConverter? colorSpace = null,
        PdfRange[]? decode = null,
        bool interpolate = false,
        PdfRenderingIntent? renderingIntent = null,
        PdfImageMaskKind maskKind = PdfImageMaskKind.None,
        IPdfImage? maskImage = null,
        int[]? colorKeyMask = null,
        PdfColor? matte = null)
    {
        Stream = new PdfObjectStream(streamDecoder, filters, data);

        if (loggerFactory == null)
        {
            throw new ArgumentNullException(nameof(loggerFactory));
        }

        if (memoryPool == null)
        {
            throw new ArgumentNullException(nameof(memoryPool));
        }

        if (imageCache == null)
        {
            throw new ArgumentNullException(nameof(imageCache));
        }

        if (width <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(width), width, "The width must be positive.");
        }

        if (height <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(height), height, "The height must be positive.");
        }

        if (!IsValidBitsPerComponent(bitsPerComponent))
        {
            throw new ArgumentOutOfRangeException(nameof(bitsPerComponent), bitsPerComponent, "The bits per component must be 1, 2, 4, 8 or 16.");
        }

        if (!PdfImageDecoder.SupportsFilters(filters))
        {
            throw new ArgumentException("A filter of the data is not known.", nameof(filters));
        }

        ValidateMask(filters, bitsPerComponent, colorSpace, maskKind, maskImage, colorKeyMask);

        _data = data;
        _leaveOpen = leaveOpen;
        Width = width;
        Height = height;
        BitsPerComponent = bitsPerComponent;
        ColorSpace = colorSpace;
        Decode = decode;
        Interpolate = interpolate;
        RenderingIntent = renderingIntent;
        MaskKind = maskKind;
        MaskImage = maskImage;
        ColorKeyMask = colorKeyMask;
        Matte = matte;
        Decoder = PdfImageDecoder.Create(this, loggerFactory, memoryPool, imageCache);
    }

    /// <inheritdoc />
    public PdfObjectStream Stream { get; }

    /// <inheritdoc />
    public int Width { get; }

    /// <inheritdoc />
    public int Height { get; }

    /// <inheritdoc />
    public int BitsPerComponent { get; }

    /// <inheritdoc />
    public PdfColorSpaceConverter? ColorSpace { get; }

    /// <inheritdoc />
    public PdfRange[]? Decode { get; }

    /// <inheritdoc />
    public bool Interpolate { get; }

    /// <inheritdoc />
    public PdfRenderingIntent? RenderingIntent { get; }

    /// <inheritdoc />
    public PdfImageMaskKind MaskKind { get; }

    /// <inheritdoc />
    public IPdfImage? MaskImage { get; }

    /// <inheritdoc />
    public int[]? ColorKeyMask { get; }

    /// <inheritdoc />
    public PdfColor? Matte { get; }

    /// <inheritdoc />
    public PdfImageDecoder Decoder { get; }

    /// <summary>
    /// Reads the inline image of the content stream <paramref name="context"/> reads from its <paramref name="entries"/> and
    /// <paramref name="data"/>, the operands of its EI operator. Its entries are read under their full or abbreviated keys;
    /// an image that is not a stencil mask and declares no /BitsPerComponent or /ColorSpace is read as 8-bit DeviceGray, a
    /// stencil mask as 1-bit, and a /ColorSpace name is looked up in <paramref name="resources"/>. When the entries and the
    /// data repeat an inline image the document read before, that image is returned; otherwise the document keeps the image
    /// under its <see cref="InlineImageKey"/>.
    /// </summary>
    /// <param name="context">The content stream the image is read from.</param>
    /// <param name="entries">The extent of the entries written between the BI and ID operators.</param>
    /// <param name="data">The extent of the data written between the ID and EI operators.</param>
    /// <param name="resources">The resources of the content stream, which hold the color spaces it names.</param>
    /// <returns>The inline image as the document keeps it, or <see langword="null"/> when a filter of it is not known or its size or bits per component are not valid.</returns>
    internal static PdfStreamImage? FromContentStream(in PdfParseContext context, in PdfContentStreamValue entries, in PdfContentStreamValue data, PdfResourceNode resources)
    {
        if (resources == null)
        {
            throw new ArgumentNullException(nameof(resources));
        }

        IPdfDocumentInternal document = context.Document ?? throw new InvalidOperationException("Inline images are read only from a content stream context.");
        InlineImageKey key = new(context.Slice(entries.Value, data.Value + data.Length - entries.Value));
        PdfStreamImage? image = document.ImageCache.GetInlineImage(key);

        if (image == null)
        {
            PdfInlineImageEntries imageEntries = new(context, entries);
            PdfStreamFilter[] filters = PdfStreamDecoder.GetStreamFilters(imageEntries.GetFilter(context), imageEntries.GetDecodeParms(context));
            int width = imageEntries.Width ?? 0;
            int height = imageEntries.Height ?? 0;
            var maskKind = PdfImageMaskKind.None;
            int bitsPerComponent = imageEntries.BitsPerComponent ?? PdfInlineImageDataScanner.DefaultBitsPerComponent;

            if (imageEntries.ImageMask ?? false)
            {
                maskKind = PdfImageMaskKind.Stencil;
                bitsPerComponent = 1;
            }

            if (!PdfImageDecoder.SupportsFilters(filters))
            {
                ILogger<PdfStreamImage> logger = document.LoggerFactory.CreateLogger<PdfStreamImage>();
                logger.LogWarning("An inline image is skipped: its filter is not known.");

                return null;
            }

            if (width <= 0 || height <= 0 || !IsValidBitsPerComponent(bitsPerComponent))
            {
                ILogger<PdfStreamImage> logger = document.LoggerFactory.CreateLogger<PdfStreamImage>();
                logger.LogWarning(
                    "An inline image is skipped: its size {Width}x{Height} or its {BitsPerComponent} bits per component are not valid.",
                    width,
                    height,
                    bitsPerComponent);

                return null;
            }

            PdfColorSpaceConverter? colorSpace = null;

            // An image mask has no color space (ISO 32000-2 Table 87).
            if (maskKind != PdfImageMaskKind.Stencil)
            {
                colorSpace = resources.ResolveColorSpace(imageEntries.GetColorSpace(context) ?? DefaultInlineColorSpace);
            }

            float[]? decodeValues = imageEntries.GetDecode(context).AsArray()?.GetFloatArray();
            PdfRange[]? decode = null;

            if (decodeValues != null)
            {
                decode = PdfRange.FromArray(decodeValues);
            }

            PdfMemoryBlock dataBlock = document.MemoryPool.Rent(data.Length, (int)PdfMemoryCategory.InlineImages);
            context.Slice(data.Value, data.Length).CopyTo(dataBlock.Span);
            PdfMemoryBlockStream dataStream = new(dataBlock);

            image = new PdfStreamImage(
                document.StreamDecoder,
                filters,
                dataStream,
                width,
                height,
                bitsPerComponent,
                document.LoggerFactory,
                document.MemoryPool,
                document.ImageCache,
                leaveOpen: false,
                colorSpace,
                decode,
                imageEntries.Interpolate ?? false,
                imageEntries.GetIntent(context).AsName()?.AsEnum<PdfRenderingIntent>(),
                maskKind);
            document.ImageCache.AddInlineImage(key, image);
        }

        return image;
    }

    /// <summary>
    /// Throws when the arguments of the mask do not match <paramref name="maskKind"/>.
    /// </summary>
    private static void ValidateMask(
        PdfStreamFilter[] filters,
        int bitsPerComponent,
        PdfColorSpaceConverter? colorSpace,
        PdfImageMaskKind maskKind,
        IPdfImage? maskImage,
        int[]? colorKeyMask)
    {
        var takesMaskImage = false;
        var takesColorKey = false;

        switch (maskKind)
        {
            case PdfImageMaskKind.None:
            {
                break;
            }
            case PdfImageMaskKind.Stencil:
            {
                if (bitsPerComponent != 1)
                {
                    throw new ArgumentException("A stencil mask has 1 bit per component.", nameof(bitsPerComponent));
                }

                if (colorSpace != null)
                {
                    throw new ArgumentException("A stencil mask has no color space.", nameof(colorSpace));
                }

                break;
            }
            case PdfImageMaskKind.SoftMask:
            {
                takesMaskImage = true;

                if (maskImage?.MaskKind == PdfImageMaskKind.Stencil)
                {
                    throw new ArgumentException("A soft mask cannot be a stencil mask.", nameof(maskImage));
                }

                break;
            }
            case PdfImageMaskKind.Mask:
            {
                takesMaskImage = true;

                if (maskImage != null && maskImage.MaskKind != PdfImageMaskKind.Stencil)
                {
                    throw new ArgumentException("The mask must be a stencil mask.", nameof(maskImage));
                }

                break;
            }
            case PdfImageMaskKind.SoftMaskInData:
            case PdfImageMaskKind.PremultipliedSoftMaskInData:
            {
                if (filters.Length == 0 || filters[filters.Length - 1].Filter != PdfFilterType.JPXDecode)
                {
                    throw new ArgumentException("Only JPEG 2000 data holds its own soft mask.", nameof(maskKind));
                }

                break;
            }
            case PdfImageMaskKind.ColorKey:
            {
                takesColorKey = true;

                if (colorKeyMask != null && (colorKeyMask.Length == 0 || colorKeyMask.Length % 2 != 0))
                {
                    throw new ArgumentException("The color key holds a minimum and a maximum per component.", nameof(colorKeyMask));
                }

                break;
            }
            default:
            {
                throw new ArgumentOutOfRangeException(nameof(maskKind), maskKind, "The mask kind is not valid.");
            }
        }

        if (takesMaskImage != (maskImage != null))
        {
            throw new ArgumentException($"A mask image is given exactly for {PdfImageMaskKind.SoftMask} and {PdfImageMaskKind.Mask}.", nameof(maskImage));
        }

        if (takesColorKey != (colorKeyMask != null))
        {
            throw new ArgumentException($"A color key is given exactly for {PdfImageMaskKind.ColorKey}.", nameof(colorKeyMask));
        }
    }

    private static bool IsValidBitsPerComponent(int bitsPerComponent) => bitsPerComponent is 1 or 2 or 4 or 8 or 16;

    /// <inheritdoc />
    public override string ToString() => $"{Width}x{Height} image";

    /// <summary>
    /// Closes the data, unless it is left open; the image can no longer be drawn.
    /// </summary>
    public void Dispose()
    {
        if (!_leaveOpen)
        {
            _data.Dispose();
        }
    }
}

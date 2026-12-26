using PdfPixel.Color;
using PdfPixel.Color.ColorSpace;
using PdfPixel.Geometry;
using PdfPixel.Imaging.Decoding;
using PdfPixel.Imaging.Encoding;
using PdfPixel.Imaging.Processing.Pipeline;
using PdfPixel.Measures;
using PdfPixel.Objects;
using PdfPixel.Parsing;
using PdfPixel.Resources;
using PdfPixel.Streams;
using System;
using System.Collections.Generic;
using System.IO;

namespace PdfPixel.Imaging;

/// <summary>
/// Represents a PDF Image XObject with all its properties and data.
/// </summary>
public class PdfImage : PdfXObject
{
    /// <summary>
    /// Bits per component of an inline image that is not a stencil mask and declares none.
    /// </summary>
    internal const int DefaultInlineBitsPerComponent = 8;

    private static readonly PdfNameValue DefaultInlineColorSpace = new(PdfColorSpaceType.DeviceGray.AsPdfString());

    private readonly PdfDictionary? _dictionary;
    private List<PdfPointData>? _pointData;

    internal PdfImage(PdfObject imageXObject, in PdfReference reference)
        : this(
            imageXObject.Document,
            imageXObject.Dictionary,
            reference,
            imageXObject.Stream,
            imageXObject.Dictionary.GetIntegerOrDefault(PdfTokens.WidthKey),
            imageXObject.Dictionary.GetIntegerOrDefault(PdfTokens.HeightKey),
            imageXObject.Dictionary.GetIntegerOrDefault(PdfTokens.BitsPerComponentKey),
            imageXObject.Document.ColorSpaceResolver.Resolve(PdfColorSpaceReference.FromDictionary(imageXObject.Dictionary, PdfTokens.ColorSpaceKey)),
            imageXObject.Dictionary.GetBooleanOrDefault(PdfTokens.ImageMaskKey),
            imageXObject.Dictionary.GetBooleanOrDefault(PdfTokens.InterpolateKey),
            imageXObject.Dictionary.GetArray(PdfTokens.DecodeKey),
            imageXObject.Dictionary.GetName(PdfTokens.IntentKey))
    {
    }

    /// <summary>
    /// Initializes a new <see cref="PdfImage"/> from the entries read from its dictionary, or from the operand stack for an
    /// inline image, which has no <paramref name="dictionary"/> and so none of the entries only an image XObject may have.
    /// </summary>
    private PdfImage(
        IPdfDocumentInternal document,
        PdfDictionary? dictionary,
        in PdfReference reference,
        PdfObjectStream stream,
        int width,
        int height,
        int bitsPerComponent,
        PdfColorSpaceConverter? colorSpace,
        bool hasImageMask,
        bool interpolate,
        PdfArray? decode,
        PdfString? intent)
        : base(document, dictionary, reference, PdfXObjectSubtype.Image)
    {
        _dictionary = dictionary;
        IsInlineImage = dictionary == null;
        Stream = stream;
        Width = width;
        Height = height;

        // allowed for 1 bit images.
        BitsPerComponent = (bitsPerComponent == 0) ? 1 : bitsPerComponent;
        HasImageMask = hasImageMask;

        // An image mask has no color space (ISO 32000-2 Table 87).
        if (!hasImageMask)
        {
            ColorSpace = colorSpace;
        }

        Interpolate = interpolate;
        float[]? decodeArray = decode?.GetFloatArray();
        Decode = (decodeArray != null) ? PdfRange.FromArray(decodeArray) : null;
        RenderingIntent = intent?.AsEnum<PdfRenderingIntent>();

        var type = PdfImageType.Raw;
        PdfStreamFilter[] filters = stream.Filters;
        if (filters.Length > 0)
        {
            PdfStreamFilter imageFilter = filters[filters.Length - 1];
            type = MapImageType(imageFilter.Filter);
            DecodeParameters = imageFilter.DecodeParameters;
        }

        Type = type;
        Decoder = PdfImageDecoder.GetDecoder(this);

        if (dictionary == null)
        {
            return;
        }

        PdfArray? maskArray = dictionary.GetArray(PdfTokens.MaskKey);
        if (maskArray != null)
        {
            ColorKeyMask = maskArray.GetIntegerArray();
        }
        else
        {
            PdfImage? maskImage = GetImage(dictionary, PdfTokens.MaskKey);

            // Only an /ImageMask true stream is a stencil mask; any other stream leaves
            // the base image unmasked.
            if (maskImage != null && maskImage.HasImageMask)
            {
                Mask = maskImage;
            }
        }

        Matte = PdfColor.FromArray(dictionary.GetArray(PdfTokens.MatteKey));
        SoftMaskInData = MapSoftMaskInData(dictionary.GetIntegerOrDefault(PdfTokens.SoftMaskInDataKey));
        SoftMask = GetImage(dictionary, PdfTokens.SoftMaskKey);
        Measure = PdfMeasure.GetMeasure(dictionary, PdfTokens.MeasureKey);
        MaskKind = ResolveMaskKind();
    }

    /// <summary>
    /// True for an inline image (BI/ID/EI), whose <see cref="PdfXObject.Reference"/> names object 0.
    /// </summary>
    public bool IsInlineImage { get; }

    /// <summary>
    /// Gets the self-contained stream source for this image.
    /// </summary>
    public PdfObjectStream Stream { get; }

    /// <summary>
    /// Image width in pixels (/Width).
    /// </summary>
    public int Width { get; }

    /// <summary>
    /// Image height in pixels (/Height).
    /// </summary>
    public int Height { get; }

    /// <summary>
    /// Number of bits per color component (/BitsPerComponent).
    /// Valid values are typically 1, 2, 4, 8, or 16 depending on the color space.
    /// </summary>
    public int BitsPerComponent { get; }

    /// <summary>
    /// Color space of the samples (/ColorSpace), or <see langword="null"/> for an image mask and when absent; the
    /// decoder then takes the color space the image's data defines.
    /// </summary>
    public PdfColorSpaceConverter? ColorSpace { get; }

    /// <summary>
    /// Simplified image type classification derived from /Filter (e.g., JPEG, JPEG2000, CCITT, JBIG2, Raw).
    /// </summary>
    public PdfImageType Type { get; }

    /// <summary>
    /// Parsed /DecodeParms entry of the last filter in the chain, the one that decodes the image samples,
    /// or null when that filter has none.
    /// </summary>
    public PdfDecodeParameters? DecodeParameters { get; }

    /// <summary>
    /// True when explicit image masking is enabled (/ImageMask true).
    /// </summary>
    public bool HasImageMask { get; }

    /// <summary>
    /// Color key mask array (/Mask array) flattened to integer sample codes. Null when /Mask is not an array.
    /// Values are in the raw sample value domain for each component prior to any /Decode mapping.
    /// </summary>
    public int[]? ColorKeyMask { get; }

    /// <summary>
    /// Per-component decode mapping (/Decode), one entry per component.
    /// </summary>
    public PdfRange[]? Decode { get; }

    /// <summary>
    /// Indicates whether interpolation should be applied when scaling the image (/Interpolate).
    /// </summary>
    public bool Interpolate { get; }

    /// <summary>
    /// Strongly-typed rendering intent parsed from /Intent, or null when not specified.
    /// </summary>
    public PdfRenderingIntent? RenderingIntent { get; }

    /// <summary>
    /// Matte color (/Matte) from the image dictionary, if present.
    /// </summary>
    public PdfColor? Matte { get; }

    /// <summary>
    /// Where a JPEG 2000 image's opacity comes from (/SMaskInData). Defaults to
    /// <see cref="PdfImageSoftMaskInData.None"/> when the entry is absent or out of range.
    /// </summary>
    public PdfImageSoftMaskInData SoftMaskInData { get; }

    /// <summary>
    /// The soft mask image associated with this image, if any.
    /// </summary>
    public PdfImage? SoftMask { get; }

    /// <summary>
    /// External stencil mask image (/Mask referencing an image XObject).
    /// Where the mask sample is 1 the corresponding image sample is painted; where 0 it is masked out.
    /// Null when /Mask is not an image XObject reference.
    /// </summary>
    public PdfImage? Mask { get; }

    /// <summary>
    /// Scale and units that apply to the image (/Measure), or <see langword="null"/> when absent.
    /// </summary>
    public PdfMeasure? Measure { get; }

    /// <summary>
    /// Gets what masks the image: its soft mask, which overrides any other mask, its opacity channel, its stencil mask
    /// or its color key.
    /// </summary>
    public PdfImageMaskKind MaskKind { get; }

    /// <summary>
    /// Gets the image that masks this one by <see cref="MaskKind"/>: its soft mask or its stencil mask, or
    /// <see langword="null"/> when no image masks it.
    /// </summary>
    public PdfImage? MaskImage
    {
        get
        {
            return MaskKind switch
            {
                PdfImageMaskKind.SoftMask => SoftMask,
                PdfImageMaskKind.Mask => Mask,
                _ => null
            };
        }
    }

    /// <summary>
    /// Gets the decoder of the image's samples, or <see langword="null"/> when its encoding is not supported.
    /// </summary>
    public IPdfImageDecoder? Decoder { get; }

    /// <summary>
    /// Returns the extended geospatial data of the image (/PtData). Empty when absent.
    /// </summary>
    public IReadOnlyList<PdfPointData> GetPointData()
    {
        if (_pointData == null)
        {
            _pointData = (_dictionary != null) ? PdfPointData.FromOwner(_dictionary) : [];
        }

        return _pointData;
    }

    /// <summary>
    /// Decodes the whole image to unpremultiplied 8-bit RGBA pixels at its stored size, the larger of its own and its
    /// mask's when the mask is applied, or reduced to fit within <see cref="PdfImageDecodingParameters.MaximumSize"/>,
    /// with device color spaces resolved through the document's output intent. A stencil mask image is black, its
    /// stencil as alpha.
    /// </summary>
    /// <param name="parameters">Masks to apply, color conversion options and the size to fit within.</param>
    /// <param name="observer">Observer notified as decoding progresses, which can cancel it.</param>
    /// <returns>
    /// The decoded pixels, laid out as <see cref="PdfImageSamples.Channels"/> describes, or
    /// <see langword="null"/> when none are produced.
    /// </returns>
    /// <exception cref="ArgumentNullException"><paramref name="parameters"/> or <paramref name="observer"/> is null.</exception>
    public PdfImageSamples? DecodePixels(PdfImageDecodingParameters parameters, IPdfExecutionObserver observer)
    {
        if (parameters == null)
        {
            throw new ArgumentNullException(nameof(parameters));
        }

        if (observer == null)
        {
            throw new ArgumentNullException(nameof(observer));
        }

        return PdfImagePixelDecoder.Decode(this, parameters, observer);
    }

    /// <summary>
    /// Decodes the whole image as <see cref="DecodePixels"/> does and encodes the pixels as an 8-bit PNG file
    /// with unpremultiplied alpha.
    /// </summary>
    /// <param name="parameters">Masks to apply, color conversion options and the size to fit within.</param>
    /// <param name="observer">Observer notified as decoding progresses, which can cancel it.</param>
    /// <returns>The complete PNG file, or <see langword="null"/> when no pixels are produced.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="parameters"/> or <paramref name="observer"/> is null.</exception>
    public byte[]? DecodePng(PdfImageDecodingParameters parameters, IPdfExecutionObserver observer)
    {
        PdfImageSamples? decoded = DecodePixels(parameters, observer);

        if (decoded == null)
        {
            return null;
        }

        return PdfImageSamplesPngEncoder.Encode(decoded);
    }

    /// <summary>
    /// Returns what masks the image: the soft mask overrides the mask (ISO 32000-2 Table 87), and /SMaskInData applies
    /// only to JPEG 2000 images.
    /// </summary>
    private PdfImageMaskKind ResolveMaskKind()
    {
        if (HasImageMask)
        {
            return PdfImageMaskKind.None;
        }

        if (SoftMask != null)
        {
            return PdfImageMaskKind.SoftMask;
        }

        if (Type == PdfImageType.JPEG2000 && SoftMaskInData == PdfImageSoftMaskInData.Alpha)
        {
            return PdfImageMaskKind.SoftMaskInData;
        }

        if (Type == PdfImageType.JPEG2000 && SoftMaskInData == PdfImageSoftMaskInData.PremultipliedAlpha)
        {
            return PdfImageMaskKind.PremultipliedSoftMaskInData;
        }

        if (Mask != null)
        {
            return PdfImageMaskKind.Mask;
        }

        if (ColorKeyMask != null)
        {
            return PdfImageMaskKind.ColorKey;
        }

        return PdfImageMaskKind.None;
    }

    /// <summary>
    /// The image held by <paramref name="key"/> of <paramref name="owner"/>, resolved from the
    /// document's XObject cache when available, or <see langword="null"/> when absent or not an image.
    /// An entry without /Subtype is taken as an image.
    /// </summary>
    internal static PdfImage? GetImage(PdfDictionary owner, in PdfString key)
        => owner.Document.ObjectCache.GetOrCreate<PdfXObject>(owner, key, FromImageEntryObject, requiresStream: true) as PdfImage;

    /// <summary>
    /// Reads the inline image of the content stream <paramref name="context"/> reads from its <paramref name="entries"/> and
    /// <paramref name="data"/>, the operands of its EI operator. Its entries are read under their full or abbreviated keys;
    /// an image that is not a stencil mask and declares no /BitsPerComponent or /ColorSpace is read as 8-bit DeviceGray, and
    /// a /ColorSpace name is looked up in <paramref name="resources"/>. When the entries, the resolved color space and the
    /// data repeat an inline image the document read before, that image is returned; otherwise the document keeps the image
    /// under its <see cref="InlineImageKey"/>.
    /// </summary>
    /// <param name="context">The content stream the image is read from.</param>
    /// <param name="entries">The extent of the entries written between the BI and ID operators.</param>
    /// <param name="data">The extent of the data written between the ID and EI operators.</param>
    /// <param name="resources">The resources of the content stream, which hold the color spaces it names.</param>
    /// <returns>The inline image as the document keeps it.</returns>
    internal static PdfImage FromInline(in PdfParseContext context, in PdfContentStreamValue entries, in PdfContentStreamValue data, PdfResourceNode resources)
    {
        if (resources == null)
        {
            throw new ArgumentNullException(nameof(resources));
        }

        IPdfDocumentInternal document = context.Document ?? throw new InvalidOperationException("Inline images are read only from a content stream context.");
        PdfImageCache imageCache = document.ImageCache;
        PdfInlineImageEntries imageEntries = new(context, entries);
        PdfValue? colorSpace = imageEntries.GetColorSpace(context);
        bool hasImageMask = imageEntries.ImageMask ?? false;
        int resolvedBitsPerComponent = imageEntries.BitsPerComponent ?? (hasImageMask ? 1 : DefaultInlineBitsPerComponent);

        PdfStreamFilter[] filters = PdfStreamDecoder.GetStreamFilters(imageEntries.GetFilter(context), imageEntries.GetDecodeParms(context));
        byte[] dataBytes = context.Slice(data.Value, data.Length).ToArray();
        PdfValue? writtenColorSpace = colorSpace ?? (hasImageMask ? null : DefaultInlineColorSpace);
        PdfColorSpaceConverter? resolvedColorSpace = null;

        if (writtenColorSpace != null)
        {
            resolvedColorSpace = resources.ResolveColorSpace(writtenColorSpace);
        }

        InlineImageKey inlineImageKey = new(context.Slice(entries.Value, entries.Length), resolvedColorSpace, dataBytes);
        PdfImage? image = imageCache.GetInlineImage(inlineImageKey);

        if (image == null)
        {
            MemoryStream dataStream = new(dataBytes, writable: false);

            image = new PdfImage(
                document,
                null,
                new PdfReference(0),
                new PdfObjectStream(document.StreamDecoder, filters, dataStream),
                imageEntries.Width ?? 0,
                imageEntries.Height ?? 0,
                resolvedBitsPerComponent,
                resolvedColorSpace,
                hasImageMask,
                imageEntries.Interpolate ?? false,
                imageEntries.GetDecode(context).AsArray(),
                imageEntries.GetIntent(context).AsName());

            imageCache.AddInlineImage(inlineImageKey, image);
        }

        return image;
    }

    private static PdfXObject? FromImageEntryObject(PdfObject imageObject)
    {
        if (imageObject.Reference == null || imageObject.Dictionary.HasKey(PdfTokens.SubtypeKey))
        {
            return FromObject(imageObject);
        }

        return new PdfImage(imageObject, imageObject.Reference.Value);
    }

    private static PdfImageSoftMaskInData MapSoftMaskInData(int value)
    {
        return value switch
        {
            1 => PdfImageSoftMaskInData.Alpha,
            2 => PdfImageSoftMaskInData.PremultipliedAlpha,
            _ => PdfImageSoftMaskInData.None
        };
    }

    private static PdfImageType MapImageType(PdfFilterType filterType)
    {
        return filterType switch
        {
            PdfFilterType.DCTDecode => PdfImageType.JPEG,
            PdfFilterType.JPXDecode => PdfImageType.JPEG2000,
            PdfFilterType.CCITTFaxDecode => PdfImageType.CCITT,
            PdfFilterType.JBIG2Decode => PdfImageType.JBIG2,
            _ => PdfImageType.Raw
        };
    }

    /// <summary>
    /// Maps the unit square onto <paramref name="sampleSize"/>, reduced to fit within <paramref name="maximumSize"/>
    /// at its aspect ratio.
    /// </summary>
    private static PdfMatrix GetDecodingMatrix(in PdfIntegerSize sampleSize, PdfIntegerSize? maximumSize)
    {
        if (maximumSize != null)
        {
            float scale = Math.Min(
                (float)maximumSize.Value.Width / sampleSize.Width,
                (float)maximumSize.Value.Height / sampleSize.Height);

            if (scale < 1)
            {
                return PdfMatrix.CreateScale(
                    Math.Max(1, (int)(sampleSize.Width * scale)),
                    Math.Max(1, (int)(sampleSize.Height * scale)));
            }
        }

        return PdfMatrix.CreateScale(sampleSize.Width, sampleSize.Height);
    }
}

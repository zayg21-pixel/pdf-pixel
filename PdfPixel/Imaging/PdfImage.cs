using Microsoft.Extensions.Logging;
using PdfPixel.Color;
using PdfPixel.Color.ColorSpace;
using PdfPixel.Imaging.Decoding;
using PdfPixel.Measures;
using PdfPixel.Objects;
using PdfPixel.Parsing;
using PdfPixel.Resources;
using PdfPixel.Streams;
using System;
using System.Collections.Generic;

namespace PdfPixel.Imaging;

/// <summary>
/// Represents a PDF Image XObject with all its properties and data.
/// </summary>
public sealed class PdfImage : PdfXObject, IPdfImage
{
    private readonly PdfDictionary _dictionary;
    private List<PdfPointData>? _pointData;

    private PdfImage(PdfObject imageObject)
        : base(imageObject, PdfXObjectSubtype.Image)
    {
        PdfDictionary dictionary = imageObject.Dictionary;
        _dictionary = dictionary;
        Interpolation = (dictionary.GetBooleanOrDefault(PdfTokens.InterpolateKey)) ? PdfImageInterpolation.Smooth : PdfImageInterpolation.Default;
        RenderingIntent = dictionary.GetName(PdfTokens.IntentKey)?.AsEnum<PdfRenderingIntent>();
        Matte = PdfColor.FromArray(dictionary.GetArray(PdfTokens.MatteKey));
        SoftMaskInData = MapSoftMaskInData(dictionary.GetIntegerOrDefault(PdfTokens.SoftMaskInDataKey));
        SoftMask = GetImage(dictionary, PdfTokens.SoftMaskKey);
        Measure = PdfMeasure.GetMeasure(dictionary, PdfTokens.MeasureKey);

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
            if (maskImage?.MaskKind == PdfImageMaskKind.Stencil)
            {
                Mask = maskImage;
            }
        }

        PdfColorSpaceConverter? colorSpace = null;

        // An image mask has no color space and no mask of its own (ISO 32000-2 Table 87).
        if (dictionary.GetBooleanOrDefault(PdfTokens.ImageMaskKey))
        {
            MaskKind = PdfImageMaskKind.Stencil;
        }
        else
        {
            MaskKind = ResolveMaskKind(imageObject.Stream.Filters);
            colorSpace = Document.ColorSpaceResolver.Resolve(PdfColorSpaceReference.FromDictionary(dictionary, PdfTokens.ColorSpaceKey));
        }

        float[]? decodeValues = dictionary.GetArray(PdfTokens.DecodeKey)?.GetFloatArray();
        PdfRange[]? decode = null;

        if (decodeValues != null)
        {
            decode = PdfRange.FromArray(decodeValues);
        }

        Decoder = PdfImageDecoder.Create(
            imageObject.Stream,
            dictionary.GetIntegerOrDefault(PdfTokens.WidthKey),
            dictionary.GetIntegerOrDefault(PdfTokens.HeightKey),
            Math.Max(1, dictionary.GetIntegerOrDefault(PdfTokens.BitsPerComponentKey)),
            colorSpace,
            decode,
            MaskKind,
            Document.LoggerFactory,
            Document.MemoryPool,
            Document.ImageCache);
    }

    /// <inheritdoc />
    public PdfImageDecoder Decoder { get; }

    /// <summary>
    /// Color key mask array (/Mask array) flattened to integer sample codes. Null when /Mask is not an array.
    /// Values are in the raw sample value domain for each component prior to any /Decode mapping.
    /// </summary>
    public int[]? ColorKeyMask { get; }

    /// <summary>
    /// Gets how the image is resampled: <see cref="PdfImageInterpolation.Smooth"/> when /Interpolate is true, otherwise
    /// <see cref="PdfImageInterpolation.Default"/>.
    /// </summary>
    public PdfImageInterpolation Interpolation { get; }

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
    /// Gets whether the image is a stencil mask itself (/ImageMask true), or what masks it: its soft mask, which
    /// overrides any other mask, its opacity channel, its stencil mask or its color key.
    /// </summary>
    public PdfImageMaskKind MaskKind { get; }

    /// <summary>
    /// Gets the image that masks this one by <see cref="MaskKind"/>: its soft mask or its stencil mask, or
    /// <see langword="null"/> when no image masks it.
    /// </summary>
    public IPdfImage? MaskImage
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
    /// Returns the extended geospatial data of the image (/PtData). Empty when absent.
    /// </summary>
    public IReadOnlyList<PdfPointData> GetPointData()
    {
        if (_pointData == null)
        {
            _pointData = PdfPointData.FromOwner(_dictionary);
        }

        return _pointData;
    }

    /// <summary>
    /// Returns what masks an image that is no stencil mask: the soft mask overrides the mask (ISO 32000-2 Table 87), and
    /// /SMaskInData applies only to JPEG 2000 images.
    /// </summary>
    private PdfImageMaskKind ResolveMaskKind(PdfStreamFilter[] filters)
    {
        if (SoftMask != null)
        {
            return PdfImageMaskKind.SoftMask;
        }

        bool isJpeg2000 = filters.Length > 0 && filters[filters.Length - 1].Filter == PdfFilterType.JPXDecode;

        if (isJpeg2000 && SoftMaskInData == PdfImageSoftMaskInData.Alpha)
        {
            return PdfImageMaskKind.SoftMaskInData;
        }

        if (isJpeg2000 && SoftMaskInData == PdfImageSoftMaskInData.PremultipliedAlpha)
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
    /// Returns the image of an image XObject, or <see langword="null"/> when a filter of its stream is not known.
    /// </summary>
    internal static PdfImage? Create(PdfObject imageObject)
    {
        if (!PdfImageDecoder.SupportsFilters(imageObject.Stream.Filters))
        {
            ILogger<PdfImage> logger = imageObject.Document.LoggerFactory.CreateLogger<PdfImage>();
            logger.LogWarning("Image {Reference} is skipped: its filter is not known.", imageObject.Reference);

            return null;
        }

        return new PdfImage(imageObject);
    }

    private static PdfXObject? FromImageEntryObject(PdfObject imageObject)
    {
        if (imageObject.Reference == null || imageObject.Dictionary.HasKey(PdfTokens.SubtypeKey))
        {
            return FromObject(imageObject);
        }

        return Create(imageObject);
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

    /// <inheritdoc />
    public override string ToString() => $"{Reference} {Decoder.Width}x{Decoder.Height}";
}

using Microsoft.Extensions.Logging;
using PdfPixel.Objects;
using PdfPixel.Parsing;
using PdfPixel.Resources;

namespace PdfPixel.Color.ColorSpace;

/// <summary>
/// Document color space resolver providing resolution and caching by indirect object reference. It knows no
/// resources: names of /ColorSpace resources are looked up by <see cref="PdfResourceNode"/>. Device color spaces
/// resolve as is; how their values are interpreted is decided by <see cref="PdfDeviceColorMapping"/> at conversion.
/// </summary>
internal sealed partial class PdfColorSpaceResolver
{
    private readonly IPdfDocumentInternal _document;
    private readonly ILogger<PdfColorSpaceResolver> _logger;

    public PdfColorSpaceResolver(IPdfDocumentInternal document)
    {
        _document = document;
        _logger = document.LoggerFactory.CreateLogger<PdfColorSpaceResolver>();
    }

    /// <summary>
    /// Resolves the appropriate <see cref="PdfColorSpaceConverter"/> for the specified <paramref name="pdfObject"/>.
    /// </summary>
    /// <param name="pdfObject">The PDF object representing a color space definition.</param>
    /// <param name="allowsPattern">
    /// Whether a Pattern color space is resolved: only where a color space is selected for painting; anywhere else
    /// (images, shadings, groups, the base or alternate of another color space) colors are given by components, which a
    /// Pattern color space has none of, so it is logged and resolved as absent.
    /// </param>
    /// <returns>
    /// The color space described by <paramref name="pdfObject"/>, or <see langword="null"/> when there is none.
    /// </returns>
    public PdfColorSpaceConverter? ResolveByObject(PdfObject? pdfObject, bool allowsPattern = false)
    {
        if (pdfObject == null)
        {
            return null;
        }

        if (pdfObject.Reference != null)
        {
            return ExcludePattern(ResolveByReference(pdfObject.Reference.Value), allowsPattern);
        }

        return ResolveByValue(pdfObject.Value, allowsPattern);
    }

    /// <summary>
    /// Resolves the converter for a color space as it was written. An indirect color space is
    /// answered from the document cache by its reference, so the object it names is resolved only the
    /// first time any user of it asks.
    /// </summary>
    /// <param name="colorSpaceReference">The color space as written.</param>
    /// <param name="allowsPattern">
    /// Whether a Pattern color space is resolved, as for <see cref="ResolveByObject(PdfObject?, bool)"/>.
    /// </param>
    /// <returns>The color space, or <see langword="null"/> when none was written.</returns>
    public PdfColorSpaceConverter? Resolve(in PdfColorSpaceReference colorSpaceReference, bool allowsPattern = false)
    {
        if (colorSpaceReference.Reference != null)
        {
            return ExcludePattern(ResolveByReference(colorSpaceReference.Reference.Value), allowsPattern);
        }

        return ResolveByValue(colorSpaceReference.Value, allowsPattern);
    }

    /// <summary>
    /// Resolves the ICCBased color space of the ICC profile stream in the entry <paramref name="key"/> of
    /// <paramref name="dictionary"/>, cached by the stream's reference as an ICCBased color space array naming it is.
    /// </summary>
    /// <param name="dictionary">The dictionary holding the profile stream.</param>
    /// <param name="key">The key of the profile stream.</param>
    /// <returns>The color space, or <see langword="null"/> when the entry is absent or not a stream.</returns>
    public PdfIccColorSpaceConverter? ResolveIccProfile(PdfDictionary dictionary, in PdfString key)
        => _document.ObjectCache.GetOrCreate(dictionary, key, CreateIccColorSpaceFromProfile, requiresStream: true);

    /// <summary>
    /// Resolve a color space converter from a generic value which may be:
    ///1) A color space family name
    ///2) A parameter array (e.g. [/ICCBased obj])
    ///3) Null (no color space).
    /// Results are cached by indirect reference (document-level) when applicable.
    /// </summary>
    /// <param name="value">The color space value.</param>
    /// <param name="allowsPattern">
    /// Whether a Pattern color space is resolved, as for <see cref="ResolveByObject(PdfObject?, bool)"/>.
    /// </param>
    public PdfColorSpaceConverter? ResolveByValue(PdfValue? value, bool allowsPattern = false)
    {
        if (value == null)
        {
            return null;
        }

        if (!TryGetColorSpaceName(value, out PdfString familyName))
        {
            return null;
        }

        if (!allowsPattern && familyName.AsEnum<PdfColorSpaceType>() == PdfColorSpaceType.Pattern)
        {
            LogPatternExcluded();

            return null;
        }

        return ResolveByNameAndValue(familyName, value);
    }

    /// <summary>
    /// Resolve a device converter given component count (1 = Gray,3 = RGB,4 = CMYK).
    /// </summary>
    public static PdfColorSpaceConverter? ResolveDeviceConverter(int components)
    {
        switch (components)
        {
            case 1:
                return ResolveDeviceConverter(PdfColorSpaceType.DeviceGray);

            case 3:
                return ResolveDeviceConverter(PdfColorSpaceType.DeviceRGB);

            case 4:
                return ResolveDeviceConverter(PdfColorSpaceType.DeviceCMYK);

            default:
                return null;
        }
    }

    /// <summary>
    /// Resolve a specific device color space.
    /// </summary>
    public static PdfColorSpaceConverter ResolveDeviceConverter(PdfColorSpaceType colorSpace)
    {
        switch (colorSpace)
        {
            case PdfColorSpaceType.DeviceGray:
            {
                return PdfDeviceGrayColorSpaceConverter.Instance;
            }
            case PdfColorSpaceType.DeviceRGB:
            {
                return PdfDeviceRgbColorSpaceConverter.Instance;
            }
            case PdfColorSpaceType.DeviceCMYK:
            {
                return PdfDeviceCmykColorSpaceConverter.Instance;
            }
        }

        return PdfDeviceRgbColorSpaceConverter.Instance;
    }

    private PdfColorSpaceConverter ResolveByNameAndValue(in PdfString name, PdfValue originalValue)
    {
        if (name.IsEmpty)
        {
            return PdfDeviceRgbColorSpaceConverter.Instance;
        }

        PdfColorSpaceType family = name.AsEnum<PdfColorSpaceType>();
        switch (family)
        {
            case PdfColorSpaceType.DeviceGray:
                return ResolveDeviceConverter(PdfColorSpaceType.DeviceGray);

            case PdfColorSpaceType.DeviceRGB:
                return ResolveDeviceConverter(PdfColorSpaceType.DeviceRGB);

            case PdfColorSpaceType.DeviceCMYK:
                return ResolveDeviceConverter(PdfColorSpaceType.DeviceCMYK);

            case PdfColorSpaceType.Indexed:
            {
                PdfColorSpaceConverter? conv = CreateIndexedColorSpace(originalValue);
                return conv ?? PdfDeviceGrayColorSpaceConverter.Instance;
            }
            case PdfColorSpaceType.ICCBased:
            {
                PdfColorSpaceConverter? conv = CreateIccColorSpace(originalValue);
                return conv ?? PdfDeviceRgbColorSpaceConverter.Instance;
            }
            case PdfColorSpaceType.CalGray:
            {
                PdfColorSpaceConverter? conv = CreateCalibratedGrayColorSpace(originalValue);
                return conv ?? PdfDeviceGrayColorSpaceConverter.Instance;
            }
            case PdfColorSpaceType.CalRGB:
            {
                PdfColorSpaceConverter? conv = CreateCalibratedRgbColorSpace(originalValue);
                return conv ?? PdfDeviceRgbColorSpaceConverter.Instance;
            }
            case PdfColorSpaceType.Lab:
            {
                PdfColorSpaceConverter? conv = CreateLabColorSpace(originalValue);
                return conv ?? PdfDeviceRgbColorSpaceConverter.Instance;
            }
            case PdfColorSpaceType.Pattern:
            {
                PdfColorSpaceConverter conv = CreatePatternColorSpace(originalValue);
                return conv ?? PdfDeviceRgbColorSpaceConverter.Instance;
            }
            case PdfColorSpaceType.Separation:
            {
                PdfColorSpaceConverter? conv = CreateSeparationColorSpace(originalValue);
                return conv ?? PdfDeviceGrayColorSpaceConverter.Instance;
            }
            case PdfColorSpaceType.DeviceN:
            {
                PdfColorSpaceConverter? conv = CreateDeviceNColorSpace(originalValue);
                return conv ?? PdfDeviceRgbColorSpaceConverter.Instance;
            }
            default:
            {
                return PdfDeviceRgbColorSpaceConverter.Instance;
            }
        }
    }

    private bool TryGetColorSpaceName(PdfValue value, out PdfString name)
    {
        if (value == null)
        {
            name = default;
            return false;
        }

        PdfString? nameValue = value.AsName();
        if (nameValue != null)
        {
            name = nameValue.Value;
            return true;
        }

        if (value is PdfArrayValue)
        {
            PdfArray? arr = value.AsArray();
            PdfString? firstName = (arr?.Count > 0) ? arr.GetName(0) : null;

            if (firstName != null)
            {
                name = firstName.Value;
                return true;
            }
        }

        name = default;
        return false;
    }

    /// <summary>
    /// Resolves the color space held by <paramref name="reference"/>, a Pattern color space included, so that the cache
    /// keeps it for the users that allow it.
    /// </summary>
    private PdfColorSpaceConverter? ResolveByReference(in PdfReference reference)
        => _document.ObjectCache.GetOrCreate(reference, colorSpaceObject => ResolveByValue(colorSpaceObject.Value, allowsPattern: true));

    private PdfColorSpaceConverter? ExcludePattern(PdfColorSpaceConverter? colorSpace, bool allowsPattern)
    {
        if (!allowsPattern && colorSpace is PdfPatternColorSpaceConverter)
        {
            LogPatternExcluded();

            return null;
        }

        return colorSpace;
    }

    private void LogPatternExcluded()
        => _logger.LogWarning("A Pattern color space is used where colors are given by components; it is ignored.");
}

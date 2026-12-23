using System;
using Microsoft.Extensions.Logging;
using PdfPixel.Functions;
using PdfPixel.Memory;
using PdfPixel.Objects;
using PdfPixel.Parsing;

namespace PdfPixel.Color.ColorSpace;

/// <summary>
/// Color space resolver factory methods.
/// </summary>
internal partial class PdfColorSpaceResolver
{
    private const int TintFunctionIndex = 3;
    private const int MaximumAlternateComponentCount = 4;

    private PdfIndexedColorSpaceConverter? CreateIndexedColorSpace(PdfValue colorSpaceValue)
    {
        if (colorSpaceValue == null)
        {
            return null;
        }

        PdfArray? colorSpaceArray = colorSpaceValue.AsArray();
        if (colorSpaceArray == null || colorSpaceArray.Count < 4)
        {
            return null;
        }

        PdfObject? baseColorSpaceValue = colorSpaceArray.GetObject(1);
        PdfColorSpaceConverter? baseConverter = ResolveByObject(baseColorSpaceValue);
        if (baseConverter == null)
        {
            return null;
        }

        int highestIndex = colorSpaceArray.GetIntegerOrDefault(2);
        if (highestIndex < 0)
        {
            highestIndex = 0;
        }

        byte[] lookupTableBytes = Array.Empty<byte>();

        PdfObject? lookupObject = colorSpaceArray.GetObject(3);
        if (lookupObject != null)
        {
            using PdfMemoryBlock lookupBlock = lookupObject.Stream.DecodeAsMemory((int)PdfMemoryCategory.Resources);
            if (lookupBlock.Length > 0)
            {
                lookupTableBytes = lookupBlock.Span.ToArray();
            }
            else
            {
                PdfString? lookupString = lookupObject.Value.AsString();

                if (lookupString != null)
                {
                    lookupTableBytes = lookupString.Value.Value.ToArray();
                }
            }
        }

        return new PdfIndexedColorSpaceConverter(baseConverter, highestIndex, lookupTableBytes);
    }

    private PdfSeparationColorSpaceConverter? CreateSeparationColorSpace(PdfValue colorSpaceValue)
    {
        if (colorSpaceValue == null)
        {
            return null;
        }

        PdfArray? colorSpaceArray = colorSpaceValue.AsArray();
        if (colorSpaceArray == null || colorSpaceArray.Count < 4)
        {
            return null;
        }

        PdfString? colorantName = colorSpaceArray.GetName(1);
        PdfColorSpaceConverter alternateConverter = ResolveByValue(colorSpaceArray.GetValue(2)) ?? PdfDeviceGrayColorSpaceConverter.Instance;

        if (!IsValidAlternate(alternateConverter))
        {
            return null;
        }

        PdfFunction? tintFunction = ResolveTintFunction(colorSpaceArray, inputCount: 1, alternateConverter.Components);
        if (tintFunction == null)
        {
            return null;
        }

        return new PdfSeparationColorSpaceConverter(colorantName, alternateConverter, tintFunction);
    }

    private PdfDeviceNColorSpaceConverter? CreateDeviceNColorSpace(PdfValue colorSpaceValue)
    {
        if (colorSpaceValue == null)
        {
            return null;
        }

        PdfArray? colorSpaceArray = colorSpaceValue.AsArray();
        if (colorSpaceArray == null || colorSpaceArray.Count < 4)
        {
            return null;
        }

        PdfArray? namesArray = colorSpaceArray.GetArray(1);
        if (namesArray == null || namesArray.Count == 0)
        {
            return null;
        }

        var colorantNames = new PdfString?[namesArray.Count];
        for (int i = 0; i < namesArray.Count; i++)
        {
            colorantNames[i] = namesArray.GetString(i);
        }

        PdfColorSpaceConverter alternateConverter = ResolveByValue(colorSpaceArray.GetValue(2)) ?? PdfDeviceRgbColorSpaceConverter.Instance;

        if (!IsValidAlternate(alternateConverter))
        {
            return null;
        }

        PdfFunction? tintFunction = ResolveTintFunction(colorSpaceArray, colorantNames.Length, alternateConverter.Components);
        if (tintFunction == null)
        {
            return null;
        }

        PdfDeviceNAttributes? attributes = null;
        PdfDictionary? attributesDictionary = colorSpaceArray.GetDictionary(4);

        if (attributesDictionary != null)
        {
            attributes = new PdfDeviceNAttributes(attributesDictionary, this);
        }

        return new PdfDeviceNColorSpaceConverter(colorantNames, alternateConverter, tintFunction, attributes);
    }

    private PdfCalibratedGrayColorSpaceConverter? CreateCalibratedGrayColorSpace(PdfValue colorSpaceValue)
    {
        PdfDictionary? dictionary = GetDictionaryValue(colorSpaceValue);
        if (dictionary == null)
        {
            return null;
        }


        float[]? whitePoint = dictionary.GetArray(PdfTokens.WhitePointKey)?.GetFloatArray();
        float[]? blackPoint = dictionary.GetArray(PdfTokens.BlackPointKey)?.GetFloatArray();
        float? gamma = dictionary.GetFloat(PdfTokens.GammaKey);

        return new PdfCalibratedGrayColorSpaceConverter(whitePoint, blackPoint, gamma);
    }

    private PdfCalibratedRgbColorSpaceConverter? CreateCalibratedRgbColorSpace(PdfValue colorSpaceValue)
    {
        PdfDictionary? dictionary = GetDictionaryValue(colorSpaceValue);
        if (dictionary == null)
        {
            return null;
        }

        float[]? whitePoint = dictionary.GetArray(PdfTokens.WhitePointKey)?.GetFloatArray();

        float[]? gamma;
        float? gammaSingle = dictionary.GetFloat(PdfTokens.GammaKey);

        if (gammaSingle.HasValue)
        {
            gamma = new float[] { gammaSingle.Value, gammaSingle.Value, gammaSingle.Value };
        }
        else
        {
            float[]? gammaArray = dictionary.GetArray(PdfTokens.GammaKey)?.GetFloatArray();
            gamma = gammaArray;
        }

        float[]? blackPoint = dictionary.GetArray(PdfTokens.BlackPointKey)?.GetFloatArray();

        float[]? matrix = dictionary.GetArray(PdfTokens.MatrixKey)?.GetFloatArray();

        return new PdfCalibratedRgbColorSpaceConverter(whitePoint, blackPoint, gamma, matrix);
    }

    private PdfIccColorSpaceConverter? CreateIccColorSpace(PdfValue colorSpaceValue)
    {
        PdfArray? parametersArray = colorSpaceValue.AsArray();
        if (parametersArray == null || parametersArray.Count < 2)
        {
            return null;
        }

        return _document.ObjectCache.GetOrCreate(parametersArray, 1, CreateIccColorSpaceFromProfile);
    }

    private PdfIccColorSpaceConverter? CreateIccColorSpaceFromProfile(PdfObject pdfObject)
    {
        PdfDictionary dictionary = pdfObject.Dictionary;
        int componentCount = dictionary.GetIntegerOrDefault(PdfTokens.NKey);

        if (!PdfIccColorSpaceConverter.IsValidComponentCount(componentCount))
        {
            _logger.LogWarning("An ICC profile stream has {ComponentCount} components instead of 1, 3 or 4; the color space is ignored.", componentCount);

            return null;
        }

        PdfColorSpaceConverter? alternateConverter =ResolveByObject(dictionary.GetObject(PdfTokens.AlternateKey));

        byte[]? iccProfileBytes = null;
        if (pdfObject.HasStream)
        {
            using PdfMemoryBlock iccData = pdfObject.Stream.DecodeAsMemory((int)PdfMemoryCategory.Resources);
            iccProfileBytes = iccData.Span.ToArray();
        }

        float[]? range = dictionary.GetArray(PdfTokens.RangeKey)?.GetFloatArray();
        PdfMetadata? metadata = PdfMetadata.FromDictionary(dictionary);

        return new PdfIccColorSpaceConverter(componentCount, alternateConverter, iccProfileBytes, range, metadata);
    }

    private PdfPatternColorSpaceConverter CreatePatternColorSpace(PdfValue colorSpaceValue)
    {
        if (colorSpaceValue is PdfArrayValue)
        {
            PdfArray? colorSpaceArray = colorSpaceValue.AsArray();
            if (colorSpaceArray?.Count >= 2)
            {
                PdfObject? baseColorSpaceValue = colorSpaceArray.GetObject(1);
                PdfColorSpaceConverter? baseConverter = ResolveByObject(baseColorSpaceValue);
                return new PdfPatternColorSpaceConverter(baseConverter);
            }
        }

        return new PdfPatternColorSpaceConverter(null);
    }

    private static PdfLabColorSpaceConverter? CreateLabColorSpace(PdfValue colorSpaceValue)
    {
        PdfDictionary? dictionary = GetDictionaryValue(colorSpaceValue);
        if (dictionary == null)
        {
            return null;
        }

        float[]? whitePoint = dictionary.GetArray(PdfTokens.WhitePointKey)?.GetFloatArray();
        float[]? blackPoint = dictionary.GetArray(PdfTokens.BlackPointKey)?.GetFloatArray();
        float[]? range = dictionary.GetArray(PdfTokens.RangeKey)?.GetFloatArray();

        return new PdfLabColorSpaceConverter(whitePoint, blackPoint, range);
    }

    /// <summary>
    /// Returns whether <paramref name="alternate"/> can be the alternate color space of a Separation or DeviceN color
    /// space: any device or CIE-based color space, but no special one (ISO 32000-2 8.6.6.4, 8.6.6.5).
    /// </summary>
    private bool IsValidAlternate(PdfColorSpaceConverter alternate)
    {
        bool isSpecial = alternate is PdfPatternColorSpaceConverter
            || alternate is PdfIndexedColorSpaceConverter
            || alternate is PdfSeparationColorSpaceConverter
            || alternate is PdfDeviceNColorSpaceConverter;

        if (isSpecial || alternate.Components > MaximumAlternateComponentCount)
        {
            _logger.LogWarning("The alternate color space of a Separation or DeviceN color space is not a device or CIE-based color space; the color space is ignored.");
            return false;
        }

        return true;
    }

    /// <summary>
    /// Returns the tint transform of a Separation or DeviceN color space, or <see langword="null"/> when it is absent
    /// or does not map <paramref name="inputCount"/> tints to <paramref name="outputCount"/> components.
    /// </summary>
    private PdfFunction? ResolveTintFunction(PdfArray colorSpaceArray, int inputCount, int outputCount)
    {
        PdfFunction? tintFunction = PdfFunctions.GetFunction(colorSpaceArray, TintFunctionIndex);

        if (tintFunction == null || tintFunction.InputCount != inputCount || tintFunction.OutputCount != outputCount)
        {
            _logger.LogWarning("The tint transform of a color space is missing or does not map {InputCount} tints to {OutputCount} components; the color space is ignored.", inputCount, outputCount);
            return null;
        }

        return tintFunction;
    }

    private static PdfDictionary? GetDictionaryValue(PdfValue value)
    {
        if (value == null)
        {
            return null;
        }

        PdfArray? parametersArray = value.AsArray();
        if (parametersArray == null || parametersArray.Count < 2)
        {
            return null;
        }

        return parametersArray.GetDictionary(1);
    }
}

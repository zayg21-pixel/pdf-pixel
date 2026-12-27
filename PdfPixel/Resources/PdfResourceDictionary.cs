using PdfPixel.Color.ColorSpace;
using PdfPixel.Commands;
using PdfPixel.Files;
using PdfPixel.Fonts;
using PdfPixel.Forms;
using PdfPixel.Imaging;
using PdfPixel.Objects;
using PdfPixel.OptionalContent;
using PdfPixel.Parsing;
using PdfPixel.Pattern;
using PdfPixel.Rendering;
using PdfPixel.Shading;
using System;
using System.Collections.Generic;

namespace PdfPixel.Resources;

/// <summary>
/// A single /Resources dictionary with name-based lookups of the resources it declares.
/// Caches fonts, patterns, XObjects and other resources by their resource name (e.g. /F1, /P1, /Im1).
/// Underlying PdfDocument still caches referenced resources by indirect object reference.
/// Lookups return null for names the dictionary does not declare; <see cref="PdfResourceNode"/> reports them.
/// </summary>
internal sealed class PdfResourceDictionary
{
    private readonly IPdfDocumentInternal _document;
    private readonly Dictionary<PdfString, PdfFont?> _fontsByName = [];
    private readonly Dictionary<PdfString, PdfPattern?> _patternsByName = [];
    private readonly Dictionary<PdfString, PdfGraphicsStateParameters?> _graphicsStateParametersByName = [];
    private readonly Dictionary<PdfString, PdfXObject?> _xObjectsByName = [];
    private readonly Dictionary<PdfString, PdfShading?> _shadingsByName = [];
    private readonly Dictionary<PdfString, PdfColorSpaceConverter?> _colorSpacesByName = [];
    private readonly Dictionary<PdfString, PdfOptionalContentMembership?> _optionalContentByName = [];
    private readonly Dictionary<PdfString, PdfDictionary?> _propertiesByName = [];
    private readonly Dictionary<PdfString, List<PdfFileSpecification>?> _associatedFilesByName = [];
    private readonly PdfDictionary? _fontDictionary;
    private readonly PdfDictionary? _patternDictionary;
    private readonly PdfDictionary? _extGStateDictionary;
    private readonly PdfDictionary? _xObjectDictionary;
    private readonly PdfDictionary? _shadingDictionary;
    private readonly PdfDictionary? _propertiesDictionary;
    private readonly PdfDictionary? _colorSpaceDictionary;
    private List<PdfColorSpaceConverter>? _spotColorSpaces;
    private List<PdfResourceNode>? _nestedResources;

    public PdfResourceDictionary(PdfDictionary dictionary)
    {
        _document = dictionary.Document;
        _colorSpaceDictionary = dictionary.GetDictionary(PdfTokens.ColorSpaceKey);
        _fontDictionary = dictionary.GetDictionary(PdfTokens.FontKey);
        _patternDictionary = dictionary.GetDictionary(PdfTokens.PatternKey);
        _extGStateDictionary = dictionary.GetDictionary(PdfTokens.ExtGStateKey);
        _xObjectDictionary = dictionary.GetDictionary(PdfTokens.XObjectKey);
        _shadingDictionary = dictionary.GetDictionary(PdfTokens.ShadingKey);
        _propertiesDictionary = dictionary.GetDictionary(PdfTokens.PropertiesKey);
    }

    /// <summary>
    /// Creates the resource dictionary for a /Resources object.
    /// </summary>
    /// <param name="resourcesObject">The /Resources object.</param>
    /// <returns>The resource dictionary, or null when the object is not a dictionary.</returns>
    public static PdfResourceDictionary? FromObject(PdfObject resourcesObject)
    {
        PdfDictionary? dictionary = resourcesObject.Value.AsDictionary();
        if (dictionary == null)
        {
            return null;
        }

        return new PdfResourceDictionary(dictionary);
    }

    /// <summary>
    /// Gets the resource dictionary of the /Resources entry <paramref name="key"/> of <paramref name="owner"/>,
    /// shared document-wide when the entry is indirect.
    /// </summary>
    /// <param name="owner">Dictionary holding the entry.</param>
    /// <param name="key">Key of the entry.</param>
    /// <returns>The resource dictionary, or null when the entry is absent.</returns>
    public static PdfResourceDictionary? GetResourceDictionary(PdfDictionary owner, in PdfString key)
        => owner.Document.ObjectCache.GetOrCreate(owner, key, FromObject);

    /// <summary>
    /// Get (and cache) the color space a /ColorSpace resource name (including /DefaultGray, /DefaultRGB and
    /// /DefaultCMYK) refers to, a Pattern color space included. Returns null if not found or not a color space.
    /// Checks the document-level color space cache by indirect reference before resolving the object.
    /// </summary>
    public PdfColorSpaceConverter? GetColorSpace(in PdfString colorSpaceName)
    {
        if (_colorSpacesByName.TryGetValue(colorSpaceName, out PdfColorSpaceConverter? cachedColorSpace))
        {
            return cachedColorSpace;
        }

        PdfColorSpaceConverter? colorSpace = _document.ColorSpaceResolver.ResolveByObject(_colorSpaceDictionary?.GetObject(colorSpaceName), allowsPattern: true);
        _colorSpacesByName[colorSpaceName] = colorSpace;

        return colorSpace;
    }

    /// <summary>
    /// Gets the spaces naming spot colorants these resources declare themselves: the /ColorSpace entries, then the
    /// color spaces of the images, shadings and shading patterns.
    /// </summary>
    public IReadOnlyList<PdfColorSpaceConverter> GetSpotColorSpaces()
    {
        if (_spotColorSpaces == null)
        {
            _spotColorSpaces = CollectSpotColorSpaces();
        }

        return _spotColorSpaces;
    }

    /// <summary>
    /// Gets the resources of the forms, tiling patterns and Type 3 fonts these resources declare, each once.
    /// </summary>
    public IReadOnlyList<PdfResourceNode> GetNestedResources()
    {
        if (_nestedResources == null)
        {
            _nestedResources = CollectNestedResources();
        }

        return _nestedResources;
    }

    /// <summary>
    /// Get (and cache) an XObject by resource name from the /XObject dictionary. Returns null if not found.
    /// Checks the document-level XObject cache by indirect reference before resolving the object.
    /// </summary>
    public PdfXObject? GetXObject(in PdfString xObjectName)
    {
        if (_xObjectsByName.TryGetValue(xObjectName, out PdfXObject? cachedXObject))
        {
            return cachedXObject;
        }

        if (_xObjectDictionary == null)
        {
            return null;
        }

        PdfXObject? xObject = PdfXObject.GetXObject(_xObjectDictionary, xObjectName);
        _xObjectsByName[xObjectName] = xObject;

        return xObject;
    }

    /// <summary>
    /// Get (and cache) a shading by resource name from the /Shading dictionary. Returns null if not found.
    /// Checks the document-level shading cache by indirect reference before resolving the object.
    /// </summary>
    /// <param name="shadingName">Resource name of the shading.</param>
    /// <param name="observer">Execution observer for progress and cancellation while the shading is decoded.</param>
    public PdfShading? GetShading(in PdfString shadingName, IPdfExecutionObserver? observer)
    {
        if (_shadingsByName.TryGetValue(shadingName, out PdfShading? cachedShading))
        {
            return cachedShading;
        }

        if (_shadingDictionary == null)
        {
            return null;
        }

        PdfShading? shading = PdfShading.GetShading(_shadingDictionary, shadingName, observer);
        _shadingsByName[shadingName] = shading;

        return shading;
    }

    /// <summary>
    /// Get (and cache) the optional content membership a /Properties resource name refers to. Returns
    /// null if not found or if the entry describes no membership.
    /// Checks the document-level membership cache by indirect reference before resolving the object.
    /// </summary>
    public PdfOptionalContentMembership? GetOptionalContent(in PdfString propertiesName)
    {
        if (_optionalContentByName.TryGetValue(propertiesName, out PdfOptionalContentMembership? cachedMembership))
        {
            return cachedMembership;
        }

        PdfOptionalContentMembership? membership = _document.ObjectCache.GetOrCreate(_propertiesDictionary, propertiesName, PdfOptionalContentMembership.FromObject);
        _optionalContentByName[propertiesName] = membership;

        return membership;
    }

    /// <summary>
    /// Get the dictionary a /Properties resource name refers to. Returns null if not found.
    /// </summary>
    public PdfDictionary? GetProperties(in PdfString propertiesName)
    {
        if (_propertiesByName.TryGetValue(propertiesName, out PdfDictionary? cachedProperties))
        {
            return cachedProperties;
        }

        PdfDictionary? properties = _propertiesDictionary?.GetDictionary(propertiesName);
        _propertiesByName[propertiesName] = properties;

        return properties;
    }

    /// <summary>
    /// Get the associated files a /Properties resource name refers to. Returns null if not found.
    /// </summary>
    public List<PdfFileSpecification>? GetAssociatedFiles(in PdfString propertiesName)
    {
        if (_associatedFilesByName.TryGetValue(propertiesName, out List<PdfFileSpecification>? cachedAssociatedFiles))
        {
            return cachedAssociatedFiles;
        }

        List<PdfFileSpecification>? associatedFiles = PdfFileSpecification.GetFileSpecifications(_propertiesDictionary?.GetArray(propertiesName));
        _associatedFilesByName[propertiesName] = associatedFiles;

        return associatedFiles;
    }

    /// <summary>
    /// Get (and cache) a font by resource name. Returns null if not found or cannot be created.
    /// Checks the document-level font cache by indirect reference before resolving the object.
    /// </summary>
    public PdfFont? GetFont(in PdfString fontName)
    {
        if (_fontsByName.TryGetValue(fontName, out PdfFont? cachedFont))
        {
            return cachedFont;
        }

        if (_fontDictionary == null)
        {
            return null;
        }

        PdfFont? font = PdfFont.GetFont(_fontDictionary, fontName);
        _fontsByName[fontName] = font;

        return font;
    }

    /// <summary>
    /// Get (and cache) a pattern by resource name from /Pattern dictionary. Returns null if not found or unsupported.
    /// Checks document-level pattern cache first when indirect reference is present.
    /// </summary>
    /// <param name="patternName">Resource name of the pattern.</param>
    /// <param name="state">
    /// Graphics state the pattern is selected in, supplying the recursion guard, the execution observer and the
    /// rendering parameters while the pattern is read the first time.
    /// </param>
    public PdfPattern? GetPattern(in PdfString patternName, PdfGraphicsState state)
    {
        if (_patternsByName.TryGetValue(patternName, out PdfPattern? cachedPattern))
        {
            return cachedPattern;
        }

        PdfPattern? pattern = _document.ObjectCache.GetOrCreate(_patternDictionary, patternName, patternObject => PdfPatternParser.ParsePattern(patternObject, state));
        _patternsByName[patternName] = pattern;

        return pattern;
    }

    /// <summary>
    /// Get (and cache) the graphics state parameters of an ExtGState entry identified by name. Returns null if not found.
    /// </summary>
    /// <param name="graphicsStateName">Name of the ExtGState resource (/GS)</param>
    public PdfGraphicsStateParameters? GetGraphicsStateParameters(in PdfString graphicsStateName)
    {
        if (_graphicsStateParametersByName.TryGetValue(graphicsStateName, out PdfGraphicsStateParameters? cachedParameters))
        {
            return cachedParameters;
        }

        if (_extGStateDictionary == null)
        {
            return null;
        }

        PdfGraphicsStateParameters? parameters = PdfGraphicsStateParameters.GetGraphicsStateParameters(_extGStateDictionary, graphicsStateName);
        _graphicsStateParametersByName[graphicsStateName] = parameters;

        return parameters;
    }

    private static void AddSpotColorSpace(List<PdfColorSpaceConverter> spotColorSpaces, PdfColorSpaceConverter? colorSpace)
    {
        if (colorSpace != null && HasSpotColorant(colorSpace) && !spotColorSpaces.Contains(colorSpace))
        {
            spotColorSpaces.Add(colorSpace);
        }
    }

    private static void AddNestedResources(List<PdfResourceNode> nestedResources, PdfResourceNode? resources)
    {
        if (resources != null && !nestedResources.Contains(resources))
        {
            nestedResources.Add(resources);
        }
    }

    private static bool HasSpotColorant(PdfColorSpaceConverter colorSpace)
    {
        foreach (PdfNamedColorant colorant in colorSpace.Colorants)
        {
            if (colorant.IsSpot)
            {
                return true;
            }
        }

        return false;
    }

    private List<PdfColorSpaceConverter> CollectSpotColorSpaces()
    {
        List<PdfColorSpaceConverter> spotColorSpaces = [];

        if (_colorSpaceDictionary != null)
        {
            foreach (PdfString name in _colorSpaceDictionary.Keys)
            {
                AddSpotColorSpace(spotColorSpaces, GetColorSpace(name));
            }
        }

        if (_xObjectDictionary != null)
        {
            foreach (PdfString name in _xObjectDictionary.Keys)
            {
                if (GetXObject(name) is PdfImage image)
                {
                    AddSpotColorSpace(spotColorSpaces, image.Decoder.ColorSpace);
                }
            }
        }

        if (_shadingDictionary != null)
        {
            foreach (PdfString name in _shadingDictionary.Keys)
            {
                AddSpotColorSpace(spotColorSpaces, PdfShading.GetColorSpace(_shadingDictionary, name));
            }
        }

        if (_patternDictionary != null)
        {
            foreach (PdfString name in _patternDictionary.Keys)
            {
                AddSpotColorSpace(spotColorSpaces, PdfPatternParser.GetShadingColorSpace(_patternDictionary, name));
            }
        }

        return spotColorSpaces;
    }

    private List<PdfResourceNode> CollectNestedResources()
    {
        List<PdfResourceNode> nestedResources = [];

        if (_xObjectDictionary != null)
        {
            foreach (PdfString name in _xObjectDictionary.Keys)
            {
                if (GetXObject(name) is PdfForm form)
                {
                    AddNestedResources(nestedResources, form.Resources);
                }
            }
        }

        if (_patternDictionary != null)
        {
            foreach (PdfString name in _patternDictionary.Keys)
            {
                AddNestedResources(nestedResources, PdfPatternParser.GetTilingResources(_patternDictionary, name));
            }
        }

        if (_fontDictionary != null)
        {
            AddType3Fonts(nestedResources, _fontDictionary);
        }

        return nestedResources;
    }

    private void AddType3Fonts(List<PdfResourceNode> nestedResources, PdfDictionary fontDictionary)
    {
        foreach (PdfString name in fontDictionary.Keys)
        {
            PdfDictionary? font = fontDictionary.GetDictionary(name);
            if (font != null
                && font.GetNameOrDefault(PdfTokens.SubtypeKey).AsEnum<PdfFontSubType>() == PdfFontSubType.Type3
                && GetFont(name) is PdfType3Font type3Font)
            {
                AddNestedResources(nestedResources, type3Font.Resources);
            }
        }
    }
}

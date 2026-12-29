using Microsoft.Extensions.Logging;
using PdfPixel.Color.ColorSpace;
using PdfPixel.Commands;
using PdfPixel.Files;
using PdfPixel.Fonts;
using PdfPixel.Objects;
using PdfPixel.OptionalContent;
using PdfPixel.Parsing;
using PdfPixel.Pattern;
using PdfPixel.Rendering;
using PdfPixel.Shading;
using System.Collections.Generic;

namespace PdfPixel.Resources;

/// <summary>
/// Resources a content stream resolves its names against: a resource dictionary and, for pages, the
/// resources inherited from the page tree. Each name is looked up in the own dictionary first and then
/// in the inherited resources.
/// </summary>
public sealed class PdfResourceNode
{
    private readonly ILogger<PdfResourceNode> _logger;
    private readonly PdfResourceDictionary _resources;
    private readonly PdfResourceNode? _parent;
    private readonly PdfColorSpaceResolver _colorSpaceResolver;
    private List<PdfColorSpaceConverter>? _spotColorSpaces;
    private List<PdfResourceNode>? _nestedResources;
    private List<PdfNamedColorant>? _spotColorants;

    /// <summary>
    /// Initializes a new instance.
    /// </summary>
    /// <param name="document">Owning document.</param>
    /// <param name="resources">Own resource dictionary.</param>
    /// <param name="parent">Inherited resources, or null when nothing is inherited.</param>
    internal PdfResourceNode(IPdfDocumentInternal document, PdfResourceDictionary resources, PdfResourceNode? parent)
    {
        _logger = document.LoggerFactory.CreateLogger<PdfResourceNode>();
        _resources = resources;
        _parent = parent;
        _colorSpaceResolver = document.ColorSpaceResolver;
        DeviceColorMapping = new PdfDeviceColorMapping(
            ResolveDeviceColorSpace(PdfTokens.DefaultGrayKey, 1),
            ResolveDeviceColorSpace(PdfTokens.DefaultRGBKey, 3),
            ResolveDeviceColorSpace(PdfTokens.DefaultCMYKKey, 4));
    }

    /// <summary>
    /// Color spaces device color values selected with these resources are interpreted in.
    /// </summary>
    public PdfDeviceColorMapping DeviceColorMapping { get; }

    /// <summary>
    /// Returns the spaces naming spot colorants these resources declare themselves, inherited ones included: their
    /// /ColorSpace entries and the color spaces of their images, shadings and shading patterns.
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
    /// Returns the resources of the forms, tiling patterns and Type 3 fonts nested in these resources, at any depth,
    /// each once, depth first in the order the resources declare them.
    /// </summary>
    public IReadOnlyList<PdfResourceNode> GetNestedResources()
    {
        if (_nestedResources == null)
        {
            List<PdfResourceNode> nestedResources = [];
            HashSet<PdfResourceNode> walkedResources = [this];

            AddNestedResources(this, nestedResources, walkedResources);
            _nestedResources = nestedResources;
        }

        return _nestedResources;
    }

    /// <summary>
    /// Returns the spot colorants these resources and their nested resources declare, one per name, as the first color
    /// space naming it shows it.
    /// </summary>
    public IReadOnlyList<PdfNamedColorant> GetSpotColorants()
    {
        if (_spotColorants == null)
        {
            List<PdfNamedColorant> spotColorants = [];

            AddSpotColorants(this, spotColorants);

            foreach (PdfResourceNode nestedResources in GetNestedResources())
            {
                AddSpotColorants(nestedResources, spotColorants);
            }

            _spotColorants = spotColorants;
        }

        return _spotColorants;
    }

    /// <summary>
    /// Creates resources holding no resource dictionary entries.
    /// </summary>
    /// <param name="document">Owning document.</param>
    internal static PdfResourceNode CreateEmpty(IPdfDocumentInternal document)
    {
        PdfResourceDictionary emptyResources = new(new PdfDictionary(document));
        return new PdfResourceNode(document, emptyResources, null);
    }

    /// <summary>
    /// Get an XObject by resource name. Returns null if not found.
    /// </summary>
    public PdfXObject? GetXObject(in PdfString xObjectName)
    {
        for (var node = this; node != null; node = node._parent)
        {
            PdfXObject? xObject = node._resources.GetXObject(xObjectName);
            if (xObject != null)
            {
                return xObject;
            }
        }

        _logger.LogWarning("XObject '{XObjectName}' could not be resolved from the /XObject resources.", xObjectName);
        return null;
    }

    /// <summary>
    /// Get a shading by resource name. Returns null if not found.
    /// </summary>
    /// <param name="shadingName">Resource name of the shading.</param>
    /// <param name="observer">Execution observer for progress and cancellation while the shading is decoded.</param>
    public PdfShading? GetShading(in PdfString shadingName, IPdfExecutionObserver? observer)
    {
        for (var node = this; node != null; node = node._parent)
        {
            PdfShading? shading = node._resources.GetShading(shadingName, observer);
            if (shading != null)
            {
                return shading;
            }
        }

        _logger.LogWarning("Shading '{ShadingName}' could not be resolved from the /Shading resources.", shadingName);
        return null;
    }

    /// <summary>
    /// Get the optional content membership a /Properties resource name refers to. Returns
    /// null if not found or if the entry describes no membership.
    /// </summary>
    public PdfOptionalContentMembership? GetOptionalContent(in PdfString propertiesName)
    {
        for (var node = this; node != null; node = node._parent)
        {
            PdfOptionalContentMembership? membership = node._resources.GetOptionalContent(propertiesName);
            if (membership != null)
            {
                return membership;
            }
        }

        return null;
    }

    /// <summary>
    /// Get the dictionary a /Properties resource name refers to. Returns null if not found.
    /// </summary>
    public PdfDictionary? GetProperties(in PdfString propertiesName)
    {
        for (var node = this; node != null; node = node._parent)
        {
            PdfDictionary? properties = node._resources.GetProperties(propertiesName);
            if (properties != null)
            {
                return properties;
            }
        }

        return null;
    }

    /// <summary>
    /// Get the associated files a /Properties resource name refers to. Returns null if not found.
    /// </summary>
    public List<PdfFileSpecification>? GetAssociatedFiles(in PdfString propertiesName)
    {
        for (var node = this; node != null; node = node._parent)
        {
            List<PdfFileSpecification>? associatedFiles = node._resources.GetAssociatedFiles(propertiesName);
            if (associatedFiles != null)
            {
                return associatedFiles;
            }
        }

        return null;
    }

    /// <summary>
    /// Get a font by resource name. Returns null if not found or cannot be created.
    /// </summary>
    public PdfFont? GetFont(in PdfString fontName)
    {
        for (var node = this; node != null; node = node._parent)
        {
            PdfFont? font = node._resources.GetFont(fontName);
            if (font != null)
            {
                return font;
            }
        }

        _logger.LogWarning("Font '{FontName}' could not be resolved from the /Font resources.", fontName);
        return null;
    }

    /// <summary>
    /// Get a pattern by resource name. Returns null if not found or unsupported.
    /// </summary>
    /// <param name="patternName">Resource name of the pattern.</param>
    /// <param name="state">
    /// Graphics state the pattern is selected in, supplying the recursion guard, the execution observer and the
    /// rendering parameters while the pattern is read the first time.
    /// </param>
    public PdfPattern? GetPattern(in PdfString patternName, PdfGraphicsState state)
    {
        for (var node = this; node != null; node = node._parent)
        {
            PdfPattern? pattern = node._resources.GetPattern(patternName, state);
            if (pattern != null)
            {
                return pattern;
            }
        }

        _logger.LogWarning("Pattern '{PatternName}' could not be resolved from the /Pattern resources.", patternName);
        return null;
    }

    /// <summary>
    /// Get the graphics state parameters of an ExtGState by resource name. Returns null if not found.
    /// </summary>
    internal PdfGraphicsStateParameters? GetGraphicsStateParameters(in PdfString graphicsStateName)
    {
        for (var node = this; node != null; node = node._parent)
        {
            PdfGraphicsStateParameters? parameters = node._resources.GetGraphicsStateParameters(graphicsStateName);
            if (parameters != null)
            {
                return parameters;
            }
        }

        _logger.LogWarning("ExtGState '{GraphicsStateName}' is not present in the /ExtGState resources.", graphicsStateName);
        return null;
    }

    /// <summary>
    /// Resolves a color space operand. A /ColorSpace resource name is looked up in these resources; DeviceGray,
    /// DeviceRGB, DeviceCMYK and Pattern always name the color space itself, and arrays are resolved by the document.
    /// </summary>
    /// <param name="value">The color space operand.</param>
    /// <param name="allowsPattern">
    /// Whether a Pattern color space is resolved: only where a color space is selected for painting; anywhere else it
    /// is logged and resolved as absent.
    /// </param>
    /// <returns>The color space, or <see langword="null"/> when <paramref name="value"/> names none.</returns>
    public PdfColorSpaceConverter? ResolveColorSpace(PdfValue? value, bool allowsPattern = false)
    {
        PdfString? name = value?.AsName();
        if (name != null && !IsColorSpaceFamilyName(name.Value))
        {
            PdfColorSpaceConverter? resource = GetColorSpace(name.Value);
            if (resource != null)
            {
                return ExcludePattern(resource, allowsPattern);
            }
        }

        return _colorSpaceResolver.ResolveByValue(value, allowsPattern);
    }

    /// <summary>
    /// Returns the spaces naming spot colorants these resources declare themselves, inherited ones included.
    /// </summary>
    private List<PdfColorSpaceConverter> CollectSpotColorSpaces()
    {
        List<PdfColorSpaceConverter> spotColorSpaces = [];

        for (var node = this; node != null; node = node._parent)
        {
            foreach (PdfColorSpaceConverter spotColorSpace in node._resources.GetSpotColorSpaces())
            {
                if (!spotColorSpaces.Contains(spotColorSpace))
                {
                    spotColorSpaces.Add(spotColorSpace);
                }
            }
        }

        return spotColorSpaces;
    }

    private static void AddNestedResources(PdfResourceNode resources, List<PdfResourceNode> nestedResources, HashSet<PdfResourceNode> walkedResources)
    {
        for (PdfResourceNode? node = resources; node != null; node = node._parent)
        {
            foreach (PdfResourceNode declaredResources in node._resources.GetNestedResources())
            {
                if (walkedResources.Add(declaredResources))
                {
                    nestedResources.Add(declaredResources);
                    AddNestedResources(declaredResources, nestedResources, walkedResources);
                }
            }
        }
    }

    private static void AddSpotColorants(PdfResourceNode resources, List<PdfNamedColorant> spotColorants)
    {
        foreach (PdfColorSpaceConverter spotColorSpace in resources.GetSpotColorSpaces())
        {
            foreach (PdfNamedColorant colorant in spotColorSpace.Colorants)
            {
                if (colorant.IsSpot && !spotColorants.Exists(existingColorant => existingColorant.Name == colorant.Name))
                {
                    spotColorants.Add(colorant);
                }
            }
        }
    }

    private PdfColorSpaceConverter? ResolveDeviceColorSpace(in PdfString defaultKey, int componentCount)
    {
        PdfColorSpaceConverter? converter = ExcludePattern(GetColorSpace(defaultKey), allowsPattern: false);
        if (converter != null && !converter.IsDevice && converter.Components == componentCount)
        {
            return converter;
        }

        return null;
    }

    /// <summary>
    /// Returns the color space a /ColorSpace resource name refers to, a Pattern color space included, or
    /// <see langword="null"/> when no resources declare it.
    /// </summary>
    private PdfColorSpaceConverter? GetColorSpace(in PdfString colorSpaceName)
    {
        for (var node = this; node != null; node = node._parent)
        {
            PdfColorSpaceConverter? colorSpace = node._resources.GetColorSpace(colorSpaceName);
            if (colorSpace != null)
            {
                return colorSpace;
            }
        }

        return null;
    }

    private PdfColorSpaceConverter? ExcludePattern(PdfColorSpaceConverter? colorSpace, bool allowsPattern)
    {
        if (!allowsPattern && colorSpace is PdfPatternColorSpaceConverter)
        {
            _logger.LogWarning("A Pattern color space resource is used where colors are given by components; it is ignored.");

            return null;
        }

        return colorSpace;
    }

    private static bool IsColorSpaceFamilyName(in PdfString name)
    {
        PdfColorSpaceType family = name.AsEnum<PdfColorSpaceType>();

        return family == PdfColorSpaceType.DeviceGray
            || family == PdfColorSpaceType.DeviceRGB
            || family == PdfColorSpaceType.DeviceCMYK
            || family == PdfColorSpaceType.Pattern;
    }
}

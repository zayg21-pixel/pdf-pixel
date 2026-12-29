using PdfPixel.Color.ColorSpace;
using PdfPixel.Snap.Color;
using PdfPixel.Transparency;
using System;

namespace PdfPixel.Snap.Transparency;

/// <summary>
/// The group a layer composites as, resolved against the layer it opens in (ISO 32000-2 11.4.5, 11.4.6, 11.7.2).
/// </summary>
internal sealed class SnapLayerGroup
{
    private SnapLayerGroup(
        PdfColorSpaceConverter colorSpace,
        PdfDeviceColorMapping deviceColorMapping,
        PdfDeviceColorMapping contentColorMapping,
        bool isolated,
        bool knockout,
        SnapSpotColorants spotColorants)
    {
        ColorSpace = colorSpace;
        DeviceColorMapping = deviceColorMapping;
        ContentColorMapping = contentColorMapping;
        Isolated = isolated;
        Knockout = knockout;
        SpotColorants = spotColorants;
    }

    /// <summary>
    /// Gets the blending color space the layer composites in.
    /// </summary>
    public PdfColorSpaceConverter ColorSpace { get; }

    /// <summary>
    /// Gets the color spaces device colors of <see cref="ColorSpace"/> are interpreted in.
    /// </summary>
    public PdfDeviceColorMapping DeviceColorMapping { get; }

    /// <summary>
    /// Gets the color spaces device colors painted in the group are interpreted in when no default color space is.
    /// </summary>
    public PdfDeviceColorMapping ContentColorMapping { get; }

    /// <summary>
    /// Gets the spot colorants the layer keeps after the components of its color space.
    /// </summary>
    public SnapSpotColorants SpotColorants { get; }

    /// <summary>
    /// Gets the number of color components of the layer, spot colorants included.
    /// </summary>
    public int ComponentCount => ColorSpace.Components + SpotColorants.Count;

    /// <summary>
    /// Gets whether the group is isolated: declared so, or opened without a parent.
    /// </summary>
    public bool Isolated { get; }

    /// <summary>
    /// Gets whether the group is knockout.
    /// </summary>
    public bool Knockout { get; }

    /// <summary>
    /// Resolves <paramref name="group"/> opened in <paramref name="parent"/>; a device color space it declares is
    /// replaced by the one <paramref name="defaultColorSpaces"/>, of the content drawing the group, give it (11.6.6,
    /// Table 147), its device colors otherwise interpreted in <paramref name="contentColorMapping"/>, in which a CIE-based
    /// color space it declares replaces the device color space of as many colorants (11.7.2).
    /// </summary>
    public static SnapLayerGroup Resolve(
        PdfTransparencyGroupContext group,
        SnapLayer parent,
        PdfDeviceColorMapping defaultColorSpaces,
        PdfDeviceColorMapping contentColorMapping)
    {
        PdfColorSpaceConverter? declaredColorSpace = null;

        if (group.Isolated)
        {
            declaredColorSpace = GetDeclaredColorSpace(group, defaultColorSpaces);
        }

        if (declaredColorSpace == null)
        {
            return new SnapLayerGroup(parent.ColorSpace, parent.DeviceColorMapping, contentColorMapping, group.Isolated, group.Knockout, parent.SpotColorants);
        }
        else if (declaredColorSpace.IsDevice)
        {
            PdfColorSpaceConverter colorSpace = GetNearestCieColorSpace(parent, declaredColorSpace.Components) ?? declaredColorSpace;

            return new SnapLayerGroup(colorSpace, contentColorMapping, contentColorMapping, group.Isolated, group.Knockout, parent.SpotColorants);
        }
        else
        {
            PdfDeviceColorMapping groupColorMapping = contentColorMapping.WithColorSpace(declaredColorSpace);

            return new SnapLayerGroup(declaredColorSpace, contentColorMapping, groupColorMapping, group.Isolated, group.Knockout, parent.SpotColorants);
        }
    }

    /// <summary>
    /// Resolves <paramref name="group"/> opened without a parent, its device colors and those painted in it interpreted in
    /// <paramref name="deviceColorMapping"/>; the color space it declares is found as <see cref="Resolve"/> does.
    /// </summary>
    public static SnapLayerGroup ResolveRoot(
        PdfTransparencyGroupContext group,
        PdfDeviceColorMapping defaultColorSpaces,
        PdfDeviceColorMapping deviceColorMapping)
    {
        PdfColorSpaceConverter? declaredColorSpace = GetDeclaredColorSpace(group, defaultColorSpaces);
        PdfColorSpaceConverter colorSpace = declaredColorSpace ?? PdfDeviceRgbColorSpaceConverter.Instance;

        return new SnapLayerGroup(colorSpace, deviceColorMapping, deviceColorMapping, isolated: true, group.Knockout, SnapSpotColorants.Empty);
    }

    /// <summary>
    /// Returns the group keeping <paramref name="spotColorants"/>.
    /// </summary>
    public SnapLayerGroup WithSpotColorants(SnapSpotColorants spotColorants)
        => new(ColorSpace, DeviceColorMapping, ContentColorMapping, Isolated, Knockout, spotColorants);

    /// <summary>
    /// Returns the group compositing in <paramref name="colorSpace"/>, its device colors interpreted in
    /// <paramref name="deviceColorMapping"/>.
    /// </summary>
    public SnapLayerGroup WithColorSpace(PdfColorSpaceConverter colorSpace, PdfDeviceColorMapping deviceColorMapping)
        => new(colorSpace, deviceColorMapping, ContentColorMapping, Isolated, Knockout, SpotColorants);

    /// <summary>
    /// Returns the blending color space <paramref name="group"/> declares, or <see langword="null"/> when it declares none.
    /// </summary>
    private static PdfColorSpaceConverter? GetDeclaredColorSpace(PdfTransparencyGroupContext group, PdfDeviceColorMapping defaultColorSpaces)
    {
        if (group.ColorSpace == null)
        {
            return null;
        }
        else
        {
            return defaultColorSpaces.Interpret(group.ColorSpace).GetBlendingColorSpace();
        }
    }

    /// <summary>
    /// Returns the nearest CIE-based blending color space of <paramref name="componentCount"/> colorants among
    /// <paramref name="layer"/> and its ancestors, or <see langword="null"/> when none is.
    /// </summary>
    private static PdfColorSpaceConverter? GetNearestCieColorSpace(SnapLayer layer, int componentCount)
    {
        for (SnapLayer? ancestor = layer; ancestor != null; ancestor = ancestor.Parent)
        {
            if (!ancestor.ColorSpace.IsDevice
                && ancestor.ColorSpace.Components == componentCount)
            {
                return ancestor.ColorSpace;
            }
        }

        return null;
    }
}

using PdfPixel.Color.ColorSpace;
using PdfPixel.Snap.Color;
using PdfPixel.Transparency;
using System;

namespace PdfPixel.Snap.Transparency;

/// <summary>
/// The group a layer composites as, resolved against the layer it opens in: its blending color space and the mapping
/// its device colors are interpreted in, whether it is isolated and whether it is knockout (ISO 32000-2 11.4.5, 11.4.6,
/// 11.7.2).
/// </summary>
internal sealed class SnapLayerGroup
{
    private SnapLayerGroup(
        PdfColorSpaceConverter colorSpace,
        PdfDeviceColorMapping deviceColorMapping,
        bool isolated,
        bool knockout,
        SnapSpotColorants spotColorants)
    {
        ColorSpace = colorSpace;
        DeviceColorMapping = deviceColorMapping;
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
    /// Resolves <paramref name="group"/> opened in <paramref name="parent"/>, or as a root without one, declared by a
    /// host whose device colors are interpreted in <paramref name="hostMapping"/>: a color space the group declares is
    /// interpreted in that mapping (11.6.6, Table 147), one it takes from its parent in the parent's.
    /// </summary>
    public static SnapLayerGroup Resolve(PdfTransparencyGroupContext group, SnapLayer? parent, PdfDeviceColorMapping hostMapping)
    {
        if (group == null)
        {
            throw new ArgumentNullException(nameof(group));
        }

        if (hostMapping == null)
        {
            throw new ArgumentNullException(nameof(hostMapping));
        }

        bool isolated = group.Isolated || parent == null;
        PdfColorSpaceConverter? declaredColorSpace = GetDeclaredColorSpace(group, parent, isolated);

        if (parent == null)
        {
            PdfColorSpaceConverter colorSpace = declaredColorSpace ?? PdfDeviceRgbColorSpaceConverter.Instance;

            return new SnapLayerGroup(colorSpace, hostMapping, isolated, group.Knockout, SnapSpotColorants.Empty);
        }
        else if (declaredColorSpace == null)
        {
            return new SnapLayerGroup(parent.ColorSpace, parent.DeviceColorMapping, isolated, group.Knockout, parent.SpotColorants);
        }
        else
        {
            return new SnapLayerGroup(declaredColorSpace, hostMapping, isolated, group.Knockout, parent.SpotColorants);
        }
    }

    /// <summary>
    /// Returns the group keeping <paramref name="spotColorants"/>.
    /// </summary>
    public SnapLayerGroup WithSpotColorants(SnapSpotColorants spotColorants)
        => new(ColorSpace, DeviceColorMapping, Isolated, Knockout, spotColorants);

    /// <summary>
    /// Returns the group compositing in <paramref name="colorSpace"/>, interpreted in the group's mapping.
    /// </summary>
    public SnapLayerGroup WithColorSpace(PdfColorSpaceConverter colorSpace)
        => new(colorSpace, DeviceColorMapping, Isolated, Knockout, SpotColorants);

    /// <summary>
    /// Returns the color space an isolated group declares to composite in (11.7.2), a device space replaced by the
    /// nearest CIE-based ancestor's of as many colorants, or <see langword="null"/> when the group takes its parent's:
    /// it is not isolated or declares none.
    /// </summary>
    private static PdfColorSpaceConverter? GetDeclaredColorSpace(PdfTransparencyGroupContext group, SnapLayer? parent, bool isolated)
    {
        PdfColorSpaceConverter? declaredColorSpace = null;

        if (group.ColorSpace != null)
        {
            declaredColorSpace = group.ColorSpace.GetBlendingColorSpace();
        }

        if (!isolated || declaredColorSpace == null)
        {
            return null;
        }
        else if (declaredColorSpace.IsDevice)
        {
            return GetNearestCieColorSpace(parent, declaredColorSpace.Components) ?? declaredColorSpace;
        }
        else
        {
            return declaredColorSpace;
        }
    }

    /// <summary>
    /// Returns the nearest CIE-based blending color space of <paramref name="componentCount"/> colorants among
    /// <paramref name="layer"/> and its ancestors, or <see langword="null"/> when none is.
    /// </summary>
    private static PdfColorSpaceConverter? GetNearestCieColorSpace(SnapLayer? layer, int componentCount)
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

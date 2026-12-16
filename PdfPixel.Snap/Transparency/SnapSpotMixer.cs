using PdfPixel.Color;
using PdfPixel.Color.ColorSpace;
using PdfPixel.Snap.Color;
using System;
using System.Numerics;
using System.Runtime.CompilerServices;

namespace PdfPixel.Snap.Transparency;

/// <summary>
/// Mixes a color with spot colorants into the process components of a target color space (ISO 32000-2 11.7.3), as
/// Acrobat's overprint preview does: the process color in CIE XYZ, relative to the paper, multiplied by each colorant's
/// solid (its alternate at tint 1) relative to its paper, laid down by the amount the target's DeviceGray profile gives
/// its tint.
/// </summary>
internal sealed class SnapSpotMixer
{
    private readonly SnapColorConverter _toProfileConnection;
    private readonly SnapColorConverter _fromProfileConnection;
    private readonly SnapColorConverter _grayToProfileConnection;
    private readonly Vector4[] _solids;
    private readonly Vector4 _paper;
    private readonly Vector4 _paperScale;
    private readonly float _grayPaperLuminance;
    private readonly float _inverseGrayLuminanceRange;
    private readonly int _processComponentCount;

    /// <summary>
    /// Initializes the mixer of the colors <paramref name="key"/> converts, its conversions taken from
    /// <paramref name="cache"/>.
    /// </summary>
    public SnapSpotMixer(in SnapColorConverterKey key, PdfSnapCache cache)
    {
        SnapColorConverterKey fromProfileConnectionKey = new(
            SnapXyzColorSpaceConverter.Instance,
            PdfDeviceColorMapping.None,
            SnapSpotColorants.Empty,
            key.RenderingIntent,
            key.UseBlackPointCompensation,
            transferFunction: null,
            key.TargetColorSpace,
            key.TargetDeviceColorMapping,
            key.TargetSpotColorants);

        _toProfileConnection = GetToProfileConnection(key.SourceColorSpace, key.SourceDeviceColorMapping, key, cache);
        _fromProfileConnection = cache.GetColorConverter(fromProfileConnectionKey);
        _grayToProfileConnection = GetToProfileConnection(PdfDeviceGrayColorSpaceConverter.Instance, key.TargetDeviceColorMapping, key, cache);
        _processComponentCount = _toProfileConnection.SourceComponentCount;
        _paper = GetProfileConnectionPaper(_toProfileConnection, key.SourceColorSpace);
        _paperScale = Vector4.One / _paper;
        _grayPaperLuminance = GetGrayLuminance(1f);
        _inverseGrayLuminanceRange = 1f / (_grayPaperLuminance - GetGrayLuminance(0f));
        _solids = new Vector4[key.SourceSpotColorants.Count];

        for (int spot = 0; spot < _solids.Length; spot++)
        {
            _solids[spot] = GetSolid(key.SourceSpotColorants[spot], key, cache);
        }
    }

    /// <summary>
    /// Mixes the process and spot components at <paramref name="components"/> into <paramref name="destination"/>.
    /// </summary>
    public void Mix(ref float components, ref float destination)
    {
        Vector4 mixed = Convert(_toProfileConnection, ref components) * _paperScale;

        for (int spot = 0; spot < _solids.Length; spot++)
        {
            float tint = Unsafe.Add(ref components, _processComponentCount + spot);

            if (tint > 0)
            {
                mixed *= Vector4.One - (GetInkAmount(tint) * (Vector4.One - _solids[spot]));
            }
        }

        Vector4 result = mixed * _paper;

        _fromProfileConnection.Convert(ref Unsafe.As<Vector4, float>(ref result), ref destination);
    }

    /// <summary>
    /// Returns the share of the way from the paper to the solid a tint lays down: the luminance the DeviceGray profile
    /// gives the gray level 1 − <paramref name="tint"/>, between its paper and its black.
    /// </summary>
    private float GetInkAmount(float tint) => (_grayPaperLuminance - GetGrayLuminance(1 - Math.Min(tint, 1f))) * _inverseGrayLuminanceRange;

    /// <summary>
    /// Returns the luminance the DeviceGray profile gives <paramref name="gray"/>.
    /// </summary>
    private float GetGrayLuminance(float gray) => Convert(_grayToProfileConnection, ref gray).Y;

    /// <summary>
    /// Returns the CIE XYZ of <paramref name="colorant"/>'s alternate color at tint 1, relative to the alternate's paper:
    /// through the Separation space showing it alone when it has one, the DeviceN space naming it otherwise.
    /// </summary>
    private static Vector4 GetSolid(PdfNamedColorant colorant, in SnapColorConverterKey key, PdfSnapCache cache)
    {
        PdfColorSpaceConverter colorSpace;
        PdfColorSpaceConverter alternateSpace;
        int component;

        if (colorant.Separation != null)
        {
            colorSpace = colorant.Separation;
            alternateSpace = colorant.Separation.AlternateSpace;
            component = 0;
        }
        else if (colorant.ColorSpace is PdfDeviceNColorSpaceConverter deviceN)
        {
            colorSpace = deviceN;
            alternateSpace = deviceN.AlternateSpace;
            component = colorant.Component;
        }
        else
        {
            throw new ArgumentException("A spot colorant is named by a Separation or DeviceN color space.", nameof(colorant));
        }

        SnapColorConverter toProfileConnection = GetToProfileConnection(colorSpace, key.SourceDeviceColorMapping, key, cache);
        SnapColorConverter alternateToProfileConnection = GetToProfileConnection(alternateSpace, key.SourceDeviceColorMapping, key, cache);
        var tints = new float[toProfileConnection.SourceComponentCount];
        tints[component] = 1;

        Vector4 solid = Convert(toProfileConnection, ref tints[0]) / GetProfileConnectionPaper(alternateToProfileConnection, alternateSpace);
        solid.W = 1f;

        return solid;
    }

    /// <summary>
    /// Returns the converter of <paramref name="colorSpace"/> into CIE XYZ, its device colors interpreted in the color
    /// spaces <paramref name="mapping"/> gives them, with the conversion settings of <paramref name="key"/>.
    /// </summary>
    private static SnapColorConverter GetToProfileConnection(
        PdfColorSpaceConverter colorSpace,
        PdfDeviceColorMapping mapping,
        in SnapColorConverterKey key,
        PdfSnapCache cache)
    {
        SnapColorConverterKey toProfileConnectionKey = new(
            colorSpace,
            mapping,
            SnapSpotColorants.Empty,
            key.RenderingIntent,
            key.UseBlackPointCompensation,
            transferFunction: null,
            SnapXyzColorSpaceConverter.Instance,
            PdfDeviceColorMapping.None,
            SnapSpotColorants.Empty);

        return cache.GetColorConverter(toProfileConnectionKey);
    }

    /// <summary>
    /// Returns the CIE XYZ <paramref name="toProfileConnection"/> gives the components at <paramref name="components"/>.
    /// </summary>
    private static Vector4 Convert(SnapColorConverter toProfileConnection, ref float components)
    {
        Vector4 color = Vector4.Zero;

        toProfileConnection.Convert(ref components, ref Unsafe.As<Vector4, float>(ref color));

        return color;
    }

    /// <summary>
    /// Returns the CIE XYZ of the paper of <paramref name="colorSpace"/>, its fourth component 1.
    /// </summary>
    private static Vector4 GetProfileConnectionPaper(SnapColorConverter toProfileConnection, PdfColorSpaceConverter colorSpace)
    {
        Vector4 paperComponents = GetPaper(colorSpace);
        Vector4 paper = Convert(toProfileConnection, ref Unsafe.As<Vector4, float>(ref paperComponents));
        paper.W = 1f;

        return paper;
    }

    /// <summary>
    /// Returns the paper of <paramref name="colorSpace"/>: no colorant in a four-component space, L* 100 in Lab, full
    /// components otherwise.
    /// </summary>
    private static Vector4 GetPaper(PdfColorSpaceConverter colorSpace)
    {
        if (colorSpace is PdfLabColorSpaceConverter)
        {
            return new Vector4(100, 0, 0, 1);
        }
        else if (colorSpace.GetBlendingColorModel() == SnapBlendingColorModel.Cmyk)
        {
            return Vector4.Zero;
        }
        else
        {
            return Vector4.One;
        }
    }
}

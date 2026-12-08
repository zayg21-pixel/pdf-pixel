using PdfPixel.Color;
using PdfPixel.Color.ColorSpace;
using PdfPixel.Color.Transform;
using PdfPixel.Functions;
using PdfPixel.Snap.Color;
using System;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace PdfPixel.Snap.Transparency;

/// <summary>
/// Converts a group's colors with spot colorants into the process components of a target color space (ISO 32000-2
/// 11.7.3), as Acrobat's overprint preview does: the process color in CIE XYZ, relative to the paper, multiplied by each
/// colorant's solid (its alternate at tint 1) relative to its paper, laid down by the amount the DeviceGray profile gives
/// its tint.
/// </summary>
internal sealed class SnapSpotMixer
{
    private readonly Vector4[] _solids;
    private readonly ChainedColorTransform _toProfileConnection;
    private readonly ChainedColorTransform _fromProfileConnection;
    private readonly ChainedColorTransform _grayToProfileConnection;
    private readonly Vector4 _paper;
    private readonly Vector4 _paperScale;
    private readonly float _grayPaperLuminance;
    private readonly float _inverseGrayLuminanceRange;
    private readonly int _processComponentCount;
    private readonly int _targetComponentCount;

    public SnapSpotMixer(
        SnapSpotColorants spotColorants,
        PdfColorSpaceConverter groupColorSpace,
        PdfColorSpaceConverter targetColorSpace,
        PdfDeviceProfiles deviceProfiles,
        PdfRenderingIntent renderingIntent,
        bool useBlackPointCompensation)
    {
        _processComponentCount = groupColorSpace.Components;
        _targetComponentCount = targetColorSpace.Components;
        _toProfileConnection = groupColorSpace.GetProfileConnectionTransform(renderingIntent, useBlackPointCompensation)
            ?? deviceProfiles.GetProfileConnectionTransform(_processComponentCount, renderingIntent, useBlackPointCompensation);
        _fromProfileConnection = targetColorSpace.GetFromProfileConnectionTransform(renderingIntent, useBlackPointCompensation)
            ?? deviceProfiles.GetFromProfileConnectionTransform(_targetComponentCount, renderingIntent, useBlackPointCompensation);
        _grayToProfileConnection = deviceProfiles.GetProfileConnectionTransform(1, renderingIntent, useBlackPointCompensation);
        _paper = GetProfileConnectionPaper(_toProfileConnection, groupColorSpace);
        _paperScale = Vector4.One / _paper;
        _grayPaperLuminance = _grayToProfileConnection.Transform(Vector4.One).Y;
        _inverseGrayLuminanceRange = 1f / (_grayPaperLuminance - _grayToProfileConnection.Transform(new Vector4(0, 1, 1, 1)).Y);
        _solids = new Vector4[spotColorants.Count];

        for (int spot = 0; spot < _solids.Length; spot++)
        {
            _solids[spot] = GetSolid(spotColorants[spot], spotColorants.GetDeviceColorMapping(spot), deviceProfiles, renderingIntent, useBlackPointCompensation);
        }
    }

    /// <summary>
    /// Mixes <paramref name="pixelCount"/> colors of <paramref name="componentCount"/> components into the process
    /// components of <paramref name="destination"/>, <paramref name="destinationComponentCount"/> per color.
    /// </summary>
#if !NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
#endif
    public void Mix(in ReadOnlySpan<float> colors, int componentCount, in Span<float> destination, int destinationComponentCount, int pixelCount)
    {
        ref float color = ref MemoryMarshal.GetReference(colors);
        ref float target = ref MemoryMarshal.GetReference(destination);
        Vector4 process = Vector4.One;
        ref float processComponents = ref Unsafe.As<Vector4, float>(ref process);

        for (int index = 0; index < pixelCount; index++)
        {
            for (int component = 0; component < _processComponentCount; component++)
            {
                Unsafe.Add(ref processComponents, component) = Unsafe.Add(ref color, component);
            }

            Vector4 mixed = _toProfileConnection.Transform(process) * _paperScale;

            for (int spot = 0; spot < _solids.Length; spot++)
            {
                float tint = Unsafe.Add(ref color, _processComponentCount + spot);

                if (tint > 0)
                {
                    mixed *= Vector4.One - (GetInkAmount(tint) * (Vector4.One - _solids[spot]));
                }
            }

            Vector4 result = _fromProfileConnection.Transform(mixed * _paper);
            ref float resultComponents = ref Unsafe.As<Vector4, float>(ref result);

            for (int component = 0; component < _targetComponentCount; component++)
            {
                Unsafe.Add(ref target, component) = Unsafe.Add(ref resultComponents, component);
            }

            color = ref Unsafe.Add(ref color, componentCount);
            target = ref Unsafe.Add(ref target, destinationComponentCount);
        }
    }

    /// <summary>
    /// Returns the share of the way from the paper to the solid a tint lays down: the luminance the DeviceGray profile
    /// gives the gray level 1 − <paramref name="tint"/>, between its paper and its black.
    /// </summary>
    private float GetInkAmount(float tint)
    {
        float gray = 1 - Math.Min(tint, 1f);
        float luminance = _grayToProfileConnection.Transform(new Vector4(gray, 1, 1, 1)).Y;

        return (_grayPaperLuminance - luminance) * _inverseGrayLuminanceRange;
    }

    /// <summary>
    /// Returns the CIE XYZ of <paramref name="colorant"/>'s alternate color at tint 1, its device color spaces mapped by
    /// <paramref name="deviceColorMapping"/>, relative to the alternate's paper.
    /// </summary>
    private static Vector4 GetSolid(
        PdfNamedColorant colorant,
        PdfDeviceColorMapping deviceColorMapping,
        PdfDeviceProfiles deviceProfiles,
        PdfRenderingIntent renderingIntent,
        bool useBlackPointCompensation)
    {
        PdfColorSpaceConverter alternateSpace;
        PdfFunction? tintTransform;

        switch (colorant.ColorSpace)
        {
            case PdfSeparationColorSpaceConverter separation:
            {
                alternateSpace = separation.AlternateSpace;
                tintTransform = separation.TintTransform;
                break;
            }
            case PdfDeviceNColorSpaceConverter deviceN:
            {
                alternateSpace = deviceN.AlternateSpace;
                tintTransform = deviceN.TintTransform;
                break;
            }
            default:
            {
                throw new ArgumentException("A spot colorant is named by a Separation or DeviceN color space.", nameof(colorant));
            }
        }

        alternateSpace = deviceColorMapping.Map(alternateSpace);
        ChainedColorTransform toProfileConnection = alternateSpace.GetProfileConnectionTransform(renderingIntent, useBlackPointCompensation)
            ?? deviceProfiles.GetProfileConnectionTransform(alternateSpace.Components, renderingIntent, useBlackPointCompensation);
        var tints = new float[colorant.ColorSpace.Components];
        tints[colorant.Component] = 1;
        ReadOnlySpan<float> alternateValues = tints;

        if (tintTransform != null)
        {
            alternateValues = tintTransform.Evaluate(tints);
        }

        Vector4 alternateColor = Vector4.One;
        ref float alternateComponents = ref Unsafe.As<Vector4, float>(ref alternateColor);
        int count = Math.Min(Math.Min(alternateValues.Length, alternateSpace.Components), 4);

        for (int component = 0; component < count; component++)
        {
            Unsafe.Add(ref alternateComponents, component) = alternateValues[component];
        }

        Vector4 solid = toProfileConnection.Transform(alternateColor) / GetProfileConnectionPaper(toProfileConnection, alternateSpace);
        solid.W = 1f;

        return solid;
    }

    /// <summary>
    /// Returns the CIE XYZ of the paper of <paramref name="colorSpace"/>, its fourth component 1.
    /// </summary>
    private static Vector4 GetProfileConnectionPaper(ChainedColorTransform toProfileConnection, PdfColorSpaceConverter colorSpace)
    {
        Vector4 paper = toProfileConnection.Transform(GetPaper(colorSpace));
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

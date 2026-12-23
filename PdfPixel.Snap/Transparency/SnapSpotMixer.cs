using PdfPixel.Color;
using PdfPixel.Color.ColorSpace;
using PdfPixel.Snap.Color;
using System;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace PdfPixel.Snap.Transparency;

/// <summary>
/// Mixes a color with spot colorants into the process components of a target color space (ISO 32000-2 11.7.3), as
/// Acrobat's overprint preview does.
/// </summary>
internal sealed class SnapSpotMixer
{
    private const int XyzComponentCount = 3;

    private readonly SnapColorConverter _toProfileConnection;
    private readonly SnapColorConverter _fromProfileConnection;
    private readonly SnapColorConverter _grayToProfileConnection;
    private readonly Vector3[] _solids;
    private readonly Vector3 _paper;
    private readonly Vector3 _paperScale;
    private readonly float _grayPaperLuminance;
    private readonly float _inverseGrayLuminanceRange;
    private readonly int _processComponentCount;

    public SnapSpotMixer(in SnapColorConverterKey key, PdfSnapCache cache, SnapScratchBuffer scratch)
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

        _toProfileConnection = GetToProfileConnection(key.SourceColorSpace, key.SourceDeviceColorMapping, key, cache, scratch);
        _fromProfileConnection = cache.GetColorConverter(fromProfileConnectionKey, scratch);
        _grayToProfileConnection = GetToProfileConnection(PdfDeviceGrayColorSpaceConverter.Instance, key.TargetDeviceColorMapping, key, cache, scratch);
        _processComponentCount = _toProfileConnection.SourceComponentCount;
        _paper = GetProfileConnectionPaper(_toProfileConnection, key.SourceColorSpace, scratch);
        _paperScale = Vector3.One / _paper;
        _grayPaperLuminance = GetGrayLuminance(1f, scratch);
        _inverseGrayLuminanceRange = 1f / (_grayPaperLuminance - GetGrayLuminance(0f, scratch));
        _solids = new Vector3[key.SourceSpotColorants.Count];

        for (int spot = 0; spot < _solids.Length; spot++)
        {
            _solids[spot] = GetSolid(key.SourceSpotColorants[spot], key, cache, scratch);
        }
    }

    /// <summary>
    /// Returns the number of bytes the mix of <paramref name="count"/> colors works in.
    /// </summary>
    public int GetBufferLength(int count)
    {
        int xyzLength = count * Unsafe.SizeOf<Vector3>();
        int grayLength = count * sizeof(float);
        int conversionLength = Math.Max(
            _toProfileConnection.GetBufferLength(count),
            Math.Max(_fromProfileConnection.GetBufferLength(count), _grayToProfileConnection.GetBufferLength(count)));

        return (2 * xyzLength) + grayLength + conversionLength;
    }

    /// <summary>
    /// Mixes the process and spot components of <paramref name="count"/> colors of <paramref name="source"/>, starting
    /// <paramref name="sourceStride"/> values apart, into consecutive colors of <paramref name="destination"/>.
    /// <paramref name="buffer"/> is the <see cref="GetBufferLength"/> bytes the mix works in.
    /// </summary>
#if !NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
#endif
    public void Mix(in ReadOnlySpan<float> source, int sourceStride, in Span<float> destination, int count, in Span<byte> buffer)
    {
        int xyzLength = count * Unsafe.SizeOf<Vector3>();
        int grayLength = count * sizeof(float);
        Span<Vector3> colors = MemoryMarshal.Cast<byte, Vector3>(buffer.Slice(0, xyzLength));
        Span<Vector3> grayColors = MemoryMarshal.Cast<byte, Vector3>(buffer.Slice(xyzLength, xyzLength));
        Span<float> grays = MemoryMarshal.Cast<byte, float>(buffer.Slice(2 * xyzLength, grayLength));
        Span<byte> conversionBuffer = buffer.Slice((2 * xyzLength) + grayLength);

        _toProfileConnection.ConvertRow(source, sourceStride, MemoryMarshal.Cast<Vector3, float>(colors), count, conversionBuffer);

        ScaleColors(colors, _paperScale);

        for (int spot = 0; spot < _solids.Length; spot++)
        {
            ReadOnlySpan<float> tints = source.Slice(_processComponentCount + spot);
            ref float tint = ref MemoryMarshal.GetReference(tints);
            ref float gray = ref MemoryMarshal.GetReference(grays);

            for (int index = 0; index < grays.Length; index++)
            {
                gray = 1 - Math.Min(tint, 1f);
                gray = ref Unsafe.Add(ref gray, 1);
                tint = ref Unsafe.Add(ref tint, sourceStride);
            }

            _grayToProfileConnection.ConvertRow(grays, 1, MemoryMarshal.Cast<Vector3, float>(grayColors), count, conversionBuffer);
            MixSpot(colors, tints, sourceStride, grayColors, _solids[spot]);
        }

        ScaleColors(colors, _paper);

        _fromProfileConnection.ConvertRow(MemoryMarshal.Cast<Vector3, float>(colors), XyzComponentCount, destination, count, conversionBuffer);
    }

    private static void ScaleColors(in Span<Vector3> colors, Vector3 scale)
    {
        ref Vector3 color = ref MemoryMarshal.GetReference(colors);

        for (int index = 0; index < colors.Length; index++)
        {
            color *= scale;
            color = ref Unsafe.Add(ref color, 1);
        }
    }

    /// <summary>
    /// Multiplies each of <paramref name="colors"/> by the spot colorant of <paramref name="solid"/> laid down by its
    /// tint: the share of the way from the paper to the solid is the luminance the DeviceGray profile gives the gray
    /// level 1 − tint, between its paper and its black, from the CIE XYZ of that gray in <paramref name="grayColors"/>.
    /// </summary>
    private void MixSpot(in Span<Vector3> colors, in ReadOnlySpan<float> tints, int tintStride, in ReadOnlySpan<Vector3> grayColors, Vector3 solid)
    {
        Vector3 absorption = Vector3.One - solid;
        ref Vector3 color = ref MemoryMarshal.GetReference(colors);
        ref Vector3 grayColor = ref MemoryMarshal.GetReference(grayColors);
        ref float tint = ref MemoryMarshal.GetReference(tints);

        for (int index = 0; index < colors.Length; index++)
        {
            if (tint > 0)
            {
                float inkAmount = (_grayPaperLuminance - grayColor.Y) * _inverseGrayLuminanceRange;
                color *= Vector3.One - (inkAmount * absorption);
            }

            color = ref Unsafe.Add(ref color, 1);
            grayColor = ref Unsafe.Add(ref grayColor, 1);
            tint = ref Unsafe.Add(ref tint, tintStride);
        }
    }

    private float GetGrayLuminance(float gray, SnapScratchBuffer scratch) => Convert(_grayToProfileConnection, [gray], scratch).Y;

    /// <summary>
    /// Returns the CIE XYZ of <paramref name="colorant"/>'s alternate color at tint 1, relative to the alternate's paper:
    /// through the Separation space showing it alone when it has one, the DeviceN space naming it otherwise.
    /// </summary>
    private static Vector3 GetSolid(PdfNamedColorant colorant, in SnapColorConverterKey key, PdfSnapCache cache, SnapScratchBuffer scratch)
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
        else
        {
            colorSpace = colorant.ColorSpace;
            alternateSpace = colorant.AlternateSpace;
            component = colorant.Component;
        }

        SnapColorConverter toProfileConnection = GetToProfileConnection(colorSpace, key.SourceDeviceColorMapping, key, cache, scratch);
        SnapColorConverter alternateToProfileConnection = GetToProfileConnection(alternateSpace, key.SourceDeviceColorMapping, key, cache, scratch);
        var tints = new float[toProfileConnection.SourceComponentCount];
        tints[component] = 1;

        return Convert(toProfileConnection, tints, scratch) / GetProfileConnectionPaper(alternateToProfileConnection, alternateSpace, scratch);
    }

    /// <summary>
    /// Returns the converter of <paramref name="colorSpace"/> into CIE XYZ, its device colors interpreted in the color
    /// spaces <paramref name="mapping"/> gives them, with the conversion settings of <paramref name="key"/>.
    /// </summary>
    private static SnapColorConverter GetToProfileConnection(
        PdfColorSpaceConverter colorSpace,
        PdfDeviceColorMapping mapping,
        in SnapColorConverterKey key,
        PdfSnapCache cache,
        SnapScratchBuffer scratch)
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

        return cache.GetColorConverter(toProfileConnectionKey, scratch);
    }

    private static Vector3 Convert(SnapColorConverter toProfileConnection, in ReadOnlySpan<float> components, SnapScratchBuffer scratch)
    {
        Span<Vector3> color = stackalloc Vector3[1];
        toProfileConnection.ConvertColor(components, MemoryMarshal.Cast<Vector3, float>(color), scratch);

        return color[0];
    }

    /// <summary>
    /// Returns the CIE XYZ of the paper of <paramref name="colorSpace"/>.
    /// </summary>
    private static Vector3 GetProfileConnectionPaper(SnapColorConverter toProfileConnection, PdfColorSpaceConverter colorSpace, SnapScratchBuffer scratch)
    {
        Span<Vector4> paper = stackalloc Vector4[1];
        paper[0] = GetPaper(colorSpace);

        return Convert(toProfileConnection, MemoryMarshal.Cast<Vector4, float>(paper), scratch);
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

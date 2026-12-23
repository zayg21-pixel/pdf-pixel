using System;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using PdfPixel.Color.Transform;
using PdfPixel.Color.Icc;
using PdfPixel.Objects;

namespace PdfPixel.Color.ColorSpace;

/// <summary>
/// The Lab color space: a lightness component and two chromatic components, a* and b*, in the
/// CIE 1976 L*a*b* space.
/// </summary>
public sealed class PdfLabColorSpaceConverter : PdfColorSpaceConverter
{
    private static readonly Vector4 _labOffset = new(0, 128, 128, 0);
    private static readonly Vector4 _labScale = new(1f / 100, 1f / 255, 1f / 255, 1);

    private readonly FunctionColorTransform _normalizeTransform;
    private readonly FunctionColorTransform _denormalizeTransform;
    private readonly ChainedColorTransform _toXyzTransform;
    private readonly ChainedColorTransform _absoluteToXyzTransform;
    private readonly ChainedColorTransform _fromXyzTransform;
    private readonly ChainedColorTransform _absoluteFromXyzTransform;

    /// <summary>
    /// Initializes a Lab color space.
    /// </summary>
    /// <param name="whitePoint">The diffuse white point in CIE XYZ, or <see langword="null"/> for D65.</param>
    /// <param name="blackPoint">The diffuse black point in CIE XYZ, or <see langword="null"/> for [0 0 0].</param>
    /// <param name="range">The ranges of a* and b* as [amin amax bmin bmax], or <see langword="null"/> for [-100 100 -100 100].</param>
    public PdfLabColorSpaceConverter(float[]? whitePoint, float[]? blackPoint, float[]? range)
    {
        if (whitePoint?.Length >= 3)
        {
            WhitePoint = whitePoint.AsSpan(0, 3).ToArray();
        }
        else
        {
            Vector4 d65 = IccTransforms.D65WhitePoint;
            WhitePoint = new float[] { d65.X, d65.Y, d65.Z };
        }

        if (blackPoint?.Length >= 3)
        {
            BlackPoint = blackPoint.AsSpan(0, 3).ToArray();
        }
        else
        {
            BlackPoint = new float[] { 0f, 0f, 0f };
        }

        if (range?.Length >= 4)
        {
            Range = [new PdfRange(range[0], range[1]), new PdfRange(range[2], range[3])];
        }
        else
        {
            Range = [new PdfRange(-100f, 100f), new PdfRange(-100f, 100f)];
        }

        ComponentRanges = new PdfRange[] { new(0f, 100f), Range[0], Range[1] };

        Vector4 whitePointVector = new(WhitePoint[0], WhitePoint[1], WhitePoint[2], 1f);
        Vector4 labMinVector = new(0f, Range[0].Min, Range[1].Min, 0f);
        Vector4 labMaxVector = new(100f, Range[0].Max, Range[1].Max, 1f);

        FunctionColorTransform normalizeTransform = new(
#if !NETSTANDARD2_0
            [MethodImpl(MethodImplOptions.AggressiveOptimization)]
#endif
            (colors) =>
        {
            ref Vector4 color = ref MemoryMarshal.GetReference(colors);

            for (int index = 0; index < colors.Length; index++)
            {
                color = (ColorVectorUtilities.Clamp(color, labMinVector, labMaxVector) + _labOffset) * _labScale;
                color = ref Unsafe.Add(ref color, 1);
            }
        });
        _normalizeTransform = normalizeTransform;

        // WhitePoint is the ICC media white: media-relative colorimetry scales XYZ by D50 / WhitePoint,
        // which equals reading the values as D50 Lab; absolute colorimetry keeps the unscaled XYZ.
        // BlackPoint is not applied: L* 0 stays black under every rendering intent.
        ChainedColorTransform absoluteLabToXyzTransform = IccTransforms.BuildLabToXyzTransform(whitePointVector);
        _toXyzTransform = new ChainedColorTransform(normalizeTransform, IccTransforms.LabD50ToXyzTransform);
        _absoluteToXyzTransform = new ChainedColorTransform(normalizeTransform, absoluteLabToXyzTransform);

        FunctionColorTransform denormalizeTransform = new(
#if !NETSTANDARD2_0
            [MethodImpl(MethodImplOptions.AggressiveOptimization)]
#endif
            (colors) =>
        {
            ref Vector4 color = ref MemoryMarshal.GetReference(colors);

            for (int index = 0; index < colors.Length; index++)
            {
                color = ColorVectorUtilities.Clamp((color / _labScale) - _labOffset, labMinVector, labMaxVector);
                color = ref Unsafe.Add(ref color, 1);
            }
        });
        _denormalizeTransform = denormalizeTransform;

        ChainedColorTransform absoluteXyzToLabTransform = IccTransforms.BuildXyzToLabTransform(whitePointVector);
        _fromXyzTransform = new ChainedColorTransform(IccTransforms.XyzD50ToLabTransform, denormalizeTransform);
        _absoluteFromXyzTransform = new ChainedColorTransform(absoluteXyzToLabTransform, denormalizeTransform);
    }

    /// <summary>
    /// Gets the diffuse white point in CIE XYZ (/WhitePoint), or D65 when absent.
    /// </summary>
    public float[] WhitePoint { get; }

    /// <summary>
    /// Gets the diffuse black point in CIE XYZ (/BlackPoint), or [0 0 0] when absent.
    /// </summary>
    public float[] BlackPoint { get; }

    /// <summary>
    /// Gets the valid ranges of a* and b* (/Range), or [-100 100] for each when absent.
    /// </summary>
    public PdfRange[] Range { get; }

    /// <inheritdoc />
    public override int Components => 3;

    /// <inheritdoc />
    public override bool IsDevice => false;

    /// <inheritdoc />
    public override IColorTransform NormalizeTransform => _normalizeTransform;

    /// <inheritdoc />
    public override IColorTransform DenormalizeTransform => _denormalizeTransform;

    /// <inheritdoc />
    public override PdfRange[]? ComponentRanges { get; }

    /// <inheritdoc />
    public override ChainedColorTransform GetProfileConnectionTransform(PdfDeviceColorMapping mapping, PdfRenderingIntent renderingIntent, bool useBlackPointCompensation)
    {
        if (renderingIntent == PdfRenderingIntent.AbsoluteColorimetric)
        {
            return _absoluteToXyzTransform;
        }

        return _toXyzTransform;
    }

    /// <inheritdoc />
    public override ChainedColorTransform GetFromProfileConnectionTransform(PdfDeviceColorMapping mapping, PdfRenderingIntent renderingIntent, bool useBlackPointCompensation)
    {
        if (renderingIntent == PdfRenderingIntent.AbsoluteColorimetric)
        {
            return _absoluteFromXyzTransform;
        }

        return _fromXyzTransform;
    }
}

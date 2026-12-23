using System;
using System.Numerics;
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
    /// <summary>
    /// The component ranges of an ICC profile whose color space is Lab (ISO 32000-2, Table 68).
    /// </summary>
    internal static readonly PdfRange[] ProfileRanges = [new PdfRange(0f, 100f), new PdfRange(-128f, 127f), new PdfRange(-128f, 127f)];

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
        IColorTransform encodeTransform = PdfLabEncoding.CreateEncodeTransform(ComponentRanges);
        IColorTransform decodeTransform = PdfLabEncoding.CreateDecodeTransform(ComponentRanges);

        // WhitePoint is the ICC media white: media-relative colorimetry scales XYZ by D50 / WhitePoint,
        // which equals reading the values as D50 Lab; absolute colorimetry keeps the unscaled XYZ.
        // BlackPoint is not applied: L* 0 stays black under every rendering intent.
        ChainedColorTransform absoluteLabToXyzTransform = IccTransforms.BuildLabToXyzTransform(whitePointVector);
        _toXyzTransform = new ChainedColorTransform(encodeTransform, IccTransforms.LabD50ToXyzTransform);
        _absoluteToXyzTransform = new ChainedColorTransform(encodeTransform, absoluteLabToXyzTransform);

        ChainedColorTransform absoluteXyzToLabTransform = IccTransforms.BuildXyzToLabTransform(whitePointVector);
        _fromXyzTransform = new ChainedColorTransform(IccTransforms.XyzD50ToLabTransform, decodeTransform);
        _absoluteFromXyzTransform = new ChainedColorTransform(absoluteXyzToLabTransform, decodeTransform);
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

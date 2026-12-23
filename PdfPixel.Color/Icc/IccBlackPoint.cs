using PdfPixel.Color.Transform;
using System;
using System.Numerics;

namespace PdfPixel.Color.Icc;

/// <summary>
/// Provides black point measurements and black point compensation.
/// </summary>
public static class IccBlackPoint
{
    private const float BlackPointMaxLightness = 0.5f;
    private const float NegativeProfileMinLightness = 0.95f;

    /// <summary>
    /// Gets the black point of the perceptual reference medium in CIE XYZ (D50).
    /// </summary>
    public static Vector4 PerceptualBlack { get; } = new(0.00336f, 0.0034731f, 0.00287f, 1f);

    /// <summary>
    /// Measures the black point as the color of the darkest colorant in CIE XYZ (D50).
    /// </summary>
    /// <param name="header">The ICC profile header.</param>
    /// <param name="deviceToPcs">The device to profile connection space transform.</param>
    /// <param name="pcsToXyz">The profile connection space to CIE XYZ transform, or null when no conversion is needed.</param>
    /// <returns>The black point, or null when the color space has no darkest colorant.</returns>
    public static Vector4? GetDarkestColorantBlackPoint(IccProfileHeader header, IColorTransform deviceToPcs, IColorTransform? pcsToXyz)
    {
        if (header == null)
        {
            throw new ArgumentNullException(nameof(header));
        }

        if (deviceToPcs == null)
        {
            throw new ArgumentNullException(nameof(deviceToPcs));
        }

        Vector4 darkestColorant;
        switch (header.ColorSpace)
        {
            case IccColorSpace.Gray:
            case IccColorSpace.Rgb:
                {
                    darkestColorant = Vector4.UnitW;
                    break;
                }
            case IccColorSpace.Lab:
                {
                    darkestColorant = new Vector4(0f, IccTransforms.NeutralLabEncoded, IccTransforms.NeutralLabEncoded, 1f);
                    break;
                }
            case IccColorSpace.Cmyk:
            case IccColorSpace.Cmy:
                {
                    darkestColorant = Vector4.One;
                    break;
                }
            default:
                {
                    return null;
                }
        }

        Vector4 lab = DeviceToLab(header, deviceToPcs, pcsToXyz, darkestColorant);

        // Non-compliant negative profiles report white as the darkest colorant.
        if (lab.X > NegativeProfileMinLightness || lab.X < 0f)
        {
            lab.X = 0f;
        }
        else if (lab.X > BlackPointMaxLightness)
        {
            lab.X = BlackPointMaxLightness;
        }

        return IccTransforms.LabD50ToXyzTransform.Transform(lab);
    }

    /// <summary>
    /// Measures the black point by round-tripping the PCS black through the perceptual output table in CIE XYZ (D50).
    /// </summary>
    /// <param name="header">The ICC profile header.</param>
    /// <param name="perceptualOutput">The perceptual profile connection space to device transform.</param>
    /// <param name="deviceToPcs">The device to profile connection space transform.</param>
    /// <param name="pcsToXyz">The profile connection space to CIE XYZ transform, or null when no conversion is needed.</param>
    /// <returns>The black point.</returns>
    public static Vector4 GetPerceptualBlackPoint(IccProfileHeader header, IColorTransform perceptualOutput, IColorTransform deviceToPcs, IColorTransform? pcsToXyz)
    {
        if (header == null)
        {
            throw new ArgumentNullException(nameof(header));
        }

        if (perceptualOutput == null)
        {
            throw new ArgumentNullException(nameof(perceptualOutput));
        }

        if (deviceToPcs == null)
        {
            throw new ArgumentNullException(nameof(deviceToPcs));
        }

        Vector4 pcsBlack = Vector4.UnitW;
        if (header.Pcs == IccColorSpace.Lab)
        {
            pcsBlack = new Vector4(0f, IccTransforms.NeutralLabEncoded, IccTransforms.NeutralLabEncoded, 1f);
        }

        Vector4 device = perceptualOutput.Transform(pcsBlack);
        Vector4 lab = DeviceToLab(header, deviceToPcs, pcsToXyz, device);

        return ToNeutralBlackPoint(lab);
    }

    /// <summary>
    /// Measures the black point as the neutral color at the lightness of a known black point in CIE XYZ (D50).
    /// </summary>
    /// <param name="blackPoint">The known black point in CIE XYZ (D50).</param>
    /// <returns>The black point.</returns>
    public static Vector4 GetNeutralBlackPoint(Vector4 blackPoint)
    {
        blackPoint.W = 1f;

        return ToNeutralBlackPoint(IccTransforms.XyzD50ToLabTransform.Transform(blackPoint));
    }

    /// <summary>
    /// Builds a black point compensation transform that maps the specified black point to zero in CIE XYZ (D50), or,
    /// inverse, zero back to the black point.
    /// </summary>
    /// <param name="blackPoint">The black point in CIE XYZ (D50).</param>
    /// <param name="inverse">Whether the transform maps zero to the black point instead of the black point to zero.</param>
    /// <returns>A <see cref="MatrixColorTransform"/> that applies black point compensation, or null when the black point is already zero.</returns>
    public static MatrixColorTransform? BuildBlackPointCompensationTransform(Vector4 blackPoint, bool inverse)
    {
        Vector3 black = new(blackPoint.X, blackPoint.Y, blackPoint.Z);
        if (black == Vector3.Zero)
        {
            return null;
        }

        Vector4 whitePoint = IccTransforms.D50WhitePoint;
        Vector3 white = new(whitePoint.X, whitePoint.Y, whitePoint.Z);
        Vector3 scale;
        Vector3 offset;

        if (inverse)
        {
            scale = (white - black) / white;
            offset = black;
        }
        else
        {
            scale = white / (white - black);
            offset = -black * scale;
        }

        return new MatrixColorTransform(Matrix4x4.CreateScale(scale) * Matrix4x4.CreateTranslation(offset));
    }

    /// <summary>
    /// Determines whether the profile color space is an ink color space.
    /// </summary>
    /// <param name="header">The ICC profile header.</param>
    /// <returns><c>true</c> if the color space is CMY, CMYK or multichannel; otherwise, <c>false</c>.</returns>
    public static bool IsInkColorSpace(IccProfileHeader header)
    {
        if (header == null)
        {
            throw new ArgumentNullException(nameof(header));
        }

        IccColorSpace colorSpace = header.ColorSpace;
        if (colorSpace == IccColorSpace.Cmyk || colorSpace == IccColorSpace.Cmy)
        {
            return true;
        }

        string? colorSpaceName = header.ColorSpaceName;
        if (colorSpaceName == null)
        {
            return false;
        }

        return colorSpaceName.StartsWith("MCH", StringComparison.Ordinal)
            || colorSpaceName.EndsWith("CLR", StringComparison.Ordinal);
    }

    private static Vector4 ToNeutralBlackPoint(Vector4 lab)
    {
        Vector4 neutralLab = new(Math.Min(lab.X, BlackPointMaxLightness), IccTransforms.NeutralLabEncoded, IccTransforms.NeutralLabEncoded, 1f);

        return IccTransforms.LabD50ToXyzTransform.Transform(neutralLab);
    }

    private static Vector4 DeviceToLab(IccProfileHeader header, IColorTransform deviceToPcs, IColorTransform? pcsToXyz, Vector4 color)
    {
        Vector4 pcs = deviceToPcs.Transform(color);

        if (header.Pcs == IccColorSpace.Lab)
        {
            return pcs;
        }

        if (pcsToXyz != null)
        {
            pcs = pcsToXyz.Transform(pcs);
        }

        return IccTransforms.XyzD50ToLabTransform.Transform(pcs);
    }
}

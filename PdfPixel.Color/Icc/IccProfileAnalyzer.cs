using System;

namespace PdfPixel.Color.Icc;

/// <summary>
/// Provides analysis capabilities for ICC profiles to detect standard color spaces
/// like sRGB and grayscale profiles based on their TRC curves and color matrices.
/// </summary>
public static partial class IccProfileAnalyzer
{
    // Standard sRGB primaries in XYZ (D50 adapted)
    private static readonly IccXyz StandardSrgbRedPrimary = new(0.4361f, 0.2225f, 0.0139f);
    private static readonly IccXyz StandardSrgbGreenPrimary = new(0.3851f, 0.7169f, 0.0971f);
    private static readonly IccXyz StandardSrgbBluePrimary = new(0.1431f, 0.0606f, 0.7141f);

    // XYZ component tolerance for matrix comparison
    private const float XyzTolerance = 0.0005f;

    /// <summary>
    /// Determines whether the specified ICC profile represents a standard sRGB color space.
    /// This checks for standard sRGB primaries and curves without LUT-based transforms.
    /// </summary>
    /// <param name="profile">The ICC profile to analyze.</param>
    /// <returns>true if the profile represents standard sRGB; otherwise, false.</returns>
    public static bool IsStandardSrgb(IccProfile profile)
    {
        if (profile == null)
        {
            return false;
        }

        // Must be RGB (3 channels)
        if (profile.ChannelsCount != 3)
        {
            return false;
        }

        // Must not be LUT-based (check for A2B LUTs)
        if (HasA2BLuts(profile))
        {
            return false;
        }

        // Must have matrix/TRC structure
        if (!profile.RedMatrix.HasValue || !profile.GreenMatrix.HasValue || !profile.BlueMatrix.HasValue)
        {
            return false;
        }

        if (profile.RedTrc == null || profile.GreenTrc == null || profile.BlueTrc == null)
        {
            return false;
        }

        // Check RGB primaries match standard sRGB (within tolerance)
        if (!IsXyzClose(profile.RedMatrix.Value, StandardSrgbRedPrimary, XyzTolerance))
        {
            return false;
        }

        if (!IsXyzClose(profile.GreenMatrix.Value, StandardSrgbGreenPrimary, XyzTolerance))
        {
            return false;
        }

        if (!IsXyzClose(profile.BlueMatrix.Value, StandardSrgbBluePrimary, XyzTolerance))
        {
            return false;
        }

        // Check TRC curves are the sRGB curve using 32-point analysis
        return IsSrgbTrc(profile.RedTrc)
            && IsSrgbTrc(profile.GreenTrc)
            && IsSrgbTrc(profile.BlueTrc);
    }

    /// <summary>
    /// Determines whether the specified ICC profile represents a standard grayscale color space.
    /// This checks for the sRGB curve without LUT-based transforms.
    /// </summary>
    /// <param name="profile">The ICC profile to analyze.</param>
    /// <returns>true if the profile represents standard grayscale; otherwise, false.</returns>
    public static bool IsStandardGray(IccProfile profile)
    {
        if (profile == null)
        {
            return false;
        }

        // Must be grayscale (1 channel)
        if (profile.ChannelsCount != 1)
        {
            return false;
        }

        // Must not be LUT-based
        if (HasA2BLuts(profile))
        {
            return false;
        }

        // Must have gray TRC
        if (profile.GrayTrc == null)
        {
            return false;
        }

        // The gray TRC gives luminance only with an XYZ connection space; with Lab it gives lightness
        if (profile.Header.Pcs != IccColorSpace.Xyz)
        {
            return false;
        }

        // Check gray TRC is the sRGB curve using 32-point analysis
        return IsSrgbTrc(profile.GrayTrc);
    }

    /// <summary>
    /// Checks if the profile has any A2B LUT tables, indicating it's LUT-based rather than matrix/TRC-based.
    /// </summary>
    /// <param name="profile">The ICC profile to check.</param>
    /// <returns>true if the profile has A2B LUTs; otherwise, false.</returns>
    private static bool HasA2BLuts(IccProfile profile) => profile.A2BLut0 != null || profile.A2BLut1 != null || profile.A2BLut2 != null;

    /// <summary>
    /// Checks if two XYZ values are close within the specified tolerance.
    /// </summary>
    /// <param name="a">The first XYZ value.</param>
    /// <param name="b">The second XYZ value.</param>
    /// <param name="tolerance">The tolerance for comparison.</param>
    /// <returns>true if the values are within tolerance; otherwise, false.</returns>
    private static bool IsXyzClose(IccXyz a, IccXyz b, float tolerance)
    {
        return Math.Abs(a.X - b.X) <= tolerance
            && Math.Abs(a.Y - b.Y) <= tolerance
            && Math.Abs(a.Z - b.Z) <= tolerance;
    }
}

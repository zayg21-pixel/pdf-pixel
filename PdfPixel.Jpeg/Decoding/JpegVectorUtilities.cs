using System.Numerics;
using System.Runtime.CompilerServices;

namespace PdfPixel.Jpeg.Decoding;

/// <summary>
/// Operations on vectors of samples.
/// </summary>
internal static class JpegVectorUtilities
{
    /// <summary>
    /// Restricts each component to a range. The result for NaN depends on the platform.
    /// </summary>
    /// <param name="value">The vector to restrict.</param>
    /// <param name="minimum">The smallest value of each component.</param>
    /// <param name="maximum">The largest value of each component.</param>
    /// <returns>The restricted vector.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static Vector4 Clamp(Vector4 value, Vector4 minimum, Vector4 maximum)
    {
#if NET9_0_OR_GREATER
        return Vector4.MinNative(Vector4.MaxNative(value, minimum), maximum);
#else
        return Vector4.Min(Vector4.Max(value, minimum), maximum);
#endif
    }
}

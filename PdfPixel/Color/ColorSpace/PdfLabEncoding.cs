using PdfPixel.Color.Transform;
using PdfPixel.Objects;
using System;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace PdfPixel.Color.ColorSpace;

/// <summary>
/// Converts L*, a* and b* values to and from the ICC encoding, where each component spans [0 1].
/// </summary>
internal static class PdfLabEncoding
{
    private static readonly Vector4 LabOffset = new(0f, 128f, 128f, 0f);
    private static readonly Vector4 LabScale = new(1f / 100f, 1f / 255f, 1f / 255f, 1f);
    private static readonly Vector4 LabInverseScale = new(100f, 255f, 255f, 1f);

    /// <summary>
    /// Returns the transform from Lab values, clamped to <paramref name="componentRanges"/>, to encoded values.
    /// </summary>
    public static IColorTransform CreateEncodeTransform(PdfRange[] componentRanges)
    {
        Vector4 minimum = GetMinimum(componentRanges);
        Vector4 maximum = GetMaximum(componentRanges);

        return new FunctionColorTransform(
#if !NETSTANDARD2_0
            [MethodImpl(MethodImplOptions.AggressiveOptimization)]
#endif
            (colors) =>
        {
            ref Vector4 color = ref MemoryMarshal.GetReference(colors);

            for (int index = 0; index < colors.Length; index++)
            {
                color = (ColorVectorUtilities.Clamp(color, minimum, maximum) + LabOffset) * LabScale;
                color = ref Unsafe.Add(ref color, 1);
            }
        });
    }

    /// <summary>
    /// Returns the transform from encoded values to Lab values, clamped to <paramref name="componentRanges"/>.
    /// </summary>
    public static IColorTransform CreateDecodeTransform(PdfRange[] componentRanges)
    {
        Vector4 minimum = GetMinimum(componentRanges);
        Vector4 maximum = GetMaximum(componentRanges);

        return new FunctionColorTransform(
#if !NETSTANDARD2_0
            [MethodImpl(MethodImplOptions.AggressiveOptimization)]
#endif
            (colors) =>
        {
            ref Vector4 color = ref MemoryMarshal.GetReference(colors);

            for (int index = 0; index < colors.Length; index++)
            {
                color = ColorVectorUtilities.Clamp((color * LabInverseScale) - LabOffset, minimum, maximum);
                color = ref Unsafe.Add(ref color, 1);
            }
        });
    }

    private static Vector4 GetMinimum(PdfRange[] componentRanges)
        => new(componentRanges[0].Min, componentRanges[1].Min, componentRanges[2].Min, 0f);

    private static Vector4 GetMaximum(PdfRange[] componentRanges)
        => new(componentRanges[0].Max, componentRanges[1].Max, componentRanges[2].Max, 1f);
}

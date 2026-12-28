using System.Numerics;
using System.Runtime.CompilerServices;

namespace PdfPixel.Jpx.Decoding;

/// <summary>
/// Vector access to rows of samples.
/// </summary>
internal static class JpxVectorUtilities
{
    /// <summary>
    /// Views the samples at <paramref name="index"/> from <paramref name="start"/> as one vector.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static ref Vector<int> VectorAt(ref int start, int index)
        => ref Unsafe.As<int, Vector<int>>(ref Unsafe.Add(ref start, index));
}

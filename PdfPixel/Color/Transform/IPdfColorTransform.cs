using System;
using System.Numerics;

namespace PdfPixel.Color.Transform;

/// <summary>
/// Converts the components of a row of colors.
/// </summary>
public interface IPdfColorTransform
{
    /// <summary>
    /// Gets the number of components the transform reads.
    /// </summary>
    int InputComponentCount { get; }

    /// <summary>
    /// Gets the number of components the transform produces.
    /// </summary>
    int OutputComponentCount { get; }

    /// <summary>
    /// Converts <paramref name="count"/> colors of <see cref="InputComponentCount"/> components at
    /// <paramref name="input"/> into colors of <see cref="OutputComponentCount"/> components at
    /// <paramref name="output"/>.
    /// </summary>
    /// <param name="input">The first component to convert.</param>
    /// <param name="inputStride">Number of values between the starts of two colors to convert.</param>
    /// <param name="output">The first component receiving the converted colors.</param>
    /// <param name="outputStride">Number of values between the starts of two converted colors.</param>
    /// <param name="count">Number of colors.</param>
    /// <param name="buffer">Buffer the call overwrites, at least <paramref name="count"/> long.</param>
    void Transform(ref float input, int inputStride, ref float output, int outputStride, int count, Span<Vector4> buffer);
}

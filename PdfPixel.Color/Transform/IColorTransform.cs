using System;
using System.Numerics;

namespace PdfPixel.Color.Transform;

/// <summary>
/// Defines a universal interface for color transformation operations.
/// Implementations can transform any color vectors, including grayscale, RGB, CMYK, and RGBA.
/// </summary>
public interface IColorTransform
{
    /// <summary>
    /// Returns true if the transformation is an identity operation (i.e., input colors remain unchanged).
    /// </summary>
    bool IsIdentity { get; }

    /// <summary>
    /// Transforms the specified colors, in place, to another color space or representation.
    /// </summary>
    /// <param name="colors">The colors to replace by the transformed ones. The interpretation of components depends on the color space (e.g., Gray, RGB, CMYK, RGBA).</param>
    void Transform(Span<Vector4> colors);
}

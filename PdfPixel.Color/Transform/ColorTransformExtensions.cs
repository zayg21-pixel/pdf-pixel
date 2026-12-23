using System;
using System.Numerics;

namespace PdfPixel.Color.Transform;

/// <summary>
/// Extensions of <see cref="IColorTransform"/>.
/// </summary>
public static class ColorTransformExtensions
{
    /// <summary>
    /// Returns a single color transformed to another color space or representation.
    /// </summary>
    /// <param name="transform">The transform to apply.</param>
    /// <param name="color">The color to transform.</param>
    /// <returns>The transformed color.</returns>
    public static Vector4 Transform(this IColorTransform transform, Vector4 color)
    {
        if (transform == null)
        {
            throw new ArgumentNullException(nameof(transform));
        }

        Span<Vector4> colors = stackalloc Vector4[1];
        colors[0] = color;
        transform.Transform(colors);

        return colors[0];
    }
}

using System;
using System.Numerics;

namespace PdfPixel.Color.Transform;

/// <summary>
/// Implements <see cref="IColorTransform"/> using a user-supplied pixel processing function.
/// </summary>
public sealed class FunctionColorTransform : IColorTransform
{
    private readonly PixelProcessorFunction _function;

    /// <summary>
    /// Initializes a new instance of the <see cref="FunctionColorTransform"/> class with the specified pixel processor function.
    /// </summary>
    /// <param name="function">A delegate that transforms color vectors in place.</param>
    public FunctionColorTransform(PixelProcessorFunction function) => _function = function;

    /// <inheritdoc/>
    public bool IsIdentity => false;

    /// <inheritdoc/>
    public void Transform(Span<Vector4> colors) => _function(colors);
}

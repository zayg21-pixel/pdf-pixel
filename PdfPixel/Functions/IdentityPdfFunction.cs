using PdfPixel.Objects;
using System;

namespace PdfPixel.Functions;

/// <summary>
/// The Identity function a transfer function may name: one input in [0 1], returned as its one output.
/// </summary>
public sealed class IdentityPdfFunction : PdfFunction
{
    private readonly float[] _buffer = new float[1];

    /// <summary>
    /// Initializes the function on the domain [0 1].
    /// </summary>
    public IdentityPdfFunction()
        : base([new PdfRange(0, 1)], range: null)
    {
    }

    /// <inheritdoc />
    public override ReadOnlySpan<float> Evaluate(float value)
    {
        _buffer[0] = Domain[0].Clamp(value);

        return _buffer;
    }

    /// <inheritdoc />
    public override ReadOnlySpan<float> Evaluate(ReadOnlySpan<float> values) => Evaluate(values[0]);
}

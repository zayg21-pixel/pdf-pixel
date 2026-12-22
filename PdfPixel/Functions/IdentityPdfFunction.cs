using PdfPixel.Objects;

namespace PdfPixel.Functions;

/// <summary>
/// The Identity function a transfer function may name: one input in [0 1], returned as its one output.
/// </summary>
public sealed class IdentityPdfFunction : PdfFunction
{
    /// <summary>
    /// Initializes the function on the domain [0 1].
    /// </summary>
    public IdentityPdfFunction()
        : base(inputCount: 1, outputCount: 1, [new PdfRange(0, 1)], range: null)
    {
    }

    /// <inheritdoc />
    public override void Evaluate(ref float input, ref float output) => output = Domain[0].Clamp(input);
}

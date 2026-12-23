namespace PdfPixel.Color.Icc;

/// <summary>
/// A tone reproduction curve (TRC) of an ICC profile channel.
/// </summary>
public interface IIccTrc
{
    /// <summary>
    /// Evaluates the curve at the specified normalized input (0..1).
    /// </summary>
    /// <param name="x">Normalized input value (0..1).</param>
    /// <returns>Normalized output value (0..1).</returns>
    float Evaluate(float x);

    /// <summary>
    /// Returns the inverse curve: of the same type when its formula has an inverse, else sampled.
    /// </summary>
    /// <returns>The curve mapping each output of this curve to its input.</returns>
    IIccTrc Invert();
}

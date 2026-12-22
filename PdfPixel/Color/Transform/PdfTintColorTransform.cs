using PdfPixel.Functions;
using System;
using System.Runtime.InteropServices;

namespace PdfPixel.Color.Transform;

/// <summary>
/// Maps tints through a tint transform function and converts the result by the transform of the
/// alternate color space.
/// </summary>
public sealed class PdfTintColorTransform : IPdfColorTransform
{
    private readonly PdfFunction _tintTransform;
    private readonly IPdfColorTransform _alternateTransform;
    private readonly float[] _alternateColor;

    /// <summary>
    /// Initializes a transform mapping the tints <paramref name="tintTransform"/> takes.
    /// </summary>
    /// <param name="tintTransform">Function mapping the tints to the alternate color space.</param>
    /// <param name="alternateTransform">Transform of the alternate color space, taking the outputs of the function.</param>
    public PdfTintColorTransform(PdfFunction tintTransform, IPdfColorTransform alternateTransform)
    {
        _tintTransform = tintTransform ?? throw new ArgumentNullException(nameof(tintTransform));
        _alternateTransform = alternateTransform ?? throw new ArgumentNullException(nameof(alternateTransform));
        _alternateColor = new float[tintTransform.OutputCount];
    }

    /// <inheritdoc />
    public int InputComponentCount => _tintTransform.InputCount;

    /// <inheritdoc />
    public int OutputComponentCount => _alternateTransform.OutputComponentCount;

    /// <inheritdoc />
    public void Transform(ref float input, ref float output)
    {
        ref float alternateColor = ref MemoryMarshal.GetReference(_alternateColor.AsSpan());

        _tintTransform.Evaluate(ref input, ref alternateColor);
        _alternateTransform.Transform(ref alternateColor, ref output);
    }
}

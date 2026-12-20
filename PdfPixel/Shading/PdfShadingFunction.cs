using PdfPixel.Color.ColorSpace;
using PdfPixel.Functions;
using System;

namespace PdfPixel.Shading;

/// <summary>
/// The color function of a shading (ISO 32000-2, Table 78 to 82): its function, or one function per color component,
/// and, for an Indexed color space, the palette the function value selects from.
/// </summary>
public sealed class PdfShadingFunction
{
    private const int MaximumInputCount = 2;

    private readonly PdfFunction[] _functions;
    private readonly PdfPalette? _palette;

    internal PdfShadingFunction(PdfFunction[] functions, PdfPalette? palette, int componentCount)
    {
        _functions = functions ?? throw new ArgumentNullException(nameof(functions));
        _palette = palette;
        ComponentCount = componentCount;
    }

    /// <summary>
    /// Gets the number of color components each evaluation writes, in the color space of the shading's colors.
    /// </summary>
    public int ComponentCount { get; }

    /// <summary>
    /// Writes the color for the input <paramref name="value"/> of a function of one input (shading types 2 to 7).
    /// </summary>
    /// <param name="value">The function input.</param>
    /// <param name="components">Receives <see cref="ComponentCount"/> color components.</param>
    public void Evaluate(float value, in Span<float> components)
    {
        Span<float> inputs = stackalloc float[1];
        inputs[0] = value;

        Evaluate(inputs, components);
    }

    /// <summary>
    /// Writes the color for the inputs <paramref name="x"/> and <paramref name="y"/> of a function of two inputs
    /// (shading type 1).
    /// </summary>
    /// <param name="x">The first function input.</param>
    /// <param name="y">The second function input.</param>
    /// <param name="components">Receives <see cref="ComponentCount"/> color components.</param>
    public void Evaluate(float x, float y, in Span<float> components)
    {
        Span<float> inputs = stackalloc float[MaximumInputCount];
        inputs[0] = x;
        inputs[1] = y;

        Evaluate(inputs, components);
    }

    private void Evaluate(in ReadOnlySpan<float> inputs, in Span<float> components)
    {
        components.Slice(0, ComponentCount).Clear();

        if (_palette != null)
        {
            ReadOnlySpan<float> index = _functions[0].Evaluate(inputs);
            ReadOnlySpan<float> paletteColor = _palette.GetColor((index.Length > 0) ? index[0] : 0f).Components.Span;
            Copy(paletteColor, components, 0);
        }
        else
        {
            int written = 0;

            foreach (PdfFunction function in _functions)
            {
                written += Copy(function.Evaluate(inputs), components, written);
            }
        }
    }

    private int Copy(in ReadOnlySpan<float> source, in Span<float> components, int offset)
    {
        int count = Math.Max(0, Math.Min(source.Length, ComponentCount - offset));
        source.Slice(0, count).CopyTo(components.Slice(offset, count));

        return count;
    }
}

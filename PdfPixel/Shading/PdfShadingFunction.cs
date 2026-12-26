using PdfPixel.Functions;
using System;
using System.Runtime.CompilerServices;

namespace PdfPixel.Shading;

/// <summary>
/// The color function of a shading (ISO 32000-2, Table 78 to 82): its function, or one function per color component.
/// </summary>
public sealed class PdfShadingFunction
{
    private readonly PdfFunction[] _functions;

    /// <summary>
    /// Initializes the color function made of <paramref name="functions"/>.
    /// </summary>
    /// <param name="functions">
    /// The functions giving the color components, in their order, each taking two inputs for a function-based shading
    /// (type 1) and one for the others (types 2 to 7).
    /// </param>
    public PdfShadingFunction(PdfFunction[] functions)
    {
        _functions = functions ?? throw new ArgumentNullException(nameof(functions));

        foreach (PdfFunction function in functions)
        {
            ComponentCount += function.OutputCount;
        }
    }

    /// <summary>
    /// Gets the number of color components each evaluation writes, in the shading's color space.
    /// </summary>
    public int ComponentCount { get; }

    /// <summary>
    /// Writes the color for an input: two consecutive values for a function-based shading (type 1), one for the
    /// others (types 2 to 7). The input and the components must not overlap.
    /// </summary>
    /// <param name="input">First of the input values.</param>
    /// <param name="components">First of <see cref="ComponentCount"/> values receiving the color components.</param>
    public void Evaluate(ref float input, ref float components)
    {
        ref float output = ref components;

        foreach (PdfFunction function in _functions)
        {
            function.Evaluate(ref input, ref output);
            output = ref Unsafe.Add(ref output, function.OutputCount);
        }
    }
}

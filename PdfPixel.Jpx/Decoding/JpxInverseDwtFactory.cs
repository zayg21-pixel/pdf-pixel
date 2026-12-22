using System;

namespace PdfPixel.Jpx.Decoding;

/// <summary>
/// Factory for creating the appropriate inverse DWT implementation
/// based on the coding style parameters.
/// </summary>
internal static class JpxInverseDwtFactory
{
    /// <summary>
    /// Creates the appropriate inverse DWT instance for a component.
    /// </summary>
    /// <param name="header">JPX header with coding and quantization parameters.</param>
    /// <param name="componentIndex">Component index for bit depth lookup.</param>
    /// <returns>An <see cref="IJpxInverseDwt"/> instance configured for the transform type.</returns>
    public static IJpxInverseDwt Create(JpxHeader header, int componentIndex)
    {
        if (header == null)
        {
            throw new ArgumentNullException(nameof(header));
        }

        JpxQuantization? quantization = header.ComponentQuantizations[componentIndex];

        if (quantization == null)
        {
            throw new InvalidOperationException("Quantization is not defined.");
        }

        if (header.GetComponentCodingStyle(componentIndex).Transform == JpxWaveletTransform.Reversible53)
        {
            return new JpxInverseDwt53(quantization);
        }

        int bitDepth = header.Components[componentIndex].PrecisionBits;
        return new JpxInverseDwt97(quantization, bitDepth);
    }
}

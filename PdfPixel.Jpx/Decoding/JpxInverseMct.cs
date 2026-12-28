using System;
using System.Runtime.CompilerServices;

namespace PdfPixel.Jpx.Decoding;

/// <summary>
/// Applies inverse multi-component transform (MCT) to reconstructed tile components.
/// Supports both RCT (reversible, for 5-3 wavelet) and ICT (irreversible, for 9-7 wavelet)
/// per ITU-T T.800 Annex G.
/// </summary>
internal sealed class JpxInverseMct
{
    private readonly bool _isReversible;
    private readonly JpxMultiComponentTransform _transform;

    /// <summary>
    /// Creates an inverse MCT processor for the codestream of the specified header.
    /// </summary>
    /// <param name="header">Parsed JPX header.</param>
    public JpxInverseMct(JpxHeader header)
    {
        if (header == null)
        {
            throw new ArgumentNullException(nameof(header));
        }

        if (header.CodingStyle == null)
        {
            throw new ArgumentException("Header must contain coding style information.", nameof(header));
        }

        _transform = header.CodingStyle.MultiComponentTransform;

        // ITU-T T.800 G.2 and G.3: components 0-2 share one wavelet, which selects RCT or ICT.
        _isReversible = header.GetComponentCodingStyle(0).Transform == JpxWaveletTransform.Reversible53;
    }

    /// <summary>
    /// Gets whether MCT is enabled for this coding style.
    /// </summary>
    public bool IsEnabled => _transform != JpxMultiComponentTransform.None;

    /// <summary>
    /// Applies the inverse MCT to tile component data in-place.
    /// Requires at least 3 components; additional components are left unchanged.
    /// </summary>
    /// <param name="tile">Tile with reconstructed component data to transform.</param>
    public void Apply(JpxTile tile)
    {
        if (tile == null)
        {
            throw new ArgumentNullException(nameof(tile));
        }

        if (!IsEnabled || tile.ComponentCount < 3)
        {
            return;
        }

        if (!tile.IsComponentDecoded(0) || !tile.IsComponentDecoded(1) || !tile.IsComponentDecoded(2))
        {
            return;
        }

        // Components of differing sizes break ITU-T T.800 G.2 and are left untransformed.
        JpxRectangle bounds0 = tile.GetComponentBounds(0);
        JpxRectangle bounds1 = tile.GetComponentBounds(1);
        JpxRectangle bounds2 = tile.GetComponentBounds(2);

        if (bounds1.Width != bounds0.Width
            || bounds1.Height != bounds0.Height
            || bounds2.Width != bounds0.Width
            || bounds2.Height != bounds0.Height)
        {
            return;
        }

        Span<int> comp0 = tile.GetComponentData(0);
        Span<int> comp1 = tile.GetComponentData(1);
        Span<int> comp2 = tile.GetComponentData(2);
        int pixelCount = comp0.Length;

        if (_isReversible)
        {
            ApplyInverseRct(comp0, comp1, comp2, pixelCount);
        }
        else
        {
            ApplyInverseIct(comp0, comp1, comp2, pixelCount);
        }
    }

    /// <summary>
    /// Inverse RCT (ITU-T T.800 Annex G.2).
    /// G = Y - floor((Cb + Cr) / 4), R = Cr + G, B = Cb + G.
    /// </summary>
#if NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
#else
    [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
#endif
    private static void ApplyInverseRct(in Span<int> comp0, in Span<int> comp1, in Span<int> comp2, int pixelCount)
    {
        for (int i = 0; i < pixelCount; i++)
        {
            int y = comp0[i];
            int cb = comp1[i];
            int cr = comp2[i];
            int g = y - ((cb + cr) >> 2);
            comp0[i] = cr + g;
            comp1[i] = g;
            comp2[i] = cb + g;
        }
    }

    /// <summary>
    /// Inverse ICT (ITU-T T.800 Annex G.1) using 13-bit fixed-point integer arithmetic.
    /// R = Y + 1.402 * Cr, G = Y - 0.34413 * Cb - 0.71414 * Cr, B = Y + 1.772 * Cb.
    /// </summary>
#if NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
#else
    [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
#endif
    private static void ApplyInverseIct(in Span<int> comp0, in Span<int> comp1, in Span<int> comp2, int pixelCount)
    {
        // 13-bit fixed-point coefficients
        const int fractionBits = 13;
        const int half = 1 << (fractionBits - 1);
        const int crToRed = 11485;     // round(1.402 * 8192)
        const int cbToGreen = -2819;   // round(-0.34413 * 8192)
        const int crToGreen = -5850;   // round(-0.71414 * 8192)
        const int cbToBlue = 14516;    // round(1.772 * 8192)

        for (int i = 0; i < pixelCount; i++)
        {
            int y = comp0[i];
            int cb = comp1[i];
            int cr = comp2[i];
            comp0[i] = y + (((crToRed * cr) + half) >> fractionBits);
            comp1[i] = y + (((cbToGreen * cb) + (crToGreen * cr) + half) >> fractionBits);
            comp2[i] = y + (((cbToBlue * cb) + half) >> fractionBits);
        }
    }
}

using System.Runtime.CompilerServices;

namespace PdfPixel.Jpx.Decoding;

#pragma warning disable RCS1019 // Order modifiers
internal ref partial struct JpxTier1Decoder
#pragma warning restore RCS1019 // Order modifiers
{
    /// <summary>
    /// Magnitude Refinement Pass (ITU-T T.800 D.3.2) for a single stripe.
    /// Refines samples that are already significant by adding one more bit of precision.
    /// </summary>
    /// <param name="stripeStatePtr">Reference to the state entry of the stripe's first column.</param>
    /// <param name="stripeCoeffPtr">Reference to the first coefficient of the stripe (row 0, col 0).</param>
    /// <param name="bitPosition">Current bit-plane position.</param>
    /// <param name="useRawCoding">
    /// Whether this pass bypasses the arithmetic coder, reading each refinement bit directly
    /// instead of through the context model (ITU-T T.800 D.5).
    /// </param>
#if !NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
#endif
    private void ExecuteMagnitudeRefinement(
        ref uint stripeStatePtr,
        ref int stripeCoeffPtr,
        int bitPosition,
        bool useRawCoding)
    {
        int width = _width;
        int resetmask = (-1) << (bitPosition + 1);
        int setmask = (1 << bitPosition) >> 1;
        JpxMqRegisters registers = _mqDecoder.Registers;

        for (int x = 0; x < width; x++)
        {
            ref uint statePtr = ref Unsafe.Add(ref stripeStatePtr, x);
            uint column = statePtr;

            // Only refine samples that are significant and not coded this pass
            uint samples = (column >> SignificantBit) & ~(column >> CodedBit) & SampleMask;

            if (samples == 0)
            {
                continue;
            }

            while (samples != 0)
            {
                int shift = GetFirstSample(samples);
                samples &= samples - 1;

                int bit = useRawCoding
                    ? _mqDecoder.DecodeRawBit()
                    : _mqDecoder.DecodeBit(GetMagnitudeRefinementContext(column >> shift), ref registers);

                // Update coefficient: clear old 1/2 approx, set decoded bit + new 1/2 approx.
                // The reset mask spans every bit above this plane, so it carries the sign
                // through untouched and the decoded bits never reach it.
                ref int coeffPtr = ref Unsafe.Add(ref stripeCoeffPtr, (shift / SampleShift * width) + x);
                coeffPtr = (coeffPtr & resetmask) | (bit << bitPosition) | setmask;

                column |= 1u << (shift + RefinedBit);
            }

            statePtr = column;
        }

        _mqDecoder.Registers = registers;
    }

    /// <summary>
    /// Returns the magnitude refinement context label of the first sample of <paramref name="column"/>
    /// (ITU-T T.800 Table D.4).
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static int GetMagnitudeRefinementContext(uint column)
    {
        if ((column & (1u << RefinedBit)) != 0)
        {
            return ContextMrOffset + 2;
        }

        return ((column & NeighborMask) != 0) ? ContextMrOffset + 1 : ContextMrOffset;
    }
}

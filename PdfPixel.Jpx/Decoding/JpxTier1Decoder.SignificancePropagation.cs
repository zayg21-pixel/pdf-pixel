using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace PdfPixel.Jpx.Decoding;

#pragma warning disable RCS1019 // Order modifiers
internal ref partial struct JpxTier1Decoder
#pragma warning restore RCS1019 // Order modifiers
{
    /// <summary>
    /// Significance Propagation Pass (ITU-T T.800 D.3.1) for a single stripe.
    /// Visits insignificant samples that have at least one significant neighbour.
    /// </summary>
    /// <param name="stripeStatePtr">Reference to the state entry of the stripe's first column.</param>
    /// <param name="stripeCoeffPtr">Reference to the first coefficient of the stripe (row 0, col 0).</param>
    /// <param name="stripeHeight">Number of rows in this stripe (1–4).</param>
    /// <param name="bitPosition">Current bit-plane position.</param>
    /// <param name="useRawCoding">
    /// Whether this pass bypasses the arithmetic coder, reading its significance and sign bits
    /// directly instead of through the context model (ITU-T T.800 D.5).
    /// </param>
#if !NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
#endif
    private void ExecuteSignificancePropagation(
        ref uint stripeStatePtr,
        ref int stripeCoeffPtr,
        int stripeHeight,
        int bitPosition,
        bool useRawCoding)
    {
        int stateWidth = _stateWidth;
        int width = _width;
        bool verticallyCausal = _verticallyCausal;
        uint stripeSamples = GetStripeSamples(stripeHeight);
        var magnitude = (int)((3L << bitPosition) >> 1);
        ref byte contextsRef = ref MemoryMarshal.GetReference(_significanceContexts);
        JpxMqRegisters registers = _mqDecoder.Registers;

        for (int x = 0; x < width; x++)
        {
            ref uint statePtr = ref Unsafe.Add(ref stripeStatePtr, x);
            uint column = statePtr;
            uint samples = GetSamplesToPropagate(column) & stripeSamples;

            if (samples == 0)
            {
                continue;
            }

            while (samples != 0)
            {
                int shift = GetFirstSample(samples);
                samples &= samples - 1;

                int significant = useRawCoding
                    ? _mqDecoder.DecodeRawBit()
                    : _mqDecoder.DecodeBit(Unsafe.Add(ref contextsRef, (int)((column >> shift) & NeighborMask)), ref registers);

                column |= 1u << (shift + CodedBit);

                if (significant != 0)
                {
                    // A bypassed pass carries the sign as a plain bit rather than
                    // through the sign context model.
                    int sign = useRawCoding
                        ? _mqDecoder.DecodeRawBit()
                        : DecodeSign(ref statePtr, column, shift, ref registers);

                    column = SetSignificant(ref statePtr, column, shift, sign, stateWidth, verticallyCausal);
                    Unsafe.Add(ref stripeCoeffPtr, (shift / SampleShift * width) + x) = (sign << 31) | magnitude;

                    // The sample below has a significant neighbor now
                    samples |= (1u << (shift + SampleShift)) & stripeSamples & ~(column >> SignificantBit);
                }
            }

            statePtr = column;
        }

        _mqDecoder.Registers = registers;
    }

    /// <summary>
    /// Returns the insignificant samples of a column that have a significant neighbor, as bits of <see cref="SampleMask"/>.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static uint GetSamplesToPropagate(uint column)
    {
        uint significance = column & SignificanceMask;

        // First bit of each row: whether the left or right column, or any of the three, is significant
        uint sides = significance | (significance >> 2);
        uint row = sides | (significance >> 1);

        uint neighbors = row | (sides >> SampleShift) | (row >> (2 * SampleShift));

        return neighbors & ~(column >> SignificantBit) & SampleMask;
    }
}

using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace PdfPixel.Jpx.Decoding;

#pragma warning disable RCS1019 // Order modifiers
internal ref partial struct JpxTier1Decoder
#pragma warning restore RCS1019 // Order modifiers
{
    /// <summary>
    /// Cleanup Pass (ITU-T T.800 D.3.3) for a single stripe.
    /// Codes all remaining insignificant samples not visited by the significance propagation pass
    /// and clears the coded flags for the next bit-plane.
    /// Uses run-length coding when a full column of 4 samples has no significant neighbours.
    /// </summary>
    /// <param name="stripeStatePtr">Reference to the state entry of the stripe's first column.</param>
    /// <param name="stripeCoeffPtr">Reference to the first coefficient of the stripe (row 0, col 0).</param>
    /// <param name="stripeHeight">Number of rows in this stripe (1–4).</param>
    /// <param name="bitPosition">Current bit-plane position.</param>
#if !NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
#endif
    private void ExecuteCleanup(
        ref uint stripeStatePtr,
        ref int stripeCoeffPtr,
        int stripeHeight,
        int bitPosition)
    {
        int stateWidth = _stateWidth;
        int width = _width;
        bool verticallyCausal = _verticallyCausal;
        bool isFullStripe = stripeHeight == 4;
        uint stripeSamples = GetStripeSamples(stripeHeight);
        var magnitude = (int)((3L << bitPosition) >> 1);
        ref byte contextsRef = ref MemoryMarshal.GetReference(_significanceContexts);
        JpxMqRegisters registers = _mqDecoder.Registers;

        for (int x = 0; x < width; x++)
        {
            ref uint statePtr = ref Unsafe.Add(ref stripeStatePtr, x);
            uint column = statePtr;
            uint samples = ~(column >> SignificantBit) & ~(column >> CodedBit) & stripeSamples;

            // Without significant samples and neighbors no sample was coded in this bit-plane
            if (isFullStripe && (column & SignificanceMask) == 0)
            {
                // Decode run-length bit: 0 = all insignificant, 1 = has significant sample
                int runBit = _mqDecoder.DecodeBit(ContextRunLength, ref registers);

                if (runBit == 0)
                {
                    // All 4 samples are zero — skip entire stripe column
                    continue;
                }

                // Decode which sample in the stripe is the first significant one
                int position = _mqDecoder.DecodeBit(ContextUniform, ref registers) << 1;
                position |= _mqDecoder.DecodeBit(ContextUniform, ref registers);

                int shift = position * SampleShift;
                int sign = DecodeSign(ref statePtr, column, shift, ref registers);
                column = SetSignificant(ref statePtr, column, shift, sign, stateWidth, verticallyCausal);
                Unsafe.Add(ref stripeCoeffPtr, (position * width) + x) = (sign << 31) | magnitude;

                // Only the samples below it remain
                samples &= ~0u << (shift + 1);
            }

            while (samples != 0)
            {
                int shift = GetFirstSample(samples);
                samples &= samples - 1;

                int sigContext = Unsafe.Add(ref contextsRef, (int)((column >> shift) & NeighborMask));
                int significant = _mqDecoder.DecodeBit(sigContext, ref registers);

                if (significant != 0)
                {
                    int sign = DecodeSign(ref statePtr, column, shift, ref registers);
                    column = SetSignificant(ref statePtr, column, shift, sign, stateWidth, verticallyCausal);
                    Unsafe.Add(ref stripeCoeffPtr, (shift / SampleShift * width) + x) = (sign << 31) | magnitude;
                }
            }

            statePtr = column & ~(SampleMask << CodedBit);
        }

        _mqDecoder.Registers = registers;
    }

    /// <summary>
    /// Reads the segmentation symbol that closes a cleanup pass and checks it against the
    /// fixed value the encoder writes, per ITU-T T.800 D.4.1. One symbol closes the whole
    /// pass, so this runs after every stripe of the pass has been decoded.
    /// </summary>
    private void VerifySegmentationSymbol()
    {
        JpxMqRegisters registers = _mqDecoder.Registers;
        int symbol = 0;

        for (int bit = 0; bit < 4; bit++)
        {
            symbol = (symbol << 1) | _mqDecoder.DecodeBit(ContextUniform, ref registers);
        }

        _mqDecoder.Registers = registers;

        if (symbol != 0x0A)
        {
            throw new InvalidOperationException(
                $"Segmentation symbol mismatch: expected 0x0A, got 0x{symbol:X2}. Data may be corrupt.");
        }
    }
}

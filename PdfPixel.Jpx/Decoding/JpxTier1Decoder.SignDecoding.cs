using System.Runtime.CompilerServices;

namespace PdfPixel.Jpx.Decoding;

#pragma warning disable RCS1019 // Order modifiers
internal ref partial struct JpxTier1Decoder
#pragma warning restore RCS1019 // Order modifiers
{
    /// <summary>
    /// Decodes the sign of a newly significant sample per ITU-T T.800 Table D.3.
    /// </summary>
    /// <param name="statePtr">Reference to the state entry of the sample's column.</param>
    /// <param name="column">Current value of that entry.</param>
    /// <param name="shift">Shift of the sample.</param>
    /// <param name="registers">Registers of the running coding pass.</param>
    /// <returns>0 for positive, 1 for negative.</returns>
#if NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
#else
    [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
#endif
    private int DecodeSign(ref uint statePtr, uint column, int shift, ref JpxMqRegisters registers)
    {
        int negativeShift = shift + NegativeBit;
        uint leftNegative = Unsafe.Add(ref statePtr, -1) >> negativeShift;
        uint rightNegative = Unsafe.Add(ref statePtr, 1) >> negativeShift;
        uint aboveNegative = column >> ((shift == 0) ? AboveNegativeBit : negativeShift - SampleShift);
        uint belowNegative = column >> ((shift == LastSampleShift) ? BelowNegativeBit : negativeShift + SampleShift);

        uint neighborhood = column >> shift;
        uint neighbors = ((neighborhood >> 3) & 1)
            | (((neighborhood >> 5) & 1) << 1)
            | (((neighborhood >> 1) & 1) << 2)
            | (((neighborhood >> 7) & 1) << 3)
            | ((leftNegative & 1) << 4)
            | ((rightNegative & 1) << 5)
            | ((aboveNegative & 1) << 6)
            | ((belowNegative & 1) << 7);

        int signContext = _signContexts[(int)neighbors];

        return _mqDecoder.DecodeBit(signContext >> 1, ref registers) ^ (signContext & 1);
    }
}

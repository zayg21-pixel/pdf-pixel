using PdfPixel.Jpx.Packets;
using System;
#if !NETSTANDARD2_0
using System.Numerics;
#endif
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace PdfPixel.Jpx.Decoding;

/// <summary>
/// EBCOT Tier-1 code-block decoder per ITU-T T.800 Annex D.
/// Decodes entropy-coded code-block data into wavelet coefficients using three coding pass types:
/// significance propagation, magnitude refinement, and cleanup.
/// </summary>
/// <remarks>
/// <para>
/// Each code-block is decoded independently. The decoder keeps the significance, sign and
/// refinement status of its samples. Coding passes are processed in order
/// (cleanup first at MSB, then significance/magnitude/cleanup cycling) building up the
/// coefficient magnitudes bit-plane by bit-plane.
/// </para>
/// <para>
/// Each <see cref="uint"/> state entry holds a stripe column, 4 samples one below the other:
/// <list type="table">
///   <listheader><term>Bits</term><description>Meaning</description></listheader>
///   <item><term>0–17</term><description>
///   Significance of 6 rows (the one above, the 4 samples, the one below), each the left, own and right column
///   </description></item>
///   <item><term>18–29</term><description>Coded, refined and negative flags of each of the 4 samples</description></item>
///   <item><term>30, 31</term><description>Negative flags of the samples above and below</description></item>
/// </list>
/// Shifted right by <see cref="SampleShift"/> per row, an entry has the flags of that row's sample at the
/// places of the first one, and the significance of its 3x3 neighborhood at bits 0–8. The passes
/// identify a sample by this shift.
/// </para>
/// </remarks>
#pragma warning disable RCS1019 // Order modifiers
internal ref partial struct JpxTier1Decoder
#pragma warning restore RCS1019 // Order modifiers
{
    // --- State of a stripe column ---

    /// <summary>
    /// Distance between the bits of two samples of a column.
    /// </summary>
    private const int SampleShift = 3;

    /// <summary>
    /// Shift of the last sample of a full column.
    /// </summary>
    private const int LastSampleShift = 3 * SampleShift;

    /// <summary>
    /// One bit for each of the 4 samples.
    /// </summary>
    private const uint SampleMask = 0x249;

    /// <summary>
    /// Significance of the samples and of all their neighbors.
    /// </summary>
    private const uint SignificanceMask = 0x3_FFFF;

    /// <summary>
    /// Significance of the first sample's 8 neighbors.
    /// </summary>
    private const uint NeighborMask = 0x1EF;

    // Bit of the first sample's significance and flags
    private const int LeftBit = 3;
    private const int SignificantBit = 4;
    private const int RightBit = 5;
    private const int CodedBit = 18;
    private const int RefinedBit = 19;
    private const int NegativeBit = 20;

    // The row above the column and the row below it
    private const uint AboveLeft = 1u << 0;
    private const uint Above = 1u << 1;
    private const uint AboveRight = 1u << 2;
    private const uint BelowLeft = 1u << 15;
    private const uint Below = 1u << 16;
    private const uint BelowRight = 1u << 17;
    private const int AboveNegativeBit = 30;
    private const int BelowNegativeBit = 31;

    // --- Context labels (ITU-T T.800 Table D.1 / D.2) ---

    /// <summary>
    /// Context label for the uniform context (context 0).
    /// </summary>
    private const int ContextUniform = 0;

    /// <summary>
    /// Context label for the run-length context (context 1).
    /// </summary>
    private const int ContextRunLength = 1;

    /// <summary>
    /// Offset added to zero-coding (ZC) context values (0-8) to get context labels 2-10.
    /// </summary>
    private const int ContextZcOffset = 2;

    /// <summary>
    /// Offset added to sign-coding (SC) context values (0-4) to get context labels 11-15.
    /// </summary>
    private const int ContextScOffset = 11;

    /// <summary>
    /// Offset added to magnitude-refinement (MR) context values (0-2) to get context labels 16-18.
    /// </summary>
    private const int ContextMrOffset = 16;

    /// <summary>
    /// Bit position of the most significant magnitude bit in the sign-magnitude coefficient format.
    /// Bit 31 is the sign bit; bit 30 is the MSB of magnitude.
    /// </summary>
    internal const int MagnitudeBitPosition = 30;

    // Subband orientation constants
    private const int OrientLL = 0;
    private const int OrientHL = 1;
    private const int OrientLH = 2;
    private const int OrientHH = 3;

    /// <summary>
    /// Coding passes that precede the first switch to raw coding when the arithmetic coder is
    /// bypassed: the first bit-plane's cleanup pass plus all three passes of the next three.
    /// </summary>
    private const int PassesBeforeArithmeticBypass = 10;

    /// <summary>
    /// Zero-coding context labels, 512 for each orientation, indexed by the significance of the
    /// sample's 3x3 neighborhood.
    /// </summary>
    private static readonly byte[] SignificanceContexts = BuildSignificanceContexts();

    /// <summary>
    /// Sign-coding context label shifted left by 1, with the XOR bit at bit 0. Index bits 0–3 are the significance
    /// of the left, right, upper and lower neighbor, bits 4–7 their negative flags.
    /// </summary>
    private static readonly byte[] SignContexts = BuildSignContexts();

    // --- Instance fields ---

    private readonly ReadOnlySpan<byte> _significanceContexts;
    private readonly ReadOnlySpan<byte> _signContexts;

    private readonly int _width;
    private readonly int _height;
    private readonly int _stateWidth;
    private readonly int _coeffStripeStride;
    private readonly int _totalPasses;
    private readonly int _startBitPlane;
    private readonly bool _arithmeticBypass;
    private readonly bool _resetContexts;
    private readonly bool _verticallyCausal;
    private readonly bool _segmentationSymbols;

    private readonly Span<int> _coefficients;
    private readonly Span<uint> _state;
    private readonly JpxCodeBlock _codeBlock;
    private JpxMqDecoder _mqDecoder;

    /// <summary>
    /// Creates a Tier-1 decoder configured for a specific code-block.
    /// All context is initialized once; call <see cref="Decode"/> to run the decoding pipeline.
    /// </summary>
    /// <param name="codingStyle">Coding style parameters from the codestream header.</param>
    /// <param name="codeBlock">The code-block containing compressed data and metadata.</param>
    /// <param name="coefficients">
    /// Receives the decoded coefficients, row-major [height * width] in sign-magnitude
    /// format at bit 30. Must be zeroed by the caller.
    /// </param>
    /// <param name="state">
    /// Scratch space for the coding state, at least <see cref="GetRequiredStateLength"/>
    /// entries for the code-block's dimensions. Must be zeroed by the caller.
    /// </param>
    public JpxTier1Decoder(JpxCodingStyle codingStyle, JpxCodeBlock codeBlock, in Span<int> coefficients, in Span<uint> state)
    {
        if (codingStyle == null)
        {
            throw new ArgumentNullException(nameof(codingStyle));
        }

        if (codeBlock == null)
        {
            throw new ArgumentNullException(nameof(codeBlock));
        }

        _arithmeticBypass = (codingStyle.CodeBlockStyle & JpxCodeBlockStyles.ArithmeticBypass) != 0;
        _resetContexts = (codingStyle.CodeBlockStyle & JpxCodeBlockStyles.ContextReset) != 0;
        _verticallyCausal = (codingStyle.CodeBlockStyle & JpxCodeBlockStyles.VerticallyCausalContext) != 0;
        _segmentationSymbols = (codingStyle.CodeBlockStyle & JpxCodeBlockStyles.SegmentationSymbols) != 0;

        _width = codeBlock.Width;
        _height = codeBlock.Height;
        _stateWidth = _width + 2;
        _coeffStripeStride = _width << 2;
        int orientation = GetOrientation(codeBlock);
        _totalPasses = codeBlock.CodingPasses;
        _startBitPlane = MagnitudeBitPosition - codeBlock.ZeroBitPlanes;

        _significanceContexts = SignificanceContexts.AsSpan(orientation * 512, 512);
        _signContexts = SignContexts;

        _coefficients = coefficients;
        _state = state.Slice(0, GetRequiredStateLength(_width, _height));

        _codeBlock = codeBlock;

        // Each codeword segment restarts the arithmetic coder over its own bytes, so the
        // decoder is positioned per segment rather than once over the whole code-block.
        _mqDecoder = new JpxMqDecoder(ReadOnlySpan<byte>.Empty);
    }

    /// <summary>
    /// Decodes the code-block's entropy-coded data into wavelet coefficients.
    /// </summary>
#if !NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
#endif
    public void Decode()
    {
        if (_width <= 0 || _height <= 0 || _totalPasses == 0)
        {
            return;
        }

        int currentBitPlane = _startBitPlane;
        int currentPass = 0;
        int height = _height;
        int segmentIndex = 0;
        int segmentDataOffset = 0;
        int passesLeftInSegment = 0;

        while (currentPass < _totalPasses)
        {
            int passInSequence;

            if (currentPass == 0)
            {
                // First pass is always cleanup of the first coded bit-plane
                passInSequence = 2;
            }
            else
            {
                // After the first cleanup, passes cycle: sig-prop(0), mag-ref(1), cleanup(2)
                passInSequence = (currentPass - 1) % 3;
            }

            // Once enough bit-planes have been coded, the bypass coding style reads the
            // significance propagation and magnitude refinement passes as raw bits and leaves
            // only the cleanup pass to the arithmetic coder (ITU-T T.800 D.5).
            bool useRawCoding = _arithmeticBypass
                && currentPass >= PassesBeforeArithmeticBypass
                && passInSequence != 2;

            // Every codeword segment restarts the coder over its own bytes.
            if (passesLeftInSegment == 0)
            {
                if (!TryStartSegment(ref segmentIndex, ref segmentDataOffset, useRawCoding, out passesLeftInSegment))
                {
                    return;
                }
            }

            passesLeftInSegment--;

            // Initialize stripe refs at the first stripe position.
            // State: stripe 1 (skip border), col 1 (skip border) → offset = stateWidth + 1
            // Coeff: row 0, col 0 → offset = 0
            ref uint stripeStatePtr = ref Unsafe.Add(ref MemoryMarshal.GetReference(_state), _stateWidth + 1);
            ref int stripeCoeffPtr = ref MemoryMarshal.GetReference(_coefficients);

            for (int stripeTop = 0; stripeTop < height; stripeTop += 4)
            {
                int stripeBottom = Math.Min(stripeTop + 4, height);
                int stripeHeight = stripeBottom - stripeTop;

                switch (passInSequence)
                {
                    case 0:
                        {
                            ExecuteSignificancePropagation(
                                ref stripeStatePtr,
                                ref stripeCoeffPtr,
                                stripeHeight,
                                currentBitPlane,
                                useRawCoding);
                            break;
                        }
                    case 1:
                        {
                            ExecuteMagnitudeRefinement(
                                ref stripeStatePtr,
                                ref stripeCoeffPtr,
                                currentBitPlane,
                                useRawCoding);
                            break;
                        }
                    case 2:
                        {
                            ExecuteCleanup(
                                ref stripeStatePtr,
                                ref stripeCoeffPtr,
                                stripeHeight,
                                currentBitPlane);
                            break;
                        }
                }

                // Advance stripe refs forward by 4 rows
                stripeStatePtr = ref Unsafe.Add(ref stripeStatePtr, _stateWidth);
                stripeCoeffPtr = ref Unsafe.Add(ref stripeCoeffPtr, _coeffStripeStride);
            }

            if (passInSequence == 2)
            {
                if (_segmentationSymbols)
                {
                    VerifySegmentationSymbol();
                }

                currentBitPlane--;
            }

            if (_resetContexts)
            {
                _mqDecoder.Reset();
            }

            currentPass++;
        }
    }

    /// <summary>
    /// Points the arithmetic decoder at the next codeword segment that carries coding passes,
    /// advancing past any that carry none. A segment with no bytes still starts, decoding from
    /// an empty span. Returns false when the code-block has no segment left, which leaves the
    /// remaining passes undecoded.
    /// </summary>
    private bool TryStartSegment(ref int segmentIndex, ref int segmentDataOffset, bool useRawCoding, out int segmentPasses)
    {
        ReadOnlySpan<byte> codedData = _codeBlock.CodedData;

        while (segmentIndex < _codeBlock.SegmentCount)
        {
            JpxCodeBlockSegment segment = _codeBlock.SegmentAt(segmentIndex);
            int remaining = Math.Max(codedData.Length - segmentDataOffset, 0);
            int available = Math.Min(segment.Length, remaining);

            segmentIndex++;

            if (segment.Passes <= 0)
            {
                segmentDataOffset += available;
                continue;
            }

            ReadOnlySpan<byte> segmentData = codedData.Slice(segmentDataOffset, available);

            if (useRawCoding)
            {
                _mqDecoder.RestartRaw(segmentData);
            }
            else
            {
                _mqDecoder.Restart(segmentData);
            }

            segmentDataOffset += available;
            segmentPasses = segment.Passes;

            return true;
        }

        segmentPasses = 0;

        return false;
    }

    /// <summary>
    /// Number of state entries a code-block of the given dimensions needs. The state grid
    /// carries a one-column and one-stripe border on each side so neighbour lookups stay in bounds.
    /// </summary>
    public static int GetRequiredStateLength(int width, int height) => (width + 2) * (((height + 3) >> 2) + 2);

    /// <summary>
    /// Returns the bits of <see cref="SampleMask"/> for the samples of a stripe of the given height.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static uint GetStripeSamples(int stripeHeight) => SampleMask & ((1u << (stripeHeight * SampleShift)) - 1);

    /// <summary>
    /// Returns the shift of the first sample set in <paramref name="samples"/>, which is not 0.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static int GetFirstSample(uint samples)
    {
#if NETSTANDARD2_0
        int shift = 0;

        while (((samples >> shift) & 1) == 0)
        {
            shift += SampleShift;
        }

        return shift;
#else
        return BitOperations.TrailingZeroCount(samples);
#endif
    }

    /// <summary>
    /// Marks the sample at <paramref name="shift"/> as significant in the entries around its column.
    /// </summary>
    /// <param name="statePtr">Reference to the state entry of the column.</param>
    /// <param name="column">Current value of that entry.</param>
    /// <param name="shift">Shift of the sample.</param>
    /// <param name="sign">Decoded sign (0 = positive, 1 = negative).</param>
    /// <param name="stateWidth">Stripe stride of the state array.</param>
    /// <param name="verticallyCausal">Whether a stripe must not see the stripe below it (ITU-T T.800 D.7).</param>
    /// <returns>New value of the column's entry.</returns>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static uint SetSignificant(
        ref uint statePtr,
        uint column,
        int shift,
        int sign,
        int stateWidth,
        bool verticallyCausal)
    {
        Unsafe.Add(ref statePtr, -1) |= 1u << (shift + RightBit);
        Unsafe.Add(ref statePtr, 1) |= 1u << (shift + LeftBit);

        if (shift == 0 && !verticallyCausal)
        {
            ref uint abovePtr = ref Unsafe.Add(ref statePtr, -stateWidth);
            Unsafe.Add(ref abovePtr, -1) |= BelowRight;
            abovePtr |= Below | ((uint)sign << BelowNegativeBit);
            Unsafe.Add(ref abovePtr, 1) |= BelowLeft;
        }
        else if (shift == LastSampleShift)
        {
            ref uint belowPtr = ref Unsafe.Add(ref statePtr, stateWidth);
            Unsafe.Add(ref belowPtr, -1) |= AboveRight;
            belowPtr |= Above | ((uint)sign << AboveNegativeBit);
            Unsafe.Add(ref belowPtr, 1) |= AboveLeft;
        }

        return column | (1u << (shift + SignificantBit)) | ((uint)sign << (shift + NegativeBit));
    }

    /// <summary>
    /// Determines subband orientation from the code-block's resolution and subband index.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static int GetOrientation(JpxCodeBlock codeBlock)
    {
        if (codeBlock.ResolutionLevel == 0)
        {
            return OrientLL;
        }

        return codeBlock.SubbandIndex switch
        {
            0 => OrientHL,
            1 => OrientLH,
            2 => OrientHH,
            _ => OrientLH
        };
    }

    /// <summary>
    /// ITU-T T.800 Table D.3: HH subband context mapping.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static int MapHHContext(int hv, int diagonal)
    {
        if (diagonal >= 3)
        {
            return 8;
        }

        if (diagonal == 2)
        {
            return (hv >= 1) ? 7 : 6;
        }

        if (diagonal == 1)
        {
            if (hv >= 2)
            {
                return 5;
            }

            return (hv == 1) ? 4 : 3;
        }

        if (hv >= 2)
        {
            return 2;
        }

        return (hv == 1) ? 1 : 0;
    }

    /// <summary>
    /// ITU-T T.800 Table D.1/D.2: LL/LH/HL subband context mapping.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static int MapLLLHContext(int primary, int secondary, int diagonal)
    {
        if (primary >= 2)
        {
            return 8;
        }

        if (primary == 1)
        {
            if (secondary >= 1)
            {
                return 7;
            }

            return (diagonal >= 1) ? 6 : 5;
        }

        if (secondary >= 2)
        {
            return 4;
        }

        if (secondary == 1)
        {
            return 3;
        }

        if (diagonal >= 2)
        {
            return 2;
        }

        return (diagonal == 1) ? 1 : 0;
    }

    private static byte[] BuildSignificanceContexts()
    {
        var contexts = new byte[4 * 512];

        for (int orient = 0; orient < 4; orient++)
        {
            for (int neighborhood = 0; neighborhood < 512; neighborhood++)
            {
                int h = ((neighborhood >> 3) & 1) + ((neighborhood >> 5) & 1);
                int v = ((neighborhood >> 1) & 1) + ((neighborhood >> 7) & 1);
                int d = (neighborhood & 1)
                    + ((neighborhood >> 2) & 1)
                    + ((neighborhood >> 6) & 1)
                    + ((neighborhood >> 8) & 1);

                int ctx;

                if (orient == OrientHH)
                {
                    ctx = MapHHContext(h + v, d);
                }
                else
                {
                    int primary;
                    int secondary;

                    if (orient == OrientHL)
                    {
                        primary = v;
                        secondary = h;
                    }
                    else
                    {
                        primary = h;
                        secondary = v;
                    }

                    ctx = MapLLLHContext(primary, secondary, d);
                }

                contexts[(orient * 512) + neighborhood] = (byte)(ContextZcOffset + ctx);
            }
        }

        return contexts;
    }

    private static byte[] BuildSignContexts()
    {
        var contexts = new byte[256];

        for (int neighbors = 0; neighbors < 256; neighbors++)
        {
            int horizontal = Math.Sign(GetSignContribution(neighbors, 0) + GetSignContribution(neighbors, 1));
            int vertical = Math.Sign(GetSignContribution(neighbors, 2) + GetSignContribution(neighbors, 3));
            int combined = (horizontal * 3) + vertical;
            int xorBit = (combined < 0) ? 1 : 0;

            contexts[neighbors] = (byte)(((ContextScOffset + Math.Abs(combined)) << 1) | xorBit);
        }

        return contexts;
    }

    /// <summary>
    /// Returns the contribution of a neighbor to the sign context (ITU-T T.800 Table D.2):
    /// 0 when it is insignificant, else 1 or, for a negative one, -1.
    /// </summary>
    private static int GetSignContribution(int neighbors, int neighbor)
    {
        int significant = (neighbors >> neighbor) & 1;
        int negative = (neighbors >> (neighbor + 4)) & 1;

        return significant * (1 - (2 * negative));
    }
}

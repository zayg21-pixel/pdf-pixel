using System;
#if !NETSTANDARD2_0
using System.Numerics;
#endif
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace PdfPixel.Jpx.Decoding;

/// <summary>
/// MQ (context-adaptive binary arithmetic) decoder as specified in ITU-T T.800 Annex C.
/// Used for entropy decoding of JPEG 2000 code-block bit-plane data.
/// </summary>
/// <remarks>
/// The MQ decoder maintains an interval [A, A+C) and refines it based on context-dependent
/// probability estimates. Each context holds its entry of the estimation table (Table C.3)
/// together with its most probable symbol (MPS).
/// </remarks>
internal ref struct JpxMqDecoder
{
    /// <summary>
    /// Number of probability estimation states defined in ITU-T T.800 Table C.3.
    /// </summary>
    private const int StateCount = 47;

    /// <summary>
    /// Number of contexts used in JPEG 2000 code-block decoding (19 total per ITU-T T.800).
    /// Context 0: uniform, Context 1: RLC, Contexts 2-10: ZC (significance),
    /// Contexts 11-15: SC (sign), Contexts 16-18: MR (magnitude refinement).
    /// </summary>
    private const int ContextCount = 19;

    private const ulong ProbabilityMask = 0xFFFF_0000_0000_0000ul;

    // ITU-T T.800 Table C.3, each state once per MPS value, at index state * 2 + MPS.
    // Bits 63–48 = Qe, bits 14–8 = index after an MPS, bits 7–1 = index after an LPS, bit 0 = MPS.
    private static readonly ulong[] States = BuildStates();

#if NET5_0_OR_GREATER
    private readonly ref ulong _statesReference;
    private readonly ref ulong _contextsReference;
#endif
    private readonly Span<ulong> _contexts;

    private ReadOnlySpan<byte> _data;
    private int _pos;
    private byte _lastByte;     // Last byte read (for 0xFF detection in FillCode)
    private bool _isEnded;      // Whether a marker or the end of the data has been reached
    private int _filledBits;    // BitsLeft after the last FillCode call
    private byte _rawByte;     // Current byte being served bit by bit in bypassed segments
    private int _rawBitsLeft;   // Bits still unread in _rawByte

    /// <summary>
    /// Initializes the MQ decoder for the given code-block data.
    /// </summary>
    /// <param name="data">Entropy-coded code-block bytes.</param>
#pragma warning disable RCS1231 // Make parameter ref read-only
    public JpxMqDecoder(ReadOnlySpan<byte> data)
#pragma warning restore RCS1231 // Make parameter ref read-only
    {
        _contexts = new ulong[ContextCount];

#if NET5_0_OR_GREATER
        _statesReference = ref MemoryMarshal.GetReference(States.AsSpan());
        _contextsReference = ref MemoryMarshal.GetReference(_contexts);
#endif

        Reset();
        Restart(data);
    }

    /// <summary>
    /// Gets or sets the registers between coding passes.
    /// </summary>
    public JpxMqRegisters Registers { readonly get; set; }

    /// <summary>
    /// Points the decoder at a new codeword segment, running the INITDEC procedure over it
    /// (ITU-T T.800 C.2.7). The context states carry over, because a segment boundary restarts
    /// only the arithmetic coder and not the probability model; use <see cref="Reset"/> when the
    /// coding style asks for the contexts to be reset as well.
    /// </summary>
    public void Restart(in ReadOnlySpan<byte> data)
    {
        _data = data;
        _pos = 0;
        _isEnded = false;
        _lastByte = 0;

        // The compared 16 bits start one bit before the data
        ulong code = FillCode(0, -15);

        Registers = new JpxMqRegisters
        {
            Code = code,
            Interval = 1ul << 63,
            BitsLeft = _filledBits
        };
    }

    /// <summary>
    /// Decodes one binary decision for the given context label.
    /// </summary>
    /// <param name="context">Context index (0 to 18).</param>
    /// <param name="registers">Registers of the running coding pass.</param>
    /// <returns>The decoded symbol (0 or 1).</returns>
#if NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
#else
    [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
#endif
    public int DecodeBit(int context, ref JpxMqRegisters registers)
    {
#if NET5_0_OR_GREATER
        ref ulong contextReference = ref Unsafe.Add(ref _contextsReference, context);
        ref ulong statesReference = ref _statesReference;
#else
        ref ulong contextReference = ref Unsafe.Add(ref MemoryMarshal.GetReference(_contexts), context);
        ref ulong statesReference = ref MemoryMarshal.GetReference(States.AsSpan());
#endif
        ulong state = contextReference;
        ulong probability = state & ProbabilityMask;
        ulong interval = registers.Interval - probability;
        var symbol = (int)(state & 1);
        ulong nextState;

        if (registers.Code < interval)
        {
            if ((long)interval < 0)
            {
                // No renormalization needed — most common case
                registers.Interval = interval;
                return symbol;
            }

            if (interval < probability)
            {
                // Conditional exchange: LPS decoded
                nextState = (state >> 1) & 0x7F;
                symbol ^= 1;
            }
            else
            {
                nextState = (state >> 8) & 0x7F;
            }
        }
        else
        {
            registers.Code -= interval;

            if (interval < probability)
            {
                // Conditional exchange: MPS decoded
                nextState = (state >> 8) & 0x7F;
            }
            else
            {
                nextState = (state >> 1) & 0x7F;
                symbol ^= 1;
            }

            interval = probability;
        }

        contextReference = Unsafe.Add(ref statesReference, (int)nextState);

        // RENORMD procedure (ITU-T T.800 C.3.3), all shifts between two bytes at once
        int shift = GetLeadingZeroCount(interval);
        registers.Interval = interval << shift;
        registers.Code <<= shift;
        registers.BitsLeft -= shift;

        if (registers.BitsLeft < 0)
        {
            registers.Code = FillCode(registers.Code, registers.BitsLeft);
            registers.BitsLeft = _filledBits;
        }

        return symbol;
    }

    /// <summary>
    /// Points the decoder at a codeword segment whose passes bypass the arithmetic coder and
    /// read their bits directly (ITU-T T.800 D.5). Only <see cref="DecodeRawBit"/> may be used
    /// until the decoder is restarted.
    /// </summary>
    public void RestartRaw(in ReadOnlySpan<byte> data)
    {
        _data = data;
        _pos = 0;
        _rawByte = 0;
        _rawBitsLeft = 0;
    }

    /// <summary>
    /// Reads one bit from a bypassed segment, honouring the bit-stuffing that follows a 0xFF
    /// byte by taking only seven bits from the byte after it.
    /// </summary>
#if NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
#else
    [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
#endif
    public int DecodeRawBit()
    {
        if (_rawBitsLeft == 0)
        {
            if (_rawByte == 0xFF)
            {
                // A byte above 0x8F after a 0xFF is a marker, so the segment is exhausted.
                if (PeekByte() > 0x8F)
                {
                    _rawByte = 0xFF;
                    _rawBitsLeft = 8;
                }
                else
                {
                    _rawByte = ReadByte();
                    _rawBitsLeft = 7;
                }
            }
            else
            {
                _rawByte = ReadByte();
                _rawBitsLeft = 8;
            }
        }

        _rawBitsLeft--;

        return (_rawByte >> _rawBitsLeft) & 1;
    }

    /// <summary>
    /// Resets all context states to their initial values per ITU-T T.800 Table D.7.
    /// Used when the OPT_RESET_MQ coding style flag is set.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public void Reset()
    {
        _contexts.Fill(States[0]);
        _contexts[0] = States[46 * 2]; // uniform
        _contexts[1] = States[3 * 2];  // RLC
        _contexts[2] = States[4 * 2];  // first ZC
    }

    /// <summary>
    /// BYTEIN procedure per ITU-T T.800 C.2.4, repeated until <paramref name="code"/> is full: returns it
    /// with the next bytes added and leaves its number of bits read ahead in <see cref="_filledBits"/>.
    /// </summary>
#if !NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
#endif
    private ulong FillCode(ulong code, int bitsLeft)
    {
        while (bitsLeft <= 40)
        {
            if (_isEnded)
            {
                // Nothing is added past the end, so all the bits are there
                bitsLeft = 48;
                break;
            }

            if (_pos >= _data.Length)
            {
                _isEnded = true;
                continue;
            }

            byte nextByte = Unsafe.Add(ref MemoryMarshal.GetReference(_data), _pos);

            if (_lastByte != 0xFF)
            {
                code += (ulong)(0xFF - nextByte) << (40 - bitsLeft);
                bitsLeft += 8;
            }
            else if (nextByte <= 0x8F)
            {
                // Stuffed byte. Above 0x7F its carry makes the addend negative.
                code += (ulong)(0x7FL - nextByte) << (41 - bitsLeft);
                bitsLeft += 7;
            }
            else
            {
                _isEnded = true;
                continue;
            }

            _pos++;
            _lastByte = nextByte;
        }

        _filledBits = bitsLeft;

        return code;
    }

    /// <summary>
    /// Reads a single byte from the data stream.
    /// Returns 0xFF if past end of data.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private byte ReadByte()
    {
        if (_pos >= _data.Length)
        {
            return 0xFF;
        }

        return Unsafe.Add(ref MemoryMarshal.GetReference(_data), _pos++);
    }

    /// <summary>
    /// Reads the next byte without consuming it, returning 0xFF past the end of the data.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private readonly byte PeekByte()
    {
        if (_pos >= _data.Length)
        {
            return 0xFF;
        }

        return Unsafe.Add(ref MemoryMarshal.GetReference(_data), _pos);
    }

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    private static int GetLeadingZeroCount(ulong value)
    {
#if NETSTANDARD2_0
        int count = 0;

        while ((long)value >= 0)
        {
            value <<= 1;
            count++;
        }

        return count;
#else
        return BitOperations.LeadingZeroCount(value);
#endif
    }

    private static ulong[] BuildStates()
    {
        ReadOnlySpan<ushort> qeValues =
        [
            0x5601, 0x3401, 0x1801, 0x0AC1, 0x0521, 0x0221,
            0x5601, 0x5401, 0x4801, 0x3801, 0x3001, 0x2401,
            0x1C01, 0x1601, 0x5601, 0x5401, 0x5101, 0x4801,
            0x3801, 0x3401, 0x3001, 0x2801, 0x2401, 0x2201,
            0x1C01, 0x1801, 0x1601, 0x1401, 0x1201, 0x1101,
            0x0AC1, 0x09C1, 0x08A1, 0x0521, 0x0441, 0x02A1,
            0x0221, 0x0141, 0x0111, 0x0085, 0x0049, 0x0025,
            0x0015, 0x0009, 0x0005, 0x0001, 0x5601
        ];

        ReadOnlySpan<byte> nextMps =
        [
             1,  2,  3,  4,  5, 38,
             7,  8,  9, 10, 11, 12,
            13, 29, 15, 16, 17, 18,
            19, 20, 21, 22, 23, 24,
            25, 26, 27, 28, 29, 30,
            31, 32, 33, 34, 35, 36,
            37, 38, 39, 40, 41, 42,
            43, 44, 45, 45, 46
        ];

        ReadOnlySpan<byte> nextLps =
        [
             1,  6,  9, 12, 29, 33,
             6, 14, 14, 14, 17, 18,
            20, 21, 14, 14, 15, 16,
            17, 18, 19, 19, 20, 21,
            22, 23, 24, 25, 26, 27,
            28, 29, 30, 31, 32, 33,
            34, 35, 36, 37, 38, 39,
            40, 41, 42, 43, 46
        ];

        ReadOnlySpan<byte> switchBits =
        [
            1, 0, 0, 0, 0, 0,
            1, 0, 0, 0, 0, 0,
            0, 0, 1, 0, 0, 0,
            0, 0, 0, 0, 0, 0,
            0, 0, 0, 0, 0, 0,
            0, 0, 0, 0, 0, 0,
            0, 0, 0, 0, 0, 0,
            0, 0, 0, 0, 0
        ];

        var states = new ulong[StateCount * 2];

        for (int state = 0; state < StateCount; state++)
        {
            for (int mps = 0; mps < 2; mps++)
            {
                int indexAfterMps = (nextMps[state] * 2) + mps;
                int indexAfterLps = (nextLps[state] * 2) + (mps ^ switchBits[state]);

                states[(state * 2) + mps] = ((ulong)qeValues[state] << 48)
                    | ((uint)indexAfterMps << 8)
                    | ((uint)indexAfterLps << 1)
                    | (uint)mps;
            }
        }

        return states;
    }
}

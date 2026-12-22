using System;
#if !NETSTANDARD2_0
using System.Numerics;
#endif
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace PdfPixel.Jbig2.Decoding;

/// <summary>
/// Low-level JBIG2 arithmetic decoder (ITU-T T.88 Annex E): context-adaptive binary arithmetic
/// coding with a probability estimation state machine.
/// </summary>
/// <remarks>
/// A context byte holds the state index in its upper 7 bits and the most probable symbol (MPS) in bit 0.
/// </remarks>
internal ref struct Jbig2ArithmeticReader
{
    /// <summary>
    /// Number of states in ITU-T T.88 Table E.1.
    /// </summary>
    private const int StateCount = 47;

    // Qe of ITU-T T.88 Table E.1 in the upper 16 bits, indexed by the context byte.
    private static readonly ulong[] Probabilities = BuildProbabilities();

    // Context byte after an MPS (upper 8 bits) and after an LPS (lower 8 bits), indexed by the context byte.
    private static readonly ushort[] NextContexts = BuildNextContexts();

    private readonly ReadOnlySpan<byte> _data;
#if NET5_0_OR_GREATER
    private readonly ref ulong _probabilitiesReference;
    private readonly ref ushort _nextContextsReference;
#endif

    private int _position;   // Position of the next byte
    private byte _lastByte;  // Last byte read (for 0xFF detection in FillCode)
    private bool _isEnded;   // Whether a marker or the end of the data has been reached
    private int _filledBits; // BitsLeft after the last FillCode call

    /// <summary>
    /// Initializes the arithmetic reader from the given encoded data span.
    /// Performs the INITDEC procedure per ITU-T T.88 E.3.5.
    /// </summary>
    /// <param name="data">Encoded arithmetic data.</param>
    public Jbig2ArithmeticReader(in ReadOnlySpan<byte> data)
    {
#if NET5_0_OR_GREATER
        _probabilitiesReference = ref MemoryMarshal.GetReference(Probabilities.AsSpan());
        _nextContextsReference = ref MemoryMarshal.GetReference(NextContexts.AsSpan());
#endif

        _data = data;

        // The first 15 bits of the data belong to the C register itself
        ulong code = FillCode(0, -15);

        Registers = new Jbig2ArithmeticRegisters
        {
            Code = code,
            Interval = 1ul << 63,
            BitsLeft = _filledBits
        };
    }

    /// <summary>
    /// Gets or sets the registers between rows and integers.
    /// </summary>
    public Jbig2ArithmeticRegisters Registers { readonly get; set; }

    /// <summary>
    /// Decodes a single bit outside a row.
    /// </summary>
    /// <param name="context">Reference to the context byte.</param>
    /// <returns>The decoded bit (0 or 1).</returns>
    public int DecodeBit(ref byte context)
    {
        Jbig2ArithmeticRegisters registers = Registers;
        int bit = DecodeBit(ref context, ref registers);
        Registers = registers;

        return bit;
    }

    /// <summary>
    /// Decodes a single bit using the given context state.
    /// </summary>
    /// <param name="context">Reference to the context byte.</param>
    /// <param name="registers">Registers of the running row or integer.</param>
    /// <returns>The decoded bit (0 or 1).</returns>
#if NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
#else
    [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
#endif
    public int DecodeBit(ref byte context, ref Jbig2ArithmeticRegisters registers)
    {
        int symbol = context & 1;

#if NET5_0_OR_GREATER
        ulong probability = Unsafe.Add(ref _probabilitiesReference, (int)context);
#else
        ulong probability = Unsafe.Add(ref MemoryMarshal.GetReference(Probabilities.AsSpan()), (int)context);
#endif

        ulong interval = registers.Interval - probability;
        bool isMostProbable;

        if (registers.Code < interval)
        {
            if ((long)interval < 0)
            {
                // No renormalization needed — most common case
                registers.Interval = interval;
                return symbol;
            }

            isMostProbable = interval >= probability;
        }
        else
        {
            registers.Code -= interval;
            isMostProbable = interval < probability;
            interval = probability;
        }

#if NET5_0_OR_GREATER
        int nextContexts = Unsafe.Add(ref _nextContextsReference, (int)context);
#else
        int nextContexts = Unsafe.Add(ref MemoryMarshal.GetReference(NextContexts.AsSpan()), (int)context);
#endif

        if (isMostProbable)
        {
            context = (byte)(nextContexts >> 8);
        }
        else
        {
            context = (byte)nextContexts;
            symbol ^= 1;
        }

        // RENORMD procedure (ITU-T T.88 E.3.3), all shifts at once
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
    /// Decodes an integer value using the IAID procedure (ITU-T T.88 6.4.10).
    /// </summary>
    /// <param name="contexts">Context array for IAID (size = 1 &lt;&lt; codeLength).</param>
    /// <param name="codeLength">Number of bits in the symbol ID code.</param>
    /// <returns>Decoded integer value.</returns>
    public int DecodeIaid(in Span<byte> contexts, int codeLength)
    {
        Jbig2ArithmeticRegisters registers = Registers;
        int prev = 1;

        for (int i = 0; i < codeLength; i++)
        {
            int bit = DecodeBit(ref contexts[prev], ref registers);
            prev = (prev << 1) | bit;
        }

        Registers = registers;

        return prev - (1 << codeLength);
    }

    /// <summary>
    /// Decodes an integer value using the standard integer decoding procedure (ITU-T T.88 6.4.6).
    /// Returns whether the decode succeeded (false means OOB - out of band).
    /// </summary>
    /// <param name="contexts">Context array for the integer coder.</param>
    /// <param name="value">The decoded integer value.</param>
    /// <returns>True if a value was decoded, false if OOB.</returns>
    public bool DecodeInteger(in Span<byte> contexts, out int value)
    {
        value = 0;
        int prev = 1;

        int sign = ReadIntBits(ref prev, contexts, 1);

        int bit1 = ReadIntBits(ref prev, contexts, 1);
        int result;
        if (bit1 != 0)
        {
            int bit2 = ReadIntBits(ref prev, contexts, 1);
            if (bit2 != 0)
            {
                int bit3 = ReadIntBits(ref prev, contexts, 1);
                if (bit3 != 0)
                {
                    int bit4 = ReadIntBits(ref prev, contexts, 1);
                    if (bit4 != 0)
                    {
                        int bit5 = ReadIntBits(ref prev, contexts, 1);
                        if (bit5 != 0)
                        {
                            result = ReadIntBits(ref prev, contexts, 32) + 4436;
                        }
                        else
                        {
                            result = ReadIntBits(ref prev, contexts, 12) + 340;
                        }
                    }
                    else
                    {
                        result = ReadIntBits(ref prev, contexts, 8) + 84;
                    }
                }
                else
                {
                    result = ReadIntBits(ref prev, contexts, 6) + 20;
                }
            }
            else
            {
                result = ReadIntBits(ref prev, contexts, 4) + 4;
            }
        }
        else
        {
            result = ReadIntBits(ref prev, contexts, 2);
        }

        if (sign == 0)
        {
            value = result;
        }
        else if (result > 0)
        {
            value = -result;
        }
        else
        {
            // sign=1 and value=0 → OOB
            return false;
        }

        return true;
    }

    /// <summary>
    /// Reads N bits for integer decoding with context index clamping.
    /// </summary>
    private int ReadIntBits(ref int prev, in Span<byte> contexts, int count)
    {
        Jbig2ArithmeticRegisters registers = Registers;
        int value = 0;

        for (int i = 0; i < count; i++)
        {
            int bit = DecodeBit(ref contexts[prev], ref registers);
            prev = (prev < 256) ? (prev << 1) | bit : (((prev << 1) | bit) & 511) | 256;
            value = (value << 1) | bit;
        }

        Registers = registers;

        return value;
    }

    /// <summary>
    /// BYTEIN procedure per ITU-T T.88 E.3.4, repeated until <paramref name="code"/> is full: returns it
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

            bool hasNext = _position < _data.Length;
            byte nextByte = hasNext ? Unsafe.Add(ref MemoryMarshal.GetReference(_data), _position) : (byte)0;

            if (_lastByte == 0xFF && nextByte <= 0x8F)
            {
                // Stuffed byte, 0 past the end of the data. Above 0x7F its carry makes the addend negative.
                code += (ulong)(0x7FL - nextByte) << (41 - bitsLeft);
                bitsLeft += 7;
            }
            else if (_lastByte == 0xFF || !hasNext)
            {
                _isEnded = true;
                continue;
            }
            else
            {
                code += (ulong)(0xFF - nextByte) << (40 - bitsLeft);
                bitsLeft += 8;
            }

            _position++;
            _lastByte = nextByte;
        }

        _filledBits = bitsLeft;

        return code;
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

    private static ulong[] BuildProbabilities()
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

        var probabilities = new ulong[StateCount * 2];

        for (int context = 0; context < probabilities.Length; context++)
        {
            probabilities[context] = (ulong)qeValues[context >> 1] << 48;
        }

        return probabilities;
    }

    private static ushort[] BuildNextContexts()
    {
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

        var nextContexts = new ushort[StateCount * 2];

        for (int context = 0; context < nextContexts.Length; context++)
        {
            int state = context >> 1;
            int mps = context & 1;
            int contextAfterMps = (nextMps[state] << 1) | mps;
            int contextAfterLps = (nextLps[state] << 1) | (mps ^ switchBits[state]);

            nextContexts[context] = (ushort)((contextAfterMps << 8) | contextAfterLps);
        }

        return nextContexts;
    }
}

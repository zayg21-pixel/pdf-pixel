using PdfPixel.Geometry;
using PdfPixel.Parsing;
using System;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace PdfPixel.Imaging.Processing.Pipeline;

/// <summary>
/// Resizes packed integer samples onto a destination grid, giving float samples: every destination sample of a
/// component is the mean of that component's source codes in its footprint along each axis, divided by the largest
/// code, in the range 0 to 1. Along an axis that shrinks the footprint is the source samples whose centers lie in the
/// destination sample's cell, along one that grows the sample under its center.
/// </summary>
public sealed class PdfImageRowResizeStep : IPdfImageRowProcessingStep
{
    private const int ByteBitsPerComponent = 8;
    private const int MaximumBitsPerComponent = 16;
    private const int ComponentsPerVector = 4;

    private readonly int _components;
    private readonly int _bitsPerComponent;
    private readonly int _destinationWidth;
    private readonly int _destinationHeight;
    private readonly long _requiredInputBits;
    private readonly int _sourceHeight;
    private readonly int[] _columnStarts;
    private readonly int[] _columnEnds;
    private readonly float[] _columnScales;
    private readonly int[] _rowStarts;
    private readonly int[] _rowEnds;
    private readonly bool _countsBits;
    private readonly long[] _bitCounts;
    private readonly float[] _sourceSums;
    private readonly int _vectorsPerPixel;
    private readonly int _vectorColumnCount;

    private int _nextDestinationRow;

    /// <summary>
    /// Initializes a step resizing source samples onto destination samples.
    /// </summary>
    /// <param name="components">Number of components in each pixel.</param>
    /// <param name="bitsPerComponent">Bit depth of each source sample, 1 to 16.</param>
    /// <param name="horizontal">How destination columns map onto source columns.</param>
    /// <param name="vertical">How destination rows map onto source rows.</param>
    public PdfImageRowResizeStep(
        int components,
        int bitsPerComponent,
        in PdfImageRowAxisMapping horizontal,
        in PdfImageRowAxisMapping vertical)
    {
        if (components <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(components), "Component count must be positive.");
        }

        if (bitsPerComponent < 1 || bitsPerComponent > MaximumBitsPerComponent)
        {
            throw new ArgumentOutOfRangeException(nameof(bitsPerComponent), "Samples must have 1 to 16 bits per component.");
        }

        int destinationWidth = horizontal.DestinationCount;
        int destinationHeight = vertical.DestinationCount;
        float largestCode = (1 << bitsPerComponent) - 1;

        _components = components;
        _bitsPerComponent = bitsPerComponent;
        _destinationWidth = destinationWidth;
        _destinationHeight = destinationHeight;
        _columnStarts = new int[destinationWidth];
        _columnEnds = new int[destinationWidth];
        _columnScales = new float[destinationWidth];
        _rowStarts = new int[destinationHeight];
        _rowEnds = new int[destinationHeight];
        _countsBits = bitsPerComponent == 1 && components == 1;

        int columnStart = horizontal.SourceCount;
        int columnEnd = 0;

        for (int destinationColumn = 0; destinationColumn < destinationWidth; destinationColumn++)
        {
            PdfImageRowSampleRange footprint = horizontal.GetFootprint(destinationColumn);
            _columnStarts[destinationColumn] = footprint.Start;
            _columnEnds[destinationColumn] = footprint.End;
            _columnScales[destinationColumn] = 1 / (footprint.Count * largestCode);
            columnStart = Math.Min(columnStart, footprint.Start);
            columnEnd = Math.Max(columnEnd, footprint.End);
        }

        for (int destinationColumn = 0; destinationColumn < destinationWidth; destinationColumn++)
        {
            _columnStarts[destinationColumn] = (_columnStarts[destinationColumn] - columnStart) * components;
            _columnEnds[destinationColumn] = (_columnEnds[destinationColumn] - columnStart) * components;
        }

        _bitCounts = _countsBits ? new long[destinationWidth] : [];
        _sourceSums = _countsBits ? [] : new float[(columnEnd - columnStart) * components];
        _vectorsPerPixel = (components + ComponentsPerVector - 1) / ComponentsPerVector;
        _vectorColumnCount = destinationWidth;

        while (_vectorColumnCount > 0 && !FitsVectors(_vectorColumnCount - 1))
        {
            _vectorColumnCount--;
        }

        int rowStart = vertical.GetFootprint(0).Start;
        int rowEnd = vertical.GetFootprint(destinationHeight - 1).End;

        // Rows are read once, in order: a footprint that rounding makes overlap the one before it starts where that one
        // ends, and one that lies within it repeats it.
        for (int destinationRow = 0; destinationRow < destinationHeight; destinationRow++)
        {
            PdfImageRowSampleRange footprint = vertical.GetFootprint(destinationRow);
            int start = footprint.Start - rowStart;
            int end = footprint.End - rowStart;

            if (destinationRow > 0 && start < _rowEnds[destinationRow - 1] && !IsSameFootprint(destinationRow - 1, start, end))
            {
                start = _rowEnds[destinationRow - 1];

                if (start >= end)
                {
                    start = _rowStarts[destinationRow - 1];
                    end = _rowEnds[destinationRow - 1];
                }
            }

            _rowStarts[destinationRow] = start;
            _rowEnds[destinationRow] = end;
        }

        _requiredInputBits = (long)(columnEnd - columnStart) * components * bitsPerComponent;
        _sourceHeight = rowEnd - rowStart;
        SourceWindow = new PdfIntegerRectangle(columnStart, rowStart, columnEnd, rowEnd);
    }

    /// <summary>
    /// Gets the source samples the step reads, in columns and rows; input rows hold its columns and are numbered from
    /// its top.
    /// </summary>
    public PdfIntegerRectangle SourceWindow { get; }

    /// <inheritdoc />
    public int GetOutputLength(int inputLength) => _destinationWidth * _components * sizeof(float);

    /// <inheritdoc />
    public PdfImageOutputRow GetOutputRow(int inputRowIndex)
    {
        if (inputRowIndex < 0 || inputRowIndex >= _sourceHeight)
        {
            throw new ArgumentOutOfRangeException(nameof(inputRowIndex), "The input row is outside the source grid.");
        }

        if (_nextDestinationRow >= _destinationHeight || _rowEnds[_nextDestinationRow] - 1 != inputRowIndex)
        {
            return PdfImageOutputRow.Empty;
        }

        return new PdfImageOutputRow(_nextDestinationRow, IsRepeated(_nextDestinationRow + 1));
    }

    /// <inheritdoc />
    public void Process(ReadOnlySpan<byte> input, Span<byte> output, int inputRowIndex)
    {
        if (inputRowIndex < 0 || inputRowIndex >= _sourceHeight)
        {
            throw new ArgumentOutOfRangeException(nameof(inputRowIndex), "The input row is outside the source grid.");
        }

        if (_nextDestinationRow >= _destinationHeight)
        {
            return;
        }

        bool writesRow = input.IsEmpty;
        int rowStart = _rowStarts[_nextDestinationRow];
        int rowEnd = _rowEnds[_nextDestinationRow];

        if (!input.IsEmpty && inputRowIndex >= rowStart && inputRowIndex < rowEnd)
        {
            if ((long)input.Length * 8 < _requiredInputBits)
            {
                throw new ArgumentException("The input row holds fewer samples than the source grid.", nameof(input));
            }

            if (inputRowIndex == rowStart)
            {
                _bitCounts.AsSpan().Clear();
                _sourceSums.AsSpan().Clear();
            }

            AccumulateRow(input);
            writesRow = inputRowIndex == rowEnd - 1;
        }

        if (writesRow)
        {
            Span<float> destination = MemoryMarshal.Cast<byte, float>(output);

            if (_countsBits)
            {
                WriteBitAverages(destination, rowEnd - rowStart);
            }
            else
            {
                WriteAverages(destination, rowEnd - rowStart);
            }

            _nextDestinationRow++;
        }
    }

    /// <inheritdoc />
    public void Process(ReadOnlySpan<byte> input, Span<byte> output)
        => throw new NotSupportedException("The resize step maps rows by their index.");

    /// <summary>
    /// Whether destination row <paramref name="destinationRow"/> has the same footprint as the row before it, so that
    /// it repeats it.
    /// </summary>
    private bool IsRepeated(int destinationRow)
    {
        return destinationRow < _destinationHeight
            && IsSameFootprint(destinationRow - 1, _rowStarts[destinationRow], _rowEnds[destinationRow]);
    }

    /// <summary>
    /// Whether destination row <paramref name="destinationRow"/> has the footprint from source row
    /// <paramref name="start"/> up to <paramref name="end"/>.
    /// </summary>
    private bool IsSameFootprint(int destinationRow, int start, int end)
        => _rowStarts[destinationRow] == start && _rowEnds[destinationRow] == end;

    // Whole vectors of a pixel can reach past its components, into the pixels after it.
    private bool FitsVectors(int column)
    {
        int vectorComponents = _vectorsPerPixel * ComponentsPerVector;

        return _columnEnds[column] - _components + vectorComponents <= _sourceSums.Length
            && (column * _components) + vectorComponents <= _destinationWidth * _components;
    }

    private void AccumulateRow(in ReadOnlySpan<byte> row)
    {
        if (_countsBits)
        {
            AccumulateBits(ref MemoryMarshal.GetReference(row));
        }
        else if (_bitsPerComponent == ByteBitsPerComponent)
        {
            AccumulateBytes(ref MemoryMarshal.GetReference(row));
        }
        else
        {
            AccumulateCodes(row);
        }
    }

#if NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
#else
    [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
#endif
    private void AccumulateBits(ref byte row)
    {
        ref long count = ref MemoryMarshal.GetReference(_bitCounts.AsSpan());
        ref int columnStart = ref MemoryMarshal.GetReference(_columnStarts.AsSpan());
        ref int columnEnd = ref MemoryMarshal.GetReference(_columnEnds.AsSpan());

        for (int column = 0; column < _destinationWidth; column++)
        {
            Unsafe.Add(ref count, column) += PdfPackedSamples.CountSetBits(ref row, Unsafe.Add(ref columnStart, column), Unsafe.Add(ref columnEnd, column));
        }
    }

#if NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
#else
    [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
#endif
    private void AccumulateBytes(ref byte row)
    {
        int sampleCount = _sourceSums.Length;
        ref float sum = ref MemoryMarshal.GetReference(_sourceSums.AsSpan());
        int sample = 0;

        if (Vector.IsHardwareAccelerated)
        {
            int floatCount = Vector<float>.Count;
            int lastBlock = sampleCount - Vector<byte>.Count;

            for (; sample <= lastBlock; sample += Vector<byte>.Count)
            {
                Vector<byte> bytes = Unsafe.ReadUnaligned<Vector<byte>>(ref Unsafe.Add(ref row, sample));
                Vector.Widen(bytes, out Vector<ushort> lowWords, out Vector<ushort> highWords);
                Vector.Widen(lowWords, out Vector<uint> first, out Vector<uint> second);
                Vector.Widen(highWords, out Vector<uint> third, out Vector<uint> fourth);

                ref float block = ref Unsafe.Add(ref sum, sample);
                Unsafe.As<float, Vector<float>>(ref block) += Vector.ConvertToSingle(Vector.AsVectorInt32(first));
                Unsafe.As<float, Vector<float>>(ref Unsafe.Add(ref block, floatCount)) += Vector.ConvertToSingle(Vector.AsVectorInt32(second));
                Unsafe.As<float, Vector<float>>(ref Unsafe.Add(ref block, floatCount * 2)) += Vector.ConvertToSingle(Vector.AsVectorInt32(third));
                Unsafe.As<float, Vector<float>>(ref Unsafe.Add(ref block, floatCount * 3)) += Vector.ConvertToSingle(Vector.AsVectorInt32(fourth));
            }
        }

        for (; sample < sampleCount; sample++)
        {
            Unsafe.Add(ref sum, sample) += Unsafe.Add(ref row, sample);
        }
    }

#if NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
#else
    [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
#endif
    private void AccumulateCodes(in ReadOnlySpan<byte> row)
    {
        UintBitReaderFixedLength reader = new(row, _bitsPerComponent);
        int sampleCount = _sourceSums.Length;
        ref float sum = ref MemoryMarshal.GetReference(_sourceSums.AsSpan());

        for (int sample = 0; sample < sampleCount; sample++)
        {
            Unsafe.Add(ref sum, sample) += reader.Read();
        }
    }

#if NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
#else
    [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
#endif
    private void WriteBitAverages(in Span<float> destination, int rowCount)
    {
        float rowScale = 1f / rowCount;
        ref long count = ref MemoryMarshal.GetReference(_bitCounts.AsSpan());
        ref float columnScale = ref MemoryMarshal.GetReference(_columnScales.AsSpan());
        ref float value = ref MemoryMarshal.GetReference(destination);

        for (int column = 0; column < _destinationWidth; column++)
        {
            Unsafe.Add(ref value, column) = Unsafe.Add(ref count, column) * (Unsafe.Add(ref columnScale, column) * rowScale);
        }
    }

    /// <summary>
    /// Writes every destination sample: its sum over <paramref name="rowCount"/> source rows divided by its footprint's
    /// largest possible sum.
    /// </summary>
#if NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
#else
    [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
#endif
    private void WriteAverages(in Span<float> destination, int rowCount)
    {
        int components = _components;
        float rowScale = 1f / rowCount;
        int vectorsPerPixel = _vectorsPerPixel;
        int vectorColumnCount = _vectorColumnCount;
        ref float sourceSum = ref MemoryMarshal.GetReference(_sourceSums.AsSpan());
        ref int columnStart = ref MemoryMarshal.GetReference(_columnStarts.AsSpan());
        ref int columnEnd = ref MemoryMarshal.GetReference(_columnEnds.AsSpan());
        ref float columnScale = ref MemoryMarshal.GetReference(_columnScales.AsSpan());
        ref float value = ref MemoryMarshal.GetReference(destination);

        for (int column = 0; column < vectorColumnCount; column++)
        {
            float scale = Unsafe.Add(ref columnScale, column) * rowScale;
            int sampleStart = Unsafe.Add(ref columnStart, column);
            int sampleEnd = Unsafe.Add(ref columnEnd, column);

            for (int vector = 0; vector < vectorsPerPixel; vector++)
            {
                int offset = vector * ComponentsPerVector;
                Vector4 sum = Vector4.Zero;

                for (int sample = sampleStart; sample < sampleEnd; sample += components)
                {
                    sum += Unsafe.As<float, Vector4>(ref Unsafe.Add(ref sourceSum, sample + offset));
                }

                Unsafe.As<float, Vector4>(ref Unsafe.Add(ref value, offset)) = sum * scale;
            }

            value = ref Unsafe.Add(ref value, components);
        }

        for (int column = vectorColumnCount; column < _destinationWidth; column++)
        {
            float scale = Unsafe.Add(ref columnScale, column) * rowScale;
            int sampleStart = Unsafe.Add(ref columnStart, column);
            int sampleEnd = Unsafe.Add(ref columnEnd, column);

            for (int component = 0; component < components; component++)
            {
                float sum = 0;

                for (int sample = sampleStart; sample < sampleEnd; sample += components)
                {
                    sum += Unsafe.Add(ref sourceSum, sample + component);
                }

                Unsafe.Add(ref value, component) = sum * scale;
            }

            value = ref Unsafe.Add(ref value, components);
        }
    }
}

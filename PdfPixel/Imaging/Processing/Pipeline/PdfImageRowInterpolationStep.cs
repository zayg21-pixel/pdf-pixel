using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace PdfPixel.Imaging.Processing.Pipeline;

/// <summary>
/// Resamples float samples by the <see cref="PdfImageRowAxisTaps"/> of each axis: every destination sample of a
/// component is the sum of that component's input samples, each weighted by its column tap times its row tap. Along an
/// axis whose taps are <see cref="PdfImageRowAxisTaps.Kept"/> the input already holds the destination samples, as a
/// <see cref="PdfImageRowResizeStep"/> before it writes them.
/// </summary>
public sealed class PdfImageRowInterpolationStep : IPdfImageRowProcessingStep
{
    private readonly int _components;
    private readonly PdfImageRowAxisTaps _columns;
    private readonly PdfImageRowAxisTaps _rows;
    private readonly int _inputWidth;
    private readonly int _inputHeight;
    private readonly int _destinationWidth;
    private readonly int _destinationHeight;
    private readonly int _rowLength;
    private readonly int _keptRowCount;
    private readonly float[] _keptRows;

    private int _currentInputRow;
    private int _nextDestinationRow;

    /// <summary>
    /// Initializes a step resampling float samples by <paramref name="columns"/> and <paramref name="rows"/>.
    /// </summary>
    /// <param name="components">Number of components in each pixel.</param>
    /// <param name="columns">The taps of each destination column.</param>
    /// <param name="rows">The taps of each destination row.</param>
    public PdfImageRowInterpolationStep(int components, PdfImageRowAxisTaps columns, PdfImageRowAxisTaps rows)
    {
        if (components <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(components), "Component count must be positive.");
        }

        _components = components;
        _columns = columns ?? throw new ArgumentNullException(nameof(columns));
        _rows = rows ?? throw new ArgumentNullException(nameof(rows));
        _inputWidth = columns.InputRange.Count;
        _inputHeight = rows.InputRange.Count;
        _destinationWidth = columns.DestinationCount;
        _destinationHeight = rows.DestinationCount;
        _rowLength = _destinationWidth * components;

        int keptRowCount = 1;

        for (int row = 0; row < _destinationHeight; row++)
        {
            keptRowCount = Math.Max(keptRowCount, rows.GetWeights(row).Length);
        }

        _keptRowCount = keptRowCount;
        _keptRows = new float[keptRowCount * _rowLength];
        _currentInputRow = -1;
    }

    /// <inheritdoc />
    public int GetOutputLength(int inputLength) => _rowLength * sizeof(float);

    /// <inheritdoc />
    public PdfImageOutputRow GetOutputRow(int inputRowIndex)
    {
        if (inputRowIndex < 0 || inputRowIndex >= _inputHeight)
        {
            throw new ArgumentOutOfRangeException(nameof(inputRowIndex), "The input row is outside the source grid.");
        }

        if (IsComplete(_nextDestinationRow, inputRowIndex))
        {
            return new PdfImageOutputRow(_nextDestinationRow, IsComplete(_nextDestinationRow + 1, inputRowIndex));
        }
        else
        {
            return PdfImageOutputRow.Empty;
        }
    }

    /// <inheritdoc />
    public void Process(ReadOnlySpan<byte> input, Span<byte> output, int inputRowIndex)
    {
        if (inputRowIndex < 0 || inputRowIndex >= _inputHeight)
        {
            throw new ArgumentOutOfRangeException(nameof(inputRowIndex), "The input row is outside the source grid.");
        }

        if (!input.IsEmpty && inputRowIndex != _currentInputRow)
        {
            if (input.Length < _inputWidth * _components * sizeof(float))
            {
                throw new ArgumentException("The input row holds fewer samples than the source grid.", nameof(input));
            }

            WeighColumns(MemoryMarshal.Cast<byte, float>(input), GetKeptRow(inputRowIndex));
            _currentInputRow = inputRowIndex;
        }

        if (IsComplete(_nextDestinationRow, inputRowIndex))
        {
            WeighRows(_nextDestinationRow, MemoryMarshal.Cast<byte, float>(output));
            _nextDestinationRow++;
        }
    }

    /// <inheritdoc />
    public void Process(ReadOnlySpan<byte> input, Span<byte> output)
        => throw new NotSupportedException("The interpolation step maps rows by their index.");

    /// <summary>
    /// Whether destination row <paramref name="destinationRow"/> takes no input row after
    /// <paramref name="inputRowIndex"/>.
    /// </summary>
    private bool IsComplete(int destinationRow, int inputRowIndex)
        => destinationRow < _destinationHeight && _rows.GetStart(destinationRow) + _rows.GetWeights(destinationRow).Length - 1 == inputRowIndex;

    private Span<float> GetKeptRow(int inputRowIndex) => _keptRows.AsSpan((inputRowIndex % _keptRowCount) * _rowLength, _rowLength);

    /// <summary>
    /// Writes into <paramref name="destination"/> every destination column's weighted sum of <paramref name="input"/>.
    /// </summary>
#if NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
#else
    [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
#endif
    private void WeighColumns(in ReadOnlySpan<float> input, in Span<float> destination)
    {
        int components = _components;
        ref float source = ref MemoryMarshal.GetReference(input);
        ref float value = ref MemoryMarshal.GetReference(destination);

        for (int column = 0; column < _destinationWidth; column++)
        {
            ReadOnlySpan<float> weights = _columns.GetWeights(column);
            ref float first = ref Unsafe.Add(ref source, _columns.GetStart(column) * components);

            for (int component = 0; component < components; component++)
            {
                float sum = 0;

                for (int tap = 0; tap < weights.Length; tap++)
                {
                    sum += weights[tap] * Unsafe.Add(ref first, (tap * components) + component);
                }

                Unsafe.Add(ref value, component) = sum;
            }

            value = ref Unsafe.Add(ref value, components);
        }
    }

    /// <summary>
    /// Writes destination row <paramref name="destinationRow"/>, the weighted sum of the kept rows it takes.
    /// </summary>
#if NETSTANDARD2_0
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
#else
    [MethodImpl(MethodImplOptions.AggressiveInlining | MethodImplOptions.AggressiveOptimization)]
#endif
    private void WeighRows(int destinationRow, in Span<float> destination)
    {
        ReadOnlySpan<float> weights = _rows.GetWeights(destinationRow);
        int start = _rows.GetStart(destinationRow);
        Span<float> row = destination.Slice(0, _rowLength);
        ref float value = ref MemoryMarshal.GetReference(row);

        GetKeptRow(start).CopyTo(row);

        if (weights[0] != 1)
        {
            for (int index = 0; index < _rowLength; index++)
            {
                Unsafe.Add(ref value, index) *= weights[0];
            }
        }

        for (int tap = 1; tap < weights.Length; tap++)
        {
            float weight = weights[tap];
            ref float kept = ref MemoryMarshal.GetReference(GetKeptRow(start + tap));

            for (int index = 0; index < _rowLength; index++)
            {
                Unsafe.Add(ref value, index) += weight * Unsafe.Add(ref kept, index);
            }
        }
    }
}

using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace PdfPixel.Imaging.Processing.Pipeline;

/// <summary>
/// The input samples each destination sample along one axis takes, and the weight of each: a run of at least one input
/// sample per destination sample, its weights summing to 1. Input sample 0 is source sample
/// <see cref="InputRange"/>.Start.
/// </summary>
public sealed class PdfImageRowAxisTaps
{
    private readonly int[] _starts;
    private readonly int[] _weightOffsets;
    private readonly int[] _counts;
    private readonly float[] _weights;

    private PdfImageRowAxisTaps(in PdfImageRowSampleRange inputRange, int[] starts, int[] weightOffsets, int[] counts, float[] weights)
    {
        InputRange = inputRange;
        _starts = starts;
        _weightOffsets = weightOffsets;
        _counts = counts;
        _weights = weights;
    }

    /// <summary>
    /// Gets the source samples the input holds.
    /// </summary>
    public PdfImageRowSampleRange InputRange { get; }

    /// <summary>
    /// Gets the number of destination samples along the axis.
    /// </summary>
    public int DestinationCount => _starts.Length;

    /// <summary>
    /// Returns the taps of an axis whose input already holds its <paramref name="count"/> destination samples.
    /// </summary>
    public static PdfImageRowAxisTaps Kept(int count)
    {
        var starts = new int[count];
        var weightOffsets = new int[count];
        var counts = new int[count];
        var weights = new float[count];

        for (int destinationIndex = 0; destinationIndex < count; destinationIndex++)
        {
            starts[destinationIndex] = destinationIndex;
            weightOffsets[destinationIndex] = destinationIndex;
            counts[destinationIndex] = 1;
            weights[destinationIndex] = 1;
        }

        return new PdfImageRowAxisTaps(new PdfImageRowSampleRange(0, count), starts, weightOffsets, counts, weights);
    }

    /// <summary>
    /// Returns the taps of every destination sample of <paramref name="mapping"/> by <paramref name="mode"/>, over the
    /// source samples they reach; the source edge sample beyond the source.
    /// </summary>
    public static PdfImageRowAxisTaps Create(PdfImageRowInterpolationMode mode, in PdfImageRowAxisMapping mapping)
    {
        PdfImageRowSampleRange inputRange = GetInputRange(mode, mapping);
        int destinationCount = mapping.DestinationCount;
        var starts = new int[destinationCount];
        var weightOffsets = new int[destinationCount];
        var counts = new int[destinationCount];
        List<float> weights = [];

        for (int destinationIndex = 0; destinationIndex < destinationCount; destinationIndex++)
        {
            weightOffsets[destinationIndex] = weights.Count;
            starts[destinationIndex] = AddTaps(mode, mapping, inputRange, destinationIndex, weights);
            counts[destinationIndex] = weights.Count - weightOffsets[destinationIndex];
        }

        return new PdfImageRowAxisTaps(inputRange, starts, weightOffsets, counts, weights.ToArray());
    }

    /// <summary>
    /// Returns the first input sample destination sample <paramref name="destinationIndex"/> takes.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public int GetStart(int destinationIndex) => _starts[destinationIndex];

    /// <summary>
    /// Returns the weights of the input samples destination sample <paramref name="destinationIndex"/> takes, from
    /// <see cref="GetStart"/> on.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public ReadOnlySpan<float> GetWeights(int destinationIndex)
        => _weights.AsSpan(_weightOffsets[destinationIndex], _counts[destinationIndex]);

    /// <summary>
    /// Returns the source samples the destination samples of <paramref name="mapping"/> reach by <paramref name="mode"/>.
    /// </summary>
    private static PdfImageRowSampleRange GetInputRange(PdfImageRowInterpolationMode mode, in PdfImageRowAxisMapping mapping)
    {
        switch (mode)
        {
            case PdfImageRowInterpolationMode.Linear:
            case PdfImageRowInterpolationMode.Point:
                return mapping.GetInterpolationRange();

            case PdfImageRowInterpolationMode.Area:
                return mapping.GetCoveredRange();

            default:
                throw new NotSupportedException($"Interpolation mode {mode} is not supported.");
        }
    }

    /// <summary>
    /// Adds the weights of the input samples destination sample <paramref name="destinationIndex"/> takes by
    /// <paramref name="mode"/>, and returns the first.
    /// </summary>
    private static int AddTaps(
        PdfImageRowInterpolationMode mode,
        in PdfImageRowAxisMapping mapping,
        in PdfImageRowSampleRange inputRange,
        int destinationIndex,
        List<float> weights)
    {
        switch (mode)
        {
            case PdfImageRowInterpolationMode.Linear:
                return AddLinearTaps(mapping, inputRange, destinationIndex, weights);

            case PdfImageRowInterpolationMode.Area:
                return AddAreaTaps(mapping, inputRange, destinationIndex, weights);

            case PdfImageRowInterpolationMode.Point:
                return AddPointTap(mapping, inputRange, destinationIndex, weights);

            default:
                throw new NotSupportedException($"Interpolation mode {mode} is not supported.");
        }
    }

    /// <summary>
    /// Adds the weights of the two input samples around the center of destination sample
    /// <paramref name="destinationIndex"/>, or of the edge sample beyond the outermost centers, and returns the first.
    /// </summary>
    private static int AddLinearTaps(in PdfImageRowAxisMapping mapping, in PdfImageRowSampleRange inputRange, int destinationIndex, List<float> weights)
    {
        int lastInput = inputRange.Count - 1;
        float position = mapping.GetCenter(destinationIndex) - 0.5f - inputRange.Start;
        var lower = (int)Math.Floor(position);

        if (lower >= 0 && lower < lastInput)
        {
            float fraction = position - lower;

            weights.Add(1 - fraction);
            weights.Add(fraction);

            return lower;
        }
        else
        {
            weights.Add(1);

            return ClampToInput(inputRange, lower);
        }
    }

    /// <summary>
    /// Adds the weights of the input samples the cell of destination sample <paramref name="destinationIndex"/> covers,
    /// each the share of the covered part of the cell it holds, or of the edge sample when the cell covers none, and
    /// returns the first.
    /// </summary>
    private static int AddAreaTaps(in PdfImageRowAxisMapping mapping, in PdfImageRowSampleRange inputRange, int destinationIndex, List<float> weights)
    {
        float center = mapping.GetCenter(destinationIndex);
        float halfStep = mapping.Step * 0.5f;
        float low = Math.Max(inputRange.Start, center - halfStep);
        float high = Math.Min(inputRange.End, center + halfStep);

        if (high > low)
        {
            var first = (int)Math.Floor(low);
            var end = (int)Math.Ceiling(high);
            float coveredLength = high - low;

            for (int sourceIndex = first; sourceIndex < end; sourceIndex++)
            {
                weights.Add((Math.Min(high, sourceIndex + 1) - Math.Max(low, sourceIndex)) / coveredLength);
            }

            return first - inputRange.Start;
        }
        else
        {
            weights.Add(1);

            return ClampToInput(inputRange, (int)Math.Floor(center) - inputRange.Start);
        }
    }

    /// <summary>
    /// Adds the weight of the input sample under the center of destination sample <paramref name="destinationIndex"/>,
    /// or of the edge sample beyond the source, and returns it.
    /// </summary>
    private static int AddPointTap(in PdfImageRowAxisMapping mapping, in PdfImageRowSampleRange inputRange, int destinationIndex, List<float> weights)
    {
        weights.Add(1);

        return ClampToInput(inputRange, (int)Math.Floor(mapping.GetCenter(destinationIndex)) - inputRange.Start);
    }

    private static int ClampToInput(in PdfImageRowSampleRange inputRange, int inputIndex) => Math.Max(0, Math.Min(inputRange.Count - 1, inputIndex));
}
